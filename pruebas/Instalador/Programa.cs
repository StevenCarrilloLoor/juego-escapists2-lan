// Pruebas sin juego del instalador de Escapists 2 LAN (distribucion\Instalador\): carpetas falsas bajo %TEMP%, un paquete de
// pega en memoria y, al final, el exe de verdad contra una carpeta falsa. Nada toca el juego real ni sus guardados.
// Uso: PruebasInstalador.exe [filtro] [--raiz <proyecto>] [--exe <instalador.exe>]
//      → sale con 0 si todo pasa; si no, con el número de fallos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;

namespace PruebasInstalador
{
    internal delegate void Prueba();

    internal static class Programa
    {
        private static readonly List<KeyValuePair<string, Prueba>> Pruebas = new List<KeyValuePair<string, Prueba>>();

        /// <summary>Carpeta del proyecto «Escapists 2 LAN» (la pasa probar-instalador.ps1).</summary>
        public static string Raiz = "";
        /// <summary>El exe de verdad (distribucion\bin\Escapists-2-LAN-Instalar.exe); vacío si no se compiló.</summary>
        public static string ExeInstalador = "";

        public static void Registrar(string nombre, Prueba p)
        {
            Pruebas.Add(new KeyValuePair<string, Prueba>(nombre, p));
        }

        private static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            string filtro = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--raiz" && i + 1 < args.Length) Raiz = args[++i];
                else if (args[i] == "--exe" && i + 1 < args.Length) ExeInstalador = args[++i];
                else filtro = args[i];
            }
            Mundo.Iniciar();
            PruebasMotor.Registrar();
            PruebasPartes.Registrar();
            PruebasExe.Registrar();
            PruebasCortafuegos.Registrar();
            PruebasGuia.Registrar();
            int fallos = 0, hechas = 0, saltadas = 0;
            Stopwatch total = Stopwatch.StartNew();
            try
            {
                foreach (KeyValuePair<string, Prueba> kv in Pruebas)
                {
                    if (filtro != null && kv.Key.IndexOf(filtro, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    hechas++;
                    Stopwatch sw = Stopwatch.StartNew();
                    string r;
                    try
                    {
                        kv.Value();
                        r = "OK   ";
                    }
                    catch (SaltarPrueba s)
                    {
                        saltadas++;
                        r = "SALTA";
                        Console.WriteLine("---- " + kv.Key + ": " + s.Message);
                    }
                    catch (Exception e)
                    {
                        fallos++;
                        r = "FALLO";
                        Console.WriteLine("---- " + kv.Key + ": " + e.GetType().Name + ": " + e.Message);
                        Console.WriteLine(e.StackTrace);
                    }
                    Console.WriteLine(string.Format("{0} {1,-78} {2,6} ms", r, kv.Key, sw.ElapsedMilliseconds));
                }
            }
            finally
            {
                Mundo.Limpiar();
            }
            Console.WriteLine();
            Console.WriteLine(string.Format("Pruebas: {0}, fallos: {1}, saltadas: {2}, tiempo total: {3:0.0} s", hechas, fallos, saltadas, total.Elapsed.TotalSeconds));
            return hechas == 0 ? 99 : fallos;
        }
    }

    internal sealed class FalloPrueba : Exception
    {
        public FalloPrueba(string m) : base(m) { }
    }

    /// <summary>La prueba no puede correr aquí (falta el laboratorio o el exe): se dice y no cuenta como fallo.</summary>
    internal sealed class SaltarPrueba : Exception
    {
        public SaltarPrueba(string m) : base(m) { }
    }

    internal static class Afirmar
    {
        public static void Cierto(bool c, string mensaje)
        {
            if (!c) throw new FalloPrueba(mensaje);
        }

        public static void Igual<T>(T esperado, T real, string que)
        {
            if (!object.Equals(esperado, real))
                throw new FalloPrueba(que + ": se esperaba «" + (esperado == null ? "null" : esperado.ToString()) + "» y llegó «" + (real == null ? "null" : real.ToString()) + "»");
        }

        public static void Contiene(string trozo, string texto, string que)
        {
            if (texto == null || texto.IndexOf(trozo, StringComparison.Ordinal) < 0)
                throw new FalloPrueba(que + ": «" + (texto ?? "null") + "» no contiene «" + trozo + "»");
        }

        public static void NoContiene(string trozo, string texto, string que)
        {
            if (texto != null && texto.IndexOf(trozo, StringComparison.Ordinal) >= 0)
                throw new FalloPrueba(que + ": «" + texto + "» no debía contener «" + trozo + "»");
        }

        public static void Existe(string ruta, string que)
        {
            if (!File.Exists(ruta)) throw new FalloPrueba(que + ": no existe el archivo " + ruta);
        }

        public static void NoExiste(string ruta, string que)
        {
            if (File.Exists(ruta) || Directory.Exists(ruta)) throw new FalloPrueba(que + ": no debía existir " + ruta);
        }

        public static void MismosBytes(byte[] esperado, string ruta, string que)
        {
            Existe(ruta, que);
            byte[] real = File.ReadAllBytes(ruta);
            if (esperado.Length != real.Length) throw new FalloPrueba(que + ": " + ruta + " tiene otro tamaño");
            for (int i = 0; i < real.Length; i++)
                if (esperado[i] != real[i]) throw new FalloPrueba(que + ": " + ruta + " difiere en el byte " + i);
        }

        /// <summary>Dos fotos de una carpeta (Mundo.Foto) deben ser idénticas; si no, enseña qué líneas sobran y cuáles faltan.</summary>
        public static void MismaFoto(List<string> esperada, List<string> real, string que)
        {
            List<string> sobran = new List<string>(), faltan = new List<string>();
            foreach (string l in real) if (!esperada.Contains(l)) sobran.Add(l);
            foreach (string l in esperada) if (!real.Contains(l)) faltan.Add(l);
            if (sobran.Count == 0 && faltan.Count == 0) return;
            throw new FalloPrueba(que + ": la carpeta no quedó como estaba.\r\n  SOBRAN: " + string.Join(" | ", sobran.ToArray())
                + "\r\n  FALTAN: " + string.Join(" | ", faltan.ToArray()));
        }
    }
}
