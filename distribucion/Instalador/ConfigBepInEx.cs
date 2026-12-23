using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace EscapistsLAN.Instalador
{
    /// <summary>Edita BepInEx.cfg: asegura las tres claves de [Preloader.Entrypoint] (Assembly, Type y Method) y deja el resto del
    /// archivo como estaba. Trabaja sobre texto: leer y escribir el archivo es cosa del que lo llama.</summary>
    public static class ConfigBepInEx
    {
        /// <summary>El BepInEx.cfg completo que se escribe cuando no hay ninguno.</summary>
        public static string TextoNuestro()
        {
            return Constantes.CfgNuestro();
        }

        /// <summary>¿Están las tres claves de [Preloader.Entrypoint] con el valor que necesita Unity 5.5?</summary>
        public static bool TieneEntrada(string texto)
        {
            Dictionary<string, string> valores = LeerValores(texto);
            foreach (KeyValuePair<string, string> k in Constantes.PuntoDeEntrada)
            {
                string v;
                if (!valores.TryGetValue(Constantes.SeccionEntrada + "|" + k.Key, out v)) return false;
                if (!string.Equals(v, k.Value, StringComparison.Ordinal)) return false;
            }
            return true;
        }

        /// <summary>El texto con las tres claves puestas. Si ya estaban, devuelve el mismo texto sin tocar un byte. Si no, solo
        /// cambia esas claves: corrige las que tienen otro valor, añade las que faltan dentro de la sección y, si falta la
        /// sección, la añade al final.</summary>
        public static string Asegurar(string texto)
        {
            if (TieneEntrada(texto)) return texto;
            string eol = texto.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : (texto.IndexOf('\n') >= 0 ? "\n" : "\r\n");
            List<string> lineas = new List<string>(texto.Replace("\r\n", "\n").Split('\n'));

            int ini = -1, fin = lineas.Count;
            for (int i = 0; i < lineas.Count; i++)
            {
                string nombre = NombreDeSeccion(lineas[i]);
                if (nombre == null) continue;
                if (ini < 0)
                {
                    if (string.Equals(nombre, Constantes.SeccionEntrada, StringComparison.OrdinalIgnoreCase)) ini = i;
                }
                else
                {
                    fin = i;
                    break;
                }
            }

            if (ini < 0)
            {
                while (lineas.Count > 0 && lineas[lineas.Count - 1].Trim().Length == 0) lineas.RemoveAt(lineas.Count - 1);
                if (lineas.Count > 0) lineas.Add("");
                lineas.Add("[" + Constantes.SeccionEntrada + "]");
                foreach (KeyValuePair<string, string> k in Constantes.PuntoDeEntrada) lineas.Add(k.Key + " = " + k.Value);
                lineas.Add("");
                return string.Join(eol, lineas.ToArray());
            }

            List<string> faltan = new List<string>();
            foreach (KeyValuePair<string, string> k in Constantes.PuntoDeEntrada)
            {
                int donde = -1;
                for (int i = ini + 1; i < fin; i++)
                {
                    string clave, valor;
                    if (LeerClave(lineas[i], out clave, out valor) && string.Equals(clave, k.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        donde = i;
                        break;
                    }
                }
                if (donde < 0) faltan.Add(k.Key + " = " + k.Value);
                else lineas[donde] = k.Key + " = " + k.Value;
            }
            if (faltan.Count > 0)
            {
                int ultimo = ini;
                for (int i = ini + 1; i < fin; i++) if (lineas[i].Trim().Length > 0) ultimo = i;
                lineas.InsertRange(ultimo + 1, faltan);
            }
            return string.Join(eol, lineas.ToArray());
        }

        /// <summary>Para «quitar»: ¿sigue el archivo con cada clave que escribimos nosotros y con el mismo valor? BepInEx añade
        /// comentarios y claves con su valor por defecto cuando arranca, así que la huella cambia sin que nadie lo toque.</summary>
        public static bool ConservaNuestrosValores(string actual)
        {
            Dictionary<string, string> nuestros = LeerValores(TextoNuestro());
            Dictionary<string, string> hoy = LeerValores(actual);
            foreach (KeyValuePair<string, string> k in nuestros)
            {
                string v;
                if (!hoy.TryGetValue(k.Key, out v)) return false;
                if (!string.Equals(v, k.Value, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        /// <summary>«sección|clave» → valor, ignorando comentarios y líneas en blanco.</summary>
        public static Dictionary<string, string> LeerValores(string texto)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string seccion = "";
            foreach (string linea in texto.Replace("\r\n", "\n").Split('\n'))
            {
                string nombre = NombreDeSeccion(linea);
                if (nombre != null) { seccion = nombre; continue; }
                string clave, valor;
                if (LeerClave(linea, out clave, out valor)) d[seccion + "|" + clave] = valor;
            }
            return d;
        }

        private static string NombreDeSeccion(string linea)
        {
            string t = linea.Trim();
            if (t.Length >= 2 && t[0] == '[' && t[t.Length - 1] == ']') return t.Substring(1, t.Length - 2).Trim();
            return null;
        }

        private static readonly Regex Asignacion = new Regex("^\\s*([^#;=\\[\\s][^=]*?)\\s*=\\s*(.*?)\\s*$", RegexOptions.CultureInvariant);

        private static bool LeerClave(string linea, out string clave, out string valor)
        {
            clave = null;
            valor = null;
            Match m = Asignacion.Match(linea);
            if (!m.Success) return false;
            clave = m.Groups[1].Value;
            valor = m.Groups[2].Value;
            return true;
        }

        /// <summary>Texto → bytes conservando la marca BOM si el archivo la traía.</summary>
        public static byte[] Codificar(string texto, bool conBom)
        {
            return new UTF8Encoding(conBom).GetBytes(conBom ? "﻿" + texto : texto);
        }

        /// <summary>Bytes → texto; indica si traía BOM.</summary>
        public static string Decodificar(byte[] bytes, out bool conBom)
        {
            conBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            int desde = conBom ? 3 : 0;
            return new UTF8Encoding(false).GetString(bytes, desde, bytes.Length - desde);
        }
    }
}
