// Constantes del instalador de Escapists 2 LAN: rutas dentro de la carpeta del juego, roles del registro y el contenido
// del BepInEx.cfg que se escribe. Sin consola ni ventana: lo usan la consola y la ventana futura.
using System.Collections.Generic;

namespace EscapistsLAN.Instalador
{
    public static class Constantes
    {
        public const string VersionInstalador = "0.2.0";

        /// <summary>El nombre con el que se reparte (sin espacios: GitHub los cambia por puntos). Lo repiten los textos.</summary>
        public const string NombreExe = "Escapists-2-LAN-Instalar.exe";

        // Identificadores públicos del juego en Steam (no son secretos: salen en la URL de la tienda).
        public const string AppIdSteamJuego = "641990";
        public const string ProcesoJuego = "TheEscapists2";

        // Archivos del juego. El instalador solo los LEE: nunca escribe, cambia ni borra nada de esta lista.
        public const string ExeJuego = "TheEscapists2.exe";
        public const string SteamApi = "steam_api.dll";
        public const string CarpetaDatos = "TheEscapists2_Data";
        public const string EnsamblajeJuego = "TheEscapists2_Data\\Managed\\Assembly-CSharp.dll";

        // Lo que pone BepInEx (rutas relativas a la carpeta del juego, con barra invertida).
        public const string Winhttp = "winhttp.dll";
        public const string DoorstopConfig = "doorstop_config.ini";
        public const string DoorstopVersion = ".doorstop_version";
        public const string CarpetaBepInEx = "BepInEx";
        public const string CarpetaCore = "BepInEx\\core";
        public const string CarpetaPlugins = "BepInEx\\plugins";
        public const string RutaCfg = "BepInEx\\config\\BepInEx.cfg";
        public const string RutaLog = "BepInEx\\LogOutput.log";
        public const string CarpetaCache = "BepInEx\\cache";

        // Lo nuestro.
        public const string NombreCarpetaMod = "EscapistsLAN";
        public const string CarpetaMod = "BepInEx\\plugins\\EscapistsLAN";
        public const string RutaMod = "BepInEx\\plugins\\EscapistsLAN\\EscapistsLAN.dll";
        public const string RutaRegistro = "BepInEx\\plugins\\EscapistsLAN\\instalacion.json";
        public const string RutaAjustes = "BepInEx\\config\\escapistslan.cfg";
        public const string PrefijoCopiaCfg = "BepInEx.cfg.antes-de-escapistslan-";

        // La regla del cortafuegos de Windows que pone el instalador (orden «cortafuegos»). El nombre no cambia nunca: así se
        // reconoce después para comprobarla y quitarla.
        public const string NombreReglaCortafuegos = "Escapists 2 LAN (partidas por IP)";
        public const string DescripcionReglaCortafuegos =
            "Creada por el instalador de Escapists 2 LAN para que tus amigos entren en las partidas que creas (por VPN o LAN). "
            + "Se quita al quitar el mod con «" + NombreExe + "», con su orden «" + NombreExe + " cortafuegos --quitar» "
            + "o a mano en wf.msc (Reglas de entrada).";

        // Roles de cada archivo en instalacion.json.
        public const string RolBepInEx = "bepinex";
        public const string RolCfg = "cfg";
        public const string RolMod = "mod";

        // Punto de entrada de BepInEx para Unity 5.5 (MEDIDO en el laboratorio el 27-nov-2026; esclab\montaje.py, PUNTOS).
        public const string SeccionEntrada = "Preloader.Entrypoint";

        public static readonly KeyValuePair<string, string>[] PuntoDeEntrada = new KeyValuePair<string, string>[]
        {
            new KeyValuePair<string, string>("Assembly", "UnityEngine.dll"),
            new KeyValuePair<string, string>("Type", "Application"),
            new KeyValuePair<string, string>("Method", ".cctor")
        };

        // Mismo contenido que la constante CFG de ..\Escapists Laboratorio\esclab\montaje.py (solo cambia la primera línea).
        public static string CfgNuestro()
        {
            string[] lineas = new string[]
            {
                "## Generado por el instalador de Escapists 2 LAN. Lo que falte lo anade BepInEx con su valor por defecto.",
                "[Caching]",
                "EnableAssemblyCache = true",
                "",
                "[Chainloader]",
                "HideManagerGameObject = false",
                "",
                "[Harmony.Logger]",
                "LogChannels = Warn, Error",
                "",
                "[Logging]",
                "UnityLogListening = true",
                "LogConsoleToUnityLog = false",
                "",
                "[Logging.Console]",
                "Enabled = false",
                "",
                "[Logging.Disk]",
                "WriteUnityLog = false",
                "AppendLog = false",
                "Enabled = true",
                "LogLevels = Fatal, Error, Warning, Message, Info",
                "",
                "[Preloader]",
                "ApplyRuntimePatches = true",
                "HarmonyBackend = auto",
                "DumpAssemblies = false",
                "LoadDumpedAssemblies = false",
                "BreakBeforeLoadAssemblies = false",
                "",
                "[Preloader.Entrypoint]",
                "Assembly = " + PuntoDeEntrada[0].Value,
                "Type = " + PuntoDeEntrada[1].Value,
                "Method = " + PuntoDeEntrada[2].Value,
                ""
            };
            return string.Join("\r\n", lineas);
        }
    }
}
