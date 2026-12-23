using System;
using System.Collections.Generic;
using System.IO;

namespace EscapistsLAN.Instalador
{
    /// <summary>Encuentra la carpeta de The Escapists 2: registro de Steam → libraryfolders.vdf (formato nuevo y antiguo) →
    /// appmanifest_641990.acf → installdir. Solo lee.</summary>
    public sealed class BuscadorJuego
    {
        private readonly IRegistroSteam registro;

        public BuscadorJuego(IRegistroSteam registro)
        {
            this.registro = registro;
        }

        /// <summary>Una carpeta vale si tiene TheEscapists2.exe y TheEscapists2_Data\Managed\Assembly-CSharp.dll.</summary>
        public static bool EsCarpetaDelJuego(string carpeta)
        {
            try
            {
                if (string.IsNullOrEmpty(carpeta)) return false;
                return File.Exists(Path.Combine(carpeta, Constantes.ExeJuego))
                    && File.Exists(Path.Combine(carpeta, Constantes.EnsamblajeJuego));
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Carpetas válidas del juego, sin repetir. Normalmente una.</summary>
        public List<string> Buscar()
        {
            List<string> encontradas = new List<string>();
            foreach (string biblioteca in Bibliotecas())
            {
                string acf = Leer(Path.Combine(biblioteca, "steamapps\\appmanifest_" + Constantes.AppIdSteamJuego + ".acf"));
                string carpeta = CarpetaDeManifiesto(biblioteca, acf);
                if (carpeta != null && EsCarpetaDelJuego(carpeta) && !Contiene(encontradas, carpeta)) encontradas.Add(carpeta);
            }
            return encontradas;
        }

        /// <summary>Carpetas de Steam y de sus bibliotecas, sin repetir.</summary>
        public List<string> Bibliotecas()
        {
            List<string> lista = new List<string>();
            foreach (string raiz in new string[] { registro.SteamPathUsuario(), registro.InstallPathMaquina() })
            {
                string r = Normalizar(raiz);
                if (r == null) continue;
                Anadir(lista, r);
                string vdf = Leer(Path.Combine(r, "steamapps\\libraryfolders.vdf"));
                if (vdf != null)
                    foreach (string p in LeerBibliotecas(vdf)) Anadir(lista, p);
            }
            return lista;
        }

        /// <summary>Rutas de biblioteca de un libraryfolders.vdf. Formato nuevo: «"0" { "path" "D:\\SteamLibrary" … }».
        /// Formato antiguo: «"1" "D:\\SteamLibrary"» (solo las claves numéricas).</summary>
        public static List<string> LeerBibliotecas(string textoVdf)
        {
            List<string> rutas = new List<string>();
            Dictionary<string, object> raiz = Vdf.Leer(textoVdf);
            Dictionary<string, object> carpetas = Vdf.Objeto(raiz, "libraryfolders");
            if (carpetas == null) return rutas;
            foreach (KeyValuePair<string, object> kv in carpetas)
            {
                string valor = kv.Value as string;
                Dictionary<string, object> sub = kv.Value as Dictionary<string, object>;
                string ruta = null;
                if (sub != null) ruta = Vdf.Texto(sub, "path");
                else if (valor != null && EsNumero(kv.Key)) ruta = valor;
                ruta = Normalizar(ruta);
                if (ruta != null) Anadir(rutas, ruta);
            }
            return rutas;
        }

        /// <summary>De un appmanifest_641990.acf saca «&lt;biblioteca&gt;\steamapps\common\&lt;installdir&gt;» (null si no se entiende).</summary>
        public static string CarpetaDeManifiesto(string biblioteca, string textoAcf)
        {
            if (textoAcf == null) return null;
            Dictionary<string, object> estado = Vdf.Objeto(Vdf.Leer(textoAcf), "AppState");
            string instalacion = Vdf.Texto(estado, "installdir");
            if (string.IsNullOrEmpty(instalacion)) return null;
            try
            {
                return Path.GetFullPath(Path.Combine(biblioteca, "steamapps\\common\\" + instalacion)).TrimEnd('\\');
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool EsNumero(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (c < '0' || c > '9') return false;
            return true;
        }

        private static string Normalizar(string ruta)
        {
            if (string.IsNullOrWhiteSpace(ruta)) return null;
            try
            {
                return Path.GetFullPath(ruta.Trim().Replace('/', '\\')).TrimEnd('\\');
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void Anadir(List<string> lista, string ruta)
        {
            if (!Contiene(lista, ruta)) lista.Add(ruta);
        }

        private static bool Contiene(List<string> lista, string ruta)
        {
            foreach (string s in lista) if (string.Equals(s, ruta, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string Leer(string ruta)
        {
            try
            {
                return File.Exists(ruta) ? File.ReadAllText(ruta) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
