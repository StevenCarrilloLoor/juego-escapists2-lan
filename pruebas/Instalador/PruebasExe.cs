// Pruebas N50-N53: el exe de verdad (distribucion\bin\Escapists-2-LAN-Instalar.exe, copiado a %TEMP% y lanzado como proceso)
// contra carpetas de juego falsas, y la comparación con la instancia del laboratorio. Si falta el exe o el laboratorio, la
// prueba se salta y lo dice; no cuenta como fallo.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using EscapistsLAN.Instalador;

namespace PruebasInstalador
{
    internal static class PruebasExe
    {
        private const string InstanciaLab = "D:\\EscapistsLaboratorio\\instancias\\a";
        private static string exeCopiado;

        public static void Registrar()
        {
            Programa.Registrar("N50 exe real: comprobar, instalar, repetir y quitar contra una carpeta falsa", N50);
            Programa.Registrar("N51 exe real: lo que instala coincide con la instancia del laboratorio (huellas y punto de entrada)", N51);
            Programa.Registrar("N52 exe real: rechazos, ayuda y códigos de salida", N52);
            Programa.Registrar("N53 exe real: BepInEx ajeno de 64 bits no se toca", N53);
        }

        /// <summary>Copia el exe a una carpeta de %TEMP% (fuera de la carpeta del proyecto, como lo abre quien lo descarga) y devuelve la ruta.</summary>
        internal static string Exe()
        {
            if (exeCopiado != null) return exeCopiado;
            if (string.IsNullOrEmpty(Programa.ExeInstalador) || !File.Exists(Programa.ExeInstalador))
                throw new SaltarPrueba("no hay exe compilado (" + Programa.ExeInstalador + "): ejecuta distribucion\\compilar.ps1 o pasa --exe");
            string dir = Path.Combine(Mundo.Base, "exe");
            Directory.CreateDirectory(dir);
            exeCopiado = Path.Combine(dir, "Escapists-2-LAN-Instalar.exe");
            File.Copy(Programa.ExeInstalador, exeCopiado, true);
            return exeCopiado;
        }

        internal static int Correr(string argumentos, out string salida)
        {
            ProcessStartInfo psi = new ProcessStartInfo(Exe(), argumentos);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardInput = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            using (Process p = Process.Start(psi))
            {
                p.StandardInput.Close();   // entrada cerrada: con --carpeta no se confirma nada, y la pregunta del cortafuegos al final de instalar se contesta sola que no
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(120000))
                {
                    p.Kill();
                    throw new FalloPrueba("el instalador no terminó en 2 minutos");
                }
                salida = o + e;
                return p.ExitCode;
            }
        }

        internal static string Carpeta(string juego)
        {
            return "--carpeta \"" + juego + "\"";
        }

        private static void N50()
        {
            string j = Mundo.JuegoFalso();
            List<string> original = Mundo.Foto(j, true);
            string s;

            Afirmar.Igual(0, Correr("comprobar " + Carpeta(j), out s), "comprobar: " + s);
            Afirmar.Contiene("no hay.", s, "comprobar dice que no hay BepInEx");
            Afirmar.Contiene("pondría BepInEx 5.4.23.6 y el mod ", s, "comprobar dice qué haría (con la versión de BepInEx del paquete)");
            Afirmar.MismaFoto(original, Mundo.Foto(j, true), "comprobar solo lee");

            Afirmar.Igual(0, Correr("instalar " + Carpeta(j), out s), "instalar: " + s);
            Afirmar.Contiene(Textos.Listo, s, "instalar dice que acabó");
            Afirmar.Existe(Path.Combine(j, "winhttp.dll"), "winhttp.dll");
            Afirmar.Existe(Path.Combine(j, "doorstop_config.ini"), "doorstop_config.ini");
            Afirmar.Existe(Path.Combine(j, ".doorstop_version"), ".doorstop_version");
            Afirmar.Existe(Path.Combine(j, "BepInEx\\core\\BepInEx.dll"), "BepInEx.dll");
            Afirmar.Existe(Path.Combine(j, "BepInEx\\core\\0Harmony.dll"), "0Harmony.dll");
            Afirmar.Existe(Path.Combine(j, Constantes.RutaMod), "el mod");
            Afirmar.Cierto(ConfigBepInEx.TieneEntrada(Mundo.Leer(j, Constantes.RutaCfg)), "cfg con el punto de entrada");
            Afirmar.Igual(0, Directory.GetFiles(Path.Combine(j, "BepInEx\\core"), "*.xml").Length, "los .xml de documentación no se instalan");
            RegistroInstalacion reg = RegistroInstalacion.Cargar(j);
            Afirmar.Cierto(reg != null && reg.BepInExNuestro, "registro con BepInEx nuestro");
            Afirmar.Igual(Huella.DeArchivo(Path.Combine(j, Constantes.RutaMod)), reg.Buscar(Constantes.RutaMod).Sha256, "huella del mod en el registro");

            // El mod instalado es el de plugin\bin (la huella de la DLL de verdad).
            string dllMod = Path.Combine(Programa.Raiz, "plugin\\bin\\EscapistsLAN.dll");
            if (File.Exists(dllMod))
                Afirmar.Igual(Huella.DeArchivo(dllMod), Huella.DeArchivo(Path.Combine(j, Constantes.RutaMod)), "el mod instalado es el de plugin\\bin");

            List<string> instalado = Mundo.Foto(j, true);
            Afirmar.Igual(0, Correr("comprobar " + Carpeta(j), out s), "comprobar tras instalar: " + s);
            Afirmar.Contiene("al día", s, "comprobar dice que el mod está al día");
            Afirmar.Igual(0, Correr("instalar " + Carpeta(j), out s), "repetir instalar: " + s);
            Afirmar.Contiene("Ya estaba todo instalado", s, "repetir lo dice");
            Afirmar.MismaFoto(instalado, Mundo.Foto(j, true), "repetir instalar no cambia nada");

            Afirmar.Igual(0, Correr("quitar " + Carpeta(j), out s), "quitar: " + s);
            Afirmar.Contiene(Textos.ModQuitado, s, "quitar lo dice");
            Afirmar.MismaFoto(original, Mundo.Foto(j, true), "instalar y quitar con el exe de verdad");
        }

        private static void N51()
        {
            if (!Directory.Exists(InstanciaLab + "\\BepInEx\\core"))
                throw new SaltarPrueba("no existe la instancia del laboratorio " + InstanciaLab + ": no se compara");
            string j = Mundo.JuegoFalso();
            string s;
            Afirmar.Igual(0, Correr("instalar " + Carpeta(j), out s), "instalar: " + s);

            // Todas las DLL de core de la instancia están y con la misma huella; no hay más DLL de core que las suyas.
            string[] dllsLab = Directory.GetFiles(InstanciaLab + "\\BepInEx\\core", "*.dll");
            string[] dllsNuestras = Directory.GetFiles(Path.Combine(j, "BepInEx\\core"), "*.dll");
            Afirmar.Cierto(dllsLab.Length >= 10, "la instancia tiene sus DLL de core (" + dllsLab.Length + ")");
            Afirmar.Igual(dllsLab.Length, dllsNuestras.Length, "mismo número de DLL de core");
            foreach (string lab in dllsLab)
            {
                string nuestra = Path.Combine(j, "BepInEx\\core\\" + Path.GetFileName(lab));
                Afirmar.Existe(nuestra, "DLL de core " + Path.GetFileName(lab));
                Afirmar.Igual(Huella.DeArchivo(lab), Huella.DeArchivo(nuestra), "huella de " + Path.GetFileName(lab));
            }
            foreach (string suelto in new string[] { "winhttp.dll", "doorstop_config.ini", ".doorstop_version" })
                Afirmar.Igual(Huella.DeArchivo(Path.Combine(InstanciaLab, suelto)), Huella.DeArchivo(Path.Combine(j, suelto)), "huella de " + suelto);

            // El punto de entrada del cfg es el mismo.
            Dictionary<string, string> lab2 = ConfigBepInEx.LeerValores(File.ReadAllText(InstanciaLab + "\\BepInEx\\config\\BepInEx.cfg"));
            Dictionary<string, string> nuestro = ConfigBepInEx.LeerValores(Mundo.Leer(j, Constantes.RutaCfg));
            foreach (string clave in new string[] { "Assembly", "Type", "Method" })
            {
                string k = Constantes.SeccionEntrada + "|" + clave;
                Afirmar.Igual(lab2[k], nuestro[k], "punto de entrada " + clave);
            }
            // Y la consola de BepInEx apagada, como en el laboratorio.
            Afirmar.Igual(lab2["Logging.Console|Enabled"], nuestro["Logging.Console|Enabled"], "consola de BepInEx");
        }

        private static void N52()
        {
            string s;
            Afirmar.Igual(0, Correr("--ayuda", out s), "ayuda");
            Afirmar.Contiene("comprobar", s, "la ayuda");
            Afirmar.Contiene("--borrar-ajustes", s, "la ayuda lista --borrar-ajustes");
            Afirmar.Igual(1, Correr("", out s), "sin argumentos");
            Afirmar.Igual(1, Correr("hacer", out s), "orden desconocida");

            string noJuego = Mundo.CarpetaNueva("nojuego");
            List<string> antes = Mundo.Foto(noJuego, true);
            Afirmar.Igual(1, Correr("instalar " + Carpeta(noJuego), out s), "carpeta que no es el juego: " + s);
            Afirmar.Contiene("no parece la de The Escapists 2", s, "mensaje");
            Afirmar.Igual(1, Correr("quitar " + Carpeta(noJuego), out s), "quitar en carpeta que no es el juego");
            Afirmar.MismaFoto(antes, Mundo.Foto(noJuego, true), "no se crea nada");

            // Un juego con BepInEx de 6.x: se rechaza con código 1.
            string j = Mundo.JuegoFalso();
            Mundo.PonerBepInExAjeno(j, "6.0.0.738", Pe.Maquina32, "BepInEx.Core.dll");
            List<string> antesJ = Mundo.Foto(j, true);
            Afirmar.Igual(1, Correr("instalar " + Carpeta(j), out s), "BepInEx 6.x: " + s);
            Afirmar.Contiene("BepInEx 5", s, "dice qué hace falta");
            Afirmar.MismaFoto(antesJ, Mundo.Foto(j, true), "BepInEx 6.x no cambia");
        }

        private static void N53()
        {
            string j = Mundo.JuegoFalso();
            Mundo.PonerBepInExAjeno(j, "5.4.23.6", Pe.Maquina64, "BepInEx.dll");
            List<string> antes = Mundo.Foto(j, true);
            string s;
            Afirmar.Igual(1, Correr("instalar " + Carpeta(j), out s), "64 bits: " + s);
            Afirmar.Contiene("64 bits", s, "dice por qué");
            Afirmar.MismaFoto(antes, Mundo.Foto(j, true), "64 bits no cambia");
            Afirmar.Igual(0, Correr("comprobar " + Carpeta(j), out s), "comprobar con 64 bits: " + s);
            Afirmar.Contiene("de 64 bits", s, "comprobar lo cuenta");
        }
    }
}
