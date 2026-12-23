using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace EscapistsLAN.Instalador
{
    /// <summary>Un archivo que el instalador sabe poner: su ruta relativa a la carpeta del juego (con barra invertida), sus
    /// bytes y su huella.</summary>
    public sealed class ArchivoPaquete
    {
        public readonly string Ruta;
        public readonly byte[] Bytes;
        public readonly string Sha256;

        public ArchivoPaquete(string ruta, byte[] bytes)
        {
            Ruta = ruta;
            Bytes = bytes;
            Sha256 = Huella.Sha256(bytes);
        }
    }

    /// <summary>Lo que lleva el instalador dentro: BepInEx 5.4 de 32 bits y el mod. En el exe son recursos; las pruebas lo
    /// sustituyen por uno en memoria.</summary>
    public interface IPaquete
    {
        /// <summary>winhttp.dll, doorstop_config.ini, .doorstop_version y BepInEx\core\*.dll.</summary>
        IList<ArchivoPaquete> ArchivosBepInEx { get; }
        /// <summary>BepInEx\plugins\EscapistsLAN\EscapistsLAN.dll.</summary>
        ArchivoPaquete Mod { get; }
        string VersionMod { get; }
        string VersionBepInEx { get; }
    }

    /// <summary>El paquete de verdad: los recursos que compilar.ps1 mete en el exe con /resource.
    /// Nombres: «bepinex/&lt;ruta con barras&gt;», «mod/EscapistsLAN.dll», «meta/version-mod.txt», «meta/version-bepinex.txt».</summary>
    public sealed class PaqueteIncrustado : IPaquete
    {
        private readonly List<ArchivoPaquete> bepinex = new List<ArchivoPaquete>();
        private readonly ArchivoPaquete mod;
        private readonly string versionMod;
        private readonly string versionBepInEx;

        public PaqueteIncrustado() : this(Assembly.GetExecutingAssembly())
        {
        }

        public PaqueteIncrustado(Assembly ensamblado)
        {
            ArchivoPaquete modLeido = null;
            string vMod = null, vBep = null;
            foreach (string nombre in ensamblado.GetManifestResourceNames())
            {
                if (nombre.StartsWith("bepinex/", StringComparison.Ordinal))
                    bepinex.Add(new ArchivoPaquete(nombre.Substring("bepinex/".Length).Replace('/', '\\'), Leer(ensamblado, nombre)));
                else if (nombre == "mod/EscapistsLAN.dll")
                    modLeido = new ArchivoPaquete(Constantes.RutaMod, Leer(ensamblado, nombre));
                else if (nombre == "meta/version-mod.txt")
                    vMod = System.Text.Encoding.UTF8.GetString(Leer(ensamblado, nombre)).Trim();
                else if (nombre == "meta/version-bepinex.txt")
                    vBep = System.Text.Encoding.UTF8.GetString(Leer(ensamblado, nombre)).Trim();
            }
            if (bepinex.Count == 0 || modLeido == null || string.IsNullOrEmpty(vMod) || string.IsNullOrEmpty(vBep))
                throw new InvalidOperationException(Textos.PaqueteIncompleto);
            bepinex.Sort(delegate(ArchivoPaquete a, ArchivoPaquete b) { return string.CompareOrdinal(a.Ruta, b.Ruta); });
            mod = modLeido;
            versionMod = vMod;
            versionBepInEx = vBep;
        }

        /// <summary>Las licencias de BepInEx y de lo que trae (van dentro del exe: LGPL y MIT piden acompañarlas).</summary>
        public static string Licencias()
        {
            return System.Text.Encoding.UTF8.GetString(Leer(Assembly.GetExecutingAssembly(), "meta/licencias.txt")).Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        private static byte[] Leer(Assembly ensamblado, string nombre)
        {
            using (Stream s = ensamblado.GetManifestResourceStream(nombre))
            using (MemoryStream ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        public IList<ArchivoPaquete> ArchivosBepInEx { get { return bepinex; } }
        public ArchivoPaquete Mod { get { return mod; } }
        public string VersionMod { get { return versionMod; } }
        public string VersionBepInEx { get { return versionBepInEx; } }
    }
}
