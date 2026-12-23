using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace EscapistsLAN.Instalador
{
    public sealed class EntradaRegistro
    {
        public string Ruta;     // relativa a la carpeta del juego, con barra invertida
        public string Sha256;
        public string Rol;      // bepinex | cfg | mod
    }

    /// <summary>BepInEx\plugins\EscapistsLAN\instalacion.json: lo que puso el instalador, para poder quitarlo después sin tocar
    /// nada que no sea suyo. En el archivo las rutas llevan barra normal; en memoria, barra invertida.</summary>
    public sealed class RegistroInstalacion
    {
        public string Instalador = "";
        public string ModVersion = "";
        public string FechaUtc = "";
        public bool BepInExNuestro;
        public string BepInExVersion = "";
        public readonly List<string> CopiasCfg = new List<string>();     // la primera es la original
        public readonly List<string> Carpetas = new List<string>();      // carpetas que creó el instalador
        public readonly List<EntradaRegistro> Archivos = new List<EntradaRegistro>();
        /// <summary>Este instalador puso la regla del cortafuegos para el juego de esta carpeta: «quitar» la quita.</summary>
        public bool CortafuegosRegla;
        /// <summary>Reglas de Windows que bloqueaban el juego y que el instalador quitó (con el sí aparte de la persona). No se recrean.</summary>
        public readonly List<string> BloqueosQuitados = new List<string>();

        public EntradaRegistro Buscar(string ruta)
        {
            foreach (EntradaRegistro e in Archivos)
                if (string.Equals(e.Ruta, ruta, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public void Poner(string ruta, string sha256, string rol)
        {
            EntradaRegistro e = Buscar(ruta);
            if (e == null)
            {
                e = new EntradaRegistro();
                e.Ruta = ruta;
                Archivos.Add(e);
            }
            e.Sha256 = sha256;
            e.Rol = rol;
        }

        public void QuitarRol(string rol)
        {
            Archivos.RemoveAll(delegate(EntradaRegistro e) { return e.Rol == rol; });
        }

        public void AnadirCarpeta(string ruta)
        {
            foreach (string c in Carpetas) if (string.Equals(c, ruta, StringComparison.OrdinalIgnoreCase)) return;
            Carpetas.Add(ruta);
        }

        public string ATexto()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\r\n");
            sb.Append("  \"instalador\": " + Cadena(Instalador) + ",\r\n");
            sb.Append("  \"mod_version\": " + Cadena(ModVersion) + ",\r\n");
            sb.Append("  \"fecha_utc\": " + Cadena(FechaUtc) + ",\r\n");
            sb.Append("  \"bepinex_nuestro\": " + (BepInExNuestro ? "true" : "false") + ",\r\n");
            sb.Append("  \"bepinex_version\": " + Cadena(BepInExVersion) + ",\r\n");
            sb.Append("  \"copias_cfg\": " + Lista(CopiasCfg) + ",\r\n");
            sb.Append("  \"carpetas_creadas\": " + Lista(Carpetas) + ",\r\n");
            // Solo si hay algo del cortafuegos: sin él, el archivo es idéntico al de antes de esta opción.
            if (CortafuegosRegla || BloqueosQuitados.Count > 0)
            {
                sb.Append("  \"cortafuegos_regla\": " + (CortafuegosRegla ? "true" : "false") + ",\r\n");
                sb.Append("  \"cortafuegos_bloqueos_quitados\": " + Lista(BloqueosQuitados, false) + ",\r\n");
            }
            sb.Append("  \"archivos\": [");
            for (int i = 0; i < Archivos.Count; i++)
            {
                EntradaRegistro e = Archivos[i];
                sb.Append(i == 0 ? "\r\n" : ",\r\n");
                sb.Append("    {\"ruta\": " + Cadena(e.Ruta.Replace('\\', '/')) + ", \"sha256\": " + Cadena(e.Sha256) + ", \"rol\": " + Cadena(e.Rol) + "}");
            }
            sb.Append(Archivos.Count == 0 ? "]\r\n" : "\r\n  ]\r\n");
            sb.Append("}\r\n");
            return sb.ToString();
        }

        /// <summary>Lee el JSON; null si no es un registro válido.</summary>
        public static RegistroInstalacion DeTexto(string json)
        {
            try
            {
                Dictionary<string, object> raiz = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (raiz == null) return null;
                RegistroInstalacion r = new RegistroInstalacion();
                r.Instalador = Cad(raiz, "instalador");
                r.ModVersion = Cad(raiz, "mod_version");
                r.FechaUtc = Cad(raiz, "fecha_utc");
                r.BepInExVersion = Cad(raiz, "bepinex_version");
                object nuestro;
                r.BepInExNuestro = raiz.TryGetValue("bepinex_nuestro", out nuestro) && nuestro is bool && (bool)nuestro;
                foreach (string s in ListaDeCadenas(raiz, "copias_cfg")) r.CopiasCfg.Add(s.Replace('/', '\\'));
                foreach (string s in ListaDeCadenas(raiz, "carpetas_creadas")) r.Carpetas.Add(s.Replace('/', '\\'));
                object regla;
                r.CortafuegosRegla = raiz.TryGetValue("cortafuegos_regla", out regla) && regla is bool && (bool)regla;
                r.BloqueosQuitados.AddRange(ListaDeCadenas(raiz, "cortafuegos_bloqueos_quitados"));
                object archivos;
                if (raiz.TryGetValue("archivos", out archivos) && archivos is IEnumerable)
                {
                    foreach (object o in (IEnumerable)archivos)
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) return null;
                        string ruta = Cad(d, "ruta"), sha = Cad(d, "sha256"), rol = Cad(d, "rol");
                        if (ruta.Length == 0 || sha.Length == 0 || rol.Length == 0) return null;
                        r.Poner(ruta.Replace('/', '\\'), sha, rol);
                    }
                }
                return r;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>El registro de una carpeta de juego, o null si no hay o no se entiende.</summary>
        public static RegistroInstalacion Cargar(string carpeta)
        {
            string ruta = Path.Combine(carpeta, Constantes.RutaRegistro);
            try
            {
                if (!File.Exists(ruta)) return null;
                return DeTexto(File.ReadAllText(ruta, Encoding.UTF8));
            }
            catch (IOException)
            {
                return null;
            }
        }

        private static string Cad(Dictionary<string, object> d, string clave)
        {
            object v;
            return d.TryGetValue(clave, out v) && v is string ? (string)v : "";
        }

        private static List<string> ListaDeCadenas(Dictionary<string, object> d, string clave)
        {
            List<string> r = new List<string>();
            object v;
            if (d.TryGetValue(clave, out v) && v is IEnumerable && !(v is string))
                foreach (object o in (IEnumerable)v) if (o is string) r.Add((string)o);
            return r;
        }

        private static string Lista(List<string> valores)
        {
            return Lista(valores, true);
        }

        /// <summary>Con <paramref name="sonRutas"/>, las barras invertidas se escriben como barras normales.</summary>
        private static string Lista(List<string> valores, bool sonRutas)
        {
            if (valores.Count == 0) return "[]";
            List<string> t = new List<string>();
            foreach (string v in valores) t.Add(Cadena(sonRutas ? v.Replace('\\', '/') : v));
            return "[" + string.Join(", ", t.ToArray()) + "]";
        }

        private static string Cadena(string s)
        {
            StringBuilder sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append("\\u" + ((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
