// Pruebas sin juego de la lógica del plugin EscapistsLAN (plugin\EscapistsLAN\Logica\): direcciones, nombres,
// configuración y la máquina de estados ModeloLan con dobles. Deterministas: sin red, sin reloj real, sin Unity.
// Uso: PruebasPlugin.exe [filtro]   → sale con 0 si todo pasa; si no, con el número de fallos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace PruebasPlugin
{
    internal delegate void Prueba();

    internal static class Programa
    {
        private static readonly List<KeyValuePair<string, Prueba>> Pruebas = new List<KeyValuePair<string, Prueba>>();

        public static void Registrar(string nombre, Prueba p)
        {
            Pruebas.Add(new KeyValuePair<string, Prueba>(nombre, p));
        }

        private static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            string filtro = args.Length > 0 ? args[0] : null;
            PruebasDirecciones.Registrar();
            PruebasModelo.Registrar();
            PruebasInterfaz.Registrar();
            PruebasParches.Registrar();
            PruebasCualquierVpn.Registrar();
            PruebasRevisionF23.Registrar();
            PruebasBotones.Registrar();
            PruebasCableado.Registrar();
            int fallos = 0, hechas = 0;
            Stopwatch total = Stopwatch.StartNew();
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
                catch (Exception e)
                {
                    fallos++;
                    r = "FALLO";
                    Console.WriteLine("---- " + kv.Key + ": " + e.GetType().Name + ": " + e.Message);
                    Console.WriteLine(e.StackTrace);
                }
                Console.WriteLine(string.Format("{0} {1,-66} {2,6} ms", r, kv.Key, sw.ElapsedMilliseconds));
            }
            Console.WriteLine();
            Console.WriteLine(string.Format("Pruebas: {0}, fallos: {1}, tiempo total: {2:0.0} s", hechas, fallos, total.Elapsed.TotalSeconds));
            return hechas == 0 ? 99 : fallos;
        }
    }

    internal sealed class FalloPrueba : Exception
    {
        public FalloPrueba(string m) : base(m) { }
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
    }
}
