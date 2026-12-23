using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace EscapistsLAN.Instalador
{
    /// <summary>Lee la cabecera PE de un .dll para saber si es de 32 o de 64 bits (no lo carga ni lo ejecuta).</summary>
    public static class Pe
    {
        public const int Maquina32 = 0x14C;
        public const int Maquina64 = 0x8664;

        /// <summary>El campo Machine de la cabecera PE, o null si el archivo no es un PE.</summary>
        public static int? Maquina(string ruta)
        {
            try
            {
                using (FileStream f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    byte[] dos = new byte[0x40];
                    if (f.Read(dos, 0, dos.Length) != dos.Length || dos[0] != (byte)'M' || dos[1] != (byte)'Z') return null;
                    int inicioPe = BitConverter.ToInt32(dos, 0x3C);
                    if (inicioPe < 0 || inicioPe > f.Length - 6) return null;
                    f.Seek(inicioPe, SeekOrigin.Begin);
                    byte[] pe = new byte[6];
                    if (f.Read(pe, 0, 6) != 6) return null;
                    if (pe[0] != (byte)'P' || pe[1] != (byte)'E' || pe[2] != 0 || pe[3] != 0) return null;
                    return pe[4] | (pe[5] << 8);
                }
            }
            catch (IOException)
            {
                return null;
            }
        }
    }

    /// <summary>Decide qué BepInEx hay en la carpeta del juego mirando winhttp.dll, BepInEx\core y las huellas. Solo lee.</summary>
    public static class InspectorBepInEx
    {
        public static InfoBepInEx Inspeccionar(string carpeta, IPaquete paquete)
        {
            string win = Path.Combine(carpeta, Constantes.Winhttp);
            string core = Path.Combine(carpeta, Constantes.CarpetaCore);
            bool hayWin = File.Exists(win);
            bool hayCore = Directory.Exists(core) && Directory.GetFiles(core).Length > 0;
            bool hayDoorstop = File.Exists(Path.Combine(carpeta, Constantes.DoorstopConfig))
                || File.Exists(Path.Combine(carpeta, Constantes.DoorstopVersion));

            if (!hayWin && !hayCore && !hayDoorstop) return Info(TipoBepInEx.Ninguno, null, null);
            if (hayWin && !hayCore) return Info(TipoBepInEx.OtroCargador, null, "hay winhttp.dll pero no la carpeta BepInEx\\core");
            if (!hayWin && hayCore) return Info(TipoBepInEx.OtroCargador, null, "hay BepInEx\\core pero no winhttp.dll");
            if (!hayWin) return Info(TipoBepInEx.OtroCargador, null, "hay restos de un cargador (doorstop) sin winhttp.dll");

            int? maquina = Pe.Maquina(win);
            string version;
            int mayor;
            bool hayVersion = LeerVersion(core, out version, out mayor);
            if (maquina == null) return Info(TipoBepInEx.NoReconocido, version, "winhttp.dll no es una librería de Windows válida");
            if (maquina.Value == Pe.Maquina64) return Info(TipoBepInEx.De64Bits, version, null);
            if (maquina.Value != Pe.Maquina32)
                return Info(TipoBepInEx.OtroCargador, version, "winhttp.dll es de otra arquitectura (0x" + maquina.Value.ToString("X") + ")");
            if (!hayVersion) return Info(TipoBepInEx.OtroCargador, null, "BepInEx\\core no tiene BepInEx.dll");
            if (mayor >= 6) return Info(TipoBepInEx.Version6, version, null);
            if (mayor != 5) return Info(TipoBepInEx.OtroCargador, version, "la versión de BepInEx (" + version + ") no es la 5");

            return Info(EsNuestro(carpeta, paquete) ? TipoBepInEx.Nuestro : TipoBepInEx.Otro5x32, version, null);
        }

        /// <summary>Todos los archivos de BepInEx del paquete están en la carpeta con la misma huella SHA-256.</summary>
        public static bool EsNuestro(string carpeta, IPaquete paquete)
        {
            foreach (ArchivoPaquete f in paquete.ArchivosBepInEx)
            {
                string ruta = Path.Combine(carpeta, f.Ruta);
                if (!File.Exists(ruta) || Huella.DeArchivo(ruta) != f.Sha256) return false;
            }
            return true;
        }

        /// <summary>
        /// El registro dice que lo pusimos nosotros, falta algún archivo y los que quedan siguen como los dejamos: es el nuestro
        /// a medias (lo normal es que un antivirus se llevara winhttp.dll). Si alguien cambió uno, no se sabe qué quiere: null.
        /// </summary>
        public static InfoBepInEx NuestroAMedias(string carpeta, RegistroInstalacion registro)
        {
            if (registro == null || !registro.BepInExNuestro) return null;
            int faltan = 0;
            foreach (EntradaRegistro e in registro.Archivos)
            {
                if (e.Rol != Constantes.RolBepInEx) continue;
                string ruta = Path.Combine(carpeta, e.Ruta);
                if (!File.Exists(ruta)) faltan++;
                else if (Huella.DeArchivo(ruta) != e.Sha256) return null;
            }
            return faltan == 0 ? null : Info(TipoBepInEx.NuestroIncompleto, registro.BepInExVersion, faltan == 1 ? "falta 1 archivo" : "faltan " + faltan + " archivos");
        }

        private static InfoBepInEx Info(TipoBepInEx tipo, string version, string detalle)
        {
            InfoBepInEx i = new InfoBepInEx();
            i.Tipo = tipo;
            i.Version = version;
            i.Detalle = detalle;
            return i;
        }

        /// <summary>Versión de BepInEx: la del archivo BepInEx.Core.dll (6.x) o BepInEx.dll (5.x) de la carpeta core.</summary>
        private static bool LeerVersion(string core, out string texto, out int mayor)
        {
            texto = null;
            mayor = 0;
            foreach (string nombre in new string[] { "BepInEx.Core.dll", "BepInEx.dll" })
            {
                string ruta = Path.Combine(core, nombre);
                if (!File.Exists(ruta)) continue;
                int a = 0, b = 0, c = 0, d = 0;
                try
                {
                    FileVersionInfo fv = FileVersionInfo.GetVersionInfo(ruta);
                    a = fv.FileMajorPart; b = fv.FileMinorPart; c = fv.FileBuildPart; d = fv.FilePrivatePart;
                    if (a == 0 && b == 0 && c == 0 && d == 0)
                    {
                        Version v = AssemblyName.GetAssemblyName(ruta).Version;
                        a = v.Major; b = v.Minor; c = Math.Max(0, v.Build); d = Math.Max(0, v.Revision);
                    }
                }
                catch (Exception)
                {
                    continue;
                }
                if (a == 0 && b == 0 && c == 0 && d == 0) continue;
                mayor = a;
                texto = Formatear(a, b, c, d);
                return true;
            }
            return false;
        }

        /// <summary>«5.4.23.6» tal cual; «5.4.21.0» como «5.4.21».</summary>
        public static string Formatear(int a, int b, int c, int d)
        {
            List<int> partes = new List<int>(new int[] { a, b, c, d });
            while (partes.Count > 2 && partes[partes.Count - 1] == 0) partes.RemoveAt(partes.Count - 1);
            List<string> t = new List<string>();
            foreach (int p in partes) t.Add(p.ToString());
            return string.Join(".", t.ToArray());
        }
    }
}
