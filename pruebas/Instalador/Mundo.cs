// El «mundo» de las pruebas del instalador: carpetas de juego falsas bajo %TEMP%, un paquete de pega en memoria, dobles del
// sistema y una foto de carpeta (archivos con su huella y, si se pide, su fecha, más las carpetas) para comparar antes y después.
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EscapistsLAN.Instalador;
using Microsoft.CSharp;

namespace PruebasInstalador
{
    internal sealed class ProcesosFalsos : IProcesos
    {
        public bool Abierto;

        public bool JuegoAbiertoEn(string carpeta)
        {
            return Abierto;
        }
    }

    internal sealed class SteamFalso : IRegistroSteam
    {
        public string Usuario;
        public string Maquina;

        public string SteamPathUsuario()
        {
            return Usuario;
        }

        public string InstallPathMaquina()
        {
            return Maquina;
        }
    }

    /// <summary>Un paquete en memoria con la misma forma que el de verdad: winhttp.dll, los dos archivos de doorstop y unas
    /// cuantas DLL de core (BepInEx.dll con versión de verdad, compilada al vuelo), más un mod de pega.</summary>
    internal sealed class PaqueteDePrueba : IPaquete
    {
        private readonly List<ArchivoPaquete> archivos = new List<ArchivoPaquete>();
        private readonly ArchivoPaquete mod;
        private readonly string versionMod;

        public PaqueteDePrueba() : this("0.1.0", "mod de pega 0.1.0")
        {
        }

        public PaqueteDePrueba(string versionMod, string contenidoMod)
        {
            this.versionMod = versionMod;
            archivos.Add(new ArchivoPaquete(".doorstop_version", Encoding.ASCII.GetBytes("4.6.0")));
            archivos.Add(new ArchivoPaquete("doorstop_config.ini", Encoding.ASCII.GetBytes("[General]\r\nenabled = true\r\ntarget_assembly=BepInEx\\core\\BepInEx.Preloader.dll\r\n")));
            archivos.Add(new ArchivoPaquete("winhttp.dll", Mundo.PeFalso(Pe.Maquina32, "winhttp nuestro")));
            archivos.Add(new ArchivoPaquete("BepInEx\\core\\0Harmony.dll", Encoding.ASCII.GetBytes("harmony de pega")));
            archivos.Add(new ArchivoPaquete("BepInEx\\core\\BepInEx.dll", Mundo.DllFalsa("5.4.23.6", "anycpu")));
            archivos.Add(new ArchivoPaquete("BepInEx\\core\\BepInEx.Preloader.dll", Encoding.ASCII.GetBytes("preloader de pega")));
            archivos.Add(new ArchivoPaquete("BepInEx\\core\\Mono.Cecil.dll", Encoding.ASCII.GetBytes("cecil de pega")));
            mod = new ArchivoPaquete(Constantes.RutaMod, Encoding.ASCII.GetBytes(contenidoMod));
        }

        public IList<ArchivoPaquete> ArchivosBepInEx { get { return archivos; } }
        public ArchivoPaquete Mod { get { return mod; } }
        public string VersionMod { get { return versionMod; } }
        public string VersionBepInEx { get { return "5.4.23.6"; } }
    }

    internal static class Mundo
    {
        public static string Base;
        private static int contador;
        private static readonly Dictionary<string, byte[]> dllsFalsas = new Dictionary<string, byte[]>();

        public static void Iniciar()
        {
            Base = Path.Combine(Path.GetTempPath(), "escapistslan-pruebas-instalador-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            Directory.CreateDirectory(Base);
        }

        public static void Limpiar()
        {
            try
            {
                if (Base == null || !Directory.Exists(Base)) return;
                foreach (string f in Directory.GetFiles(Base, "*", SearchOption.AllDirectories))
                    File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(Base, true);
            }
            catch (Exception e)
            {
                Console.WriteLine("(No pude borrar la carpeta temporal " + Base + ": " + e.Message + ")");
            }
        }

        public static string CarpetaNueva(string nombre)
        {
            string c = Path.Combine(Base, nombre + "-" + (++contador));
            Directory.CreateDirectory(c);
            return c;
        }

        // ---- carpetas de juego falsas ----

        public static readonly DateTime FechaVieja = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        public static string JuegoFalso()
        {
            string j = CarpetaNueva("juego");
            Poner(j, Constantes.ExeJuego, "MZ exe del juego (de pega)");
            Poner(j, Constantes.SteamApi, "steam_api de pega");
            Poner(j, Constantes.EnsamblajeJuego, "Assembly-CSharp de pega");
            Poner(j, "TheEscapists2_Data\\resources.assets", "recursos de pega");
            Poner(j, "TheEscapists2_Data\\Managed\\UnityEngine.dll", "unity de pega");
            return j;
        }

        /// <summary>Crea un archivo de texto con fecha vieja (así cualquier escritura posterior se nota en la fecha).</summary>
        public static void Poner(string carpeta, string rel, string texto)
        {
            Poner(carpeta, rel, Encoding.UTF8.GetBytes(texto));
        }

        public static void Poner(string carpeta, string rel, byte[] bytes)
        {
            string ruta = Path.Combine(carpeta, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(ruta));
            File.WriteAllBytes(ruta, bytes);
            File.SetLastWriteTimeUtc(ruta, FechaVieja);
        }

        public static string RutaDe(string carpeta, string rel)
        {
            return Path.Combine(carpeta, rel);
        }

        /// <summary>Un BepInEx «de otro»: winhttp.dll con la arquitectura dada y core con BepInEx.dll de la versión dada.</summary>
        public static void PonerBepInExAjeno(string juego, string version, int maquina, string nombreCore)
        {
            Poner(juego, "winhttp.dll", PeFalso(maquina, "winhttp ajeno"));
            Poner(juego, "doorstop_config.ini", "[General]\r\nenabled = true\r\n; de otro\r\n");
            Poner(juego, ".doorstop_version", "4.0.0");
            Poner(juego, "BepInEx\\core\\" + nombreCore, DllFalsa(version, "anycpu"));
            Poner(juego, "BepInEx\\core\\0Harmony.dll", "harmony ajeno");
        }

        // ---- piezas falsas ----

        /// <summary>Un «PE» mínimo: cabecera MZ, e_lfanew en 0x80, «PE\0\0» y el campo Machine. Con relleno distinto por semilla.</summary>
        public static byte[] PeFalso(int maquina, string semilla)
        {
            byte[] b = new byte[512];
            b[0] = (byte)'M';
            b[1] = (byte)'Z';
            b[0x3C] = 0x80;
            b[0x80] = (byte)'P';
            b[0x81] = (byte)'E';
            b[0x84] = (byte)(maquina & 0xFF);
            b[0x85] = (byte)((maquina >> 8) & 0xFF);
            byte[] s = Encoding.UTF8.GetBytes(semilla);
            Array.Copy(s, 0, b, 0x100, Math.Min(s.Length, 200));
            return b;
        }

        /// <summary>Una DLL de verdad (compilada con el csc de Windows) con la versión de archivo dada; así FileVersionInfo la lee.</summary>
        public static byte[] DllFalsa(string version, string plataforma)
        {
            string clave = version + "|" + plataforma;
            byte[] b;
            if (dllsFalsas.TryGetValue(clave, out b)) return b;
            string salida = Path.Combine(Base, "falsa-" + (++contador) + ".dll");
            CompilerParameters cp = new CompilerParameters();
            cp.GenerateExecutable = false;
            cp.GenerateInMemory = false;
            cp.OutputAssembly = salida;
            cp.CompilerOptions = "/platform:" + plataforma + " /optimize";
            string fuente = "using System.Reflection; [assembly: AssemblyVersion(\"" + version + "\")] [assembly: AssemblyFileVersion(\"" + version
                + "\")] namespace Falso { public class Clase { } }";
            using (CSharpCodeProvider prov = new CSharpCodeProvider())
            {
                CompilerResults r = prov.CompileAssemblyFromSource(cp, fuente);
                if (r.Errors.HasErrors) throw new FalloPrueba("No pude compilar la DLL falsa " + clave + ": " + r.Errors[0].ErrorText);
            }
            b = File.ReadAllBytes(salida);
            dllsFalsas[clave] = b;
            return b;
        }

        public static Entorno CrearEntorno(IPaquete paquete)
        {
            return CrearEntorno(paquete, new ProcesosFalsos(), new SteamFalso());
        }

        public static Entorno CrearEntorno(IPaquete paquete, ProcesosFalsos procesos, SteamFalso steam)
        {
            Entorno e = new Entorno();
            e.Paquete = paquete;
            e.Procesos = procesos;
            e.Steam = steam;
            DateTime t0 = new DateTime(2026, 11, 27, 18, 30, 0, DateTimeKind.Utc);
            int n = 0;
            e.Ahora = delegate { return t0.AddSeconds(n++); };
            return e;
        }

        public static Motor CrearMotor(IPaquete paquete)
        {
            return new Motor(CrearEntorno(paquete));
        }

        // ---- fotos de carpeta ----

        public static List<string> Foto(string carpeta, bool conFechas)
        {
            List<string> l = new List<string>();
            foreach (string d in Directory.GetDirectories(carpeta, "*", SearchOption.AllDirectories)) l.Add("D " + Rel(carpeta, d));
            foreach (string f in Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories))
                l.Add("F " + Rel(carpeta, f) + " " + Huella.DeArchivo(f) + (conFechas ? " " + File.GetLastWriteTimeUtc(f).Ticks : ""));
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        /// <summary>La foto de lo que el instalador no debe tocar nunca: el exe, steam_api.dll y todo TheEscapists2_Data.</summary>
        public static List<string> FotoProtegida(string carpeta)
        {
            List<string> l = new List<string>();
            foreach (string linea in Foto(carpeta, true))
            {
                if (linea.IndexOf(" " + Constantes.ExeJuego + " ", StringComparison.Ordinal) >= 0
                    || linea.IndexOf(" " + Constantes.SteamApi + " ", StringComparison.Ordinal) >= 0
                    || linea.IndexOf(" " + Constantes.CarpetaDatos, StringComparison.Ordinal) >= 0) l.Add(linea);
            }
            return l;
        }

        public static string Rel(string carpeta, string ruta)
        {
            return ruta.Substring(carpeta.Length).TrimStart('\\');
        }

        public static string Leer(string carpeta, string rel)
        {
            return File.ReadAllText(Path.Combine(carpeta, rel), Encoding.UTF8);
        }

        public static string[] Copias(string juego)
        {
            string dir = Path.Combine(juego, "BepInEx\\config");
            if (!Directory.Exists(dir)) return new string[0];
            return Directory.GetFiles(dir, Constantes.PrefijoCopiaCfg + "*");
        }
    }
}
