using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace EscapistsLAN.Instalador
{
    /// <summary>Lo que el instalador necesita saber del sistema y que las pruebas sustituyen.</summary>
    public interface IProcesos
    {
        /// <summary>¿Hay un TheEscapists2 en marcha que use los archivos de esta carpeta? Si no se puede saber, true.</summary>
        bool JuegoAbiertoEn(string carpeta);
    }

    public interface IRegistroSteam
    {
        /// <summary>HKCU\Software\Valve\Steam, SteamPath (null si no está).</summary>
        string SteamPathUsuario();
        /// <summary>HKLM\SOFTWARE\WOW6432Node\Valve\Steam, InstallPath (null si no está).</summary>
        string InstallPathMaquina();
    }

    public sealed class Entorno
    {
        public IPaquete Paquete;
        public IProcesos Procesos;
        public IRegistroSteam Steam;
        public Func<DateTime> Ahora;
        /// <summary>El cortafuegos de Windows y el relanzamiento como administrador. Con cualquiera de los dos a null el
        /// instalador no mira ni toca el cortafuegos (así corren las pruebas que no van de eso).</summary>
        public ICortafuegos Cortafuegos;
        public IElevador Elevador;
        /// <summary>Abre el juego por Steam (solo lo usa el menú de Guia). Con null no se ofrece.</summary>
        public Action AbrirJuego;

        /// <summary>El único sitio que construye las piezas de verdad (también las del cortafuegos).</summary>
        public static Entorno Real()
        {
            Entorno e = new Entorno();
            e.Paquete = new PaqueteIncrustado();
            e.Procesos = new ProcesosReales();
            e.Steam = new RegistroSteamReal();
            e.Ahora = delegate { return DateTime.Now; };
            e.Cortafuegos = new CortafuegosWindows();
            e.Elevador = new ElevadorWindows();
            e.AbrirJuego = delegate
            {
                ProcessStartInfo psi = new ProcessStartInfo("steam://rungameid/" + Constantes.AppIdSteamJuego);
                psi.UseShellExecute = true;
                using (Process p = Process.Start(psi)) { }
            };
            return e;
        }
    }

    /// <summary>Mira los procesos TheEscapists2 y compara la carpeta de su .exe con la del juego que se va a tocar: así otra
    /// copia del juego abierta en otro sitio (por ejemplo una de pruebas) no impide instalar en esta.</summary>
    public sealed class ProcesosReales : IProcesos
    {
        private readonly string nombreProceso;

        public ProcesosReales() : this(Constantes.ProcesoJuego)
        {
        }

        /// <summary>Con otro nombre de proceso solo para las pruebas (un proceso falso que no se confunda con el juego).</summary>
        public ProcesosReales(string nombreProceso)
        {
            this.nombreProceso = nombreProceso;
        }

        public bool JuegoAbiertoEn(string carpeta)
        {
            string buscada = Normalizar(carpeta);
            Process[] procesos = Process.GetProcessesByName(nombreProceso);
            try
            {
                foreach (Process p in procesos)
                {
                    string exe = null;
                    try
                    {
                        if (p.HasExited) continue;
                        exe = p.MainModule.FileName;
                    }
                    catch (Exception)
                    {
                        // Sin permiso para leer su ruta: no se puede descartar que sea el de esta carpeta.
                        return true;
                    }
                    if (string.Equals(Normalizar(Path.GetDirectoryName(exe)), buscada, StringComparison.OrdinalIgnoreCase)) return true;
                }
                return false;
            }
            finally
            {
                foreach (Process p in procesos) p.Dispose();
            }
        }

        private static string Normalizar(string ruta)
        {
            return Path.GetFullPath(ruta).TrimEnd('\\', '/');
        }
    }

    public sealed class RegistroSteamReal : IRegistroSteam
    {
        public string SteamPathUsuario()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey("Software\\Valve\\Steam"))
                {
                    return k == null ? null : k.GetValue("SteamPath") as string;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        public string InstallPathMaquina()
        {
            try
            {
                // La vista de 32 bits es la clave WOW6432Node tanto si el instalador corre como 32 como si corre como 64 bits.
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
                using (RegistryKey k = baseKey.OpenSubKey("SOFTWARE\\Valve\\Steam"))
                {
                    return k == null ? null : k.GetValue("InstallPath") as string;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
