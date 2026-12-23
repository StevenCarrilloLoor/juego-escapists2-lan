using System;
using System.Collections.Generic;
using System.Text;

namespace EscapistsLAN.Instalador
{
    /// <summary>Lector mínimo del formato VDF/ACF de Valve (libraryfolders.vdf, appmanifest_*.acf): cadenas entre comillas con
    /// escapes, llaves y comentarios «//». Devuelve diccionarios anidados (sin distinguir mayúsculas) cuyos valores son
    /// string o Dictionary.</summary>
    public static class Vdf
    {
        public static Dictionary<string, object> Leer(string texto)
        {
            List<string> fichas = new List<string>();
            List<bool> sonCadena = new List<bool>();
            Trocear(texto ?? "", fichas, sonCadena);
            int pos = 0;
            return LeerObjeto(fichas, sonCadena, ref pos, true);
        }

        private static void Trocear(string t, List<string> fichas, List<bool> sonCadena)
        {
            int i = 0;
            while (i < t.Length)
            {
                char c = t[i];
                if (char.IsWhiteSpace(c) || c == '﻿') { i++; continue; }
                if (c == '/' && i + 1 < t.Length && t[i + 1] == '/')
                {
                    while (i < t.Length && t[i] != '\n') i++;
                    continue;
                }
                if (c == '{' || c == '}')
                {
                    fichas.Add(c.ToString());
                    sonCadena.Add(false);
                    i++;
                    continue;
                }
                StringBuilder sb = new StringBuilder();
                if (c == '"')
                {
                    i++;
                    while (i < t.Length && t[i] != '"')
                    {
                        if (t[i] == '\\' && i + 1 < t.Length)
                        {
                            char n = t[i + 1];
                            if (n == 'n') { sb.Append('\n'); i += 2; continue; }
                            if (n == 't') { sb.Append('\t'); i += 2; continue; }
                            if (n == '\\' || n == '"') { sb.Append(n); i += 2; continue; }
                            // Escape desconocido (ruta antigua sin duplicar la barra): se deja tal cual.
                            sb.Append('\\');
                            i++;
                            continue;
                        }
                        sb.Append(t[i]);
                        i++;
                    }
                    i++; // la comilla de cierre
                }
                else
                {
                    while (i < t.Length && !char.IsWhiteSpace(t[i]) && t[i] != '{' && t[i] != '}' && t[i] != '"') { sb.Append(t[i]); i++; }
                }
                fichas.Add(sb.ToString());
                sonCadena.Add(true);
            }
        }

        private static Dictionary<string, object> LeerObjeto(List<string> f, List<bool> cad, ref int pos, bool raiz)
        {
            Dictionary<string, object> d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            while (pos < f.Count)
            {
                if (!cad[pos] && f[pos] == "}")
                {
                    if (!raiz) pos++;
                    return d;
                }
                if (!cad[pos]) { pos++; continue; } // llave suelta
                string clave = f[pos++];
                if (pos >= f.Count) break;
                if (!cad[pos] && f[pos] == "{")
                {
                    pos++;
                    d[clave] = LeerObjeto(f, cad, ref pos, false);
                }
                else if (!cad[pos])
                {
                    continue;
                }
                else
                {
                    d[clave] = f[pos++];
                }
            }
            return d;
        }

        public static string Texto(Dictionary<string, object> d, string clave)
        {
            object v;
            if (d != null && d.TryGetValue(clave, out v)) return v as string;
            return null;
        }

        public static Dictionary<string, object> Objeto(Dictionary<string, object> d, string clave)
        {
            object v;
            if (d != null && d.TryGetValue(clave, out v)) return v as Dictionary<string, object>;
            return null;
        }
    }
}
