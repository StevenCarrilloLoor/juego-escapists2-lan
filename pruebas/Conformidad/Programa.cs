// Arnés de conformidad de ServidorLan contra la librería cliente REAL de Photon (Photon3Unity3D.dll del juego).
// Uso: Conformidad.exe [filtro]   (el filtro es un trozo del nombre de la prueba; sin filtro, todas)
// Sale con 0 si todo pasa; si no, con el número de fallos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace Conformidad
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
            TiposPropios.Registrar();
            PruebasUnitarias.Registrar();
            PruebasConformidad.Registrar();
            PruebasMaltrato.Registrar();
            PruebasLan.Registrar();
            PruebasEndurecer.Registrar();

            int fallos = 0;
            int hechas = 0;
            Stopwatch total = Stopwatch.StartNew();
            List<string> resumen = new List<string>();
            foreach (KeyValuePair<string, Prueba> kv in Pruebas)
            {
                if (filtro != null && kv.Key.IndexOf(filtro, StringComparison.OrdinalIgnoreCase) < 0) continue;
                hechas++;
                Stopwatch sw = Stopwatch.StartNew();
                string resultado;
                try
                {
                    Entorno.Registro.Clear();
                    kv.Value();
                    resultado = "OK   ";
                }
                catch (Exception e)
                {
                    fallos++;
                    resultado = "FALLO";
                    Console.WriteLine("---- " + kv.Key + ": " + e.GetType().Name + ": " + e.Message);
                    Console.WriteLine(e.StackTrace);
                    Console.WriteLine("---- registro del servidor (últimas líneas):");
                    foreach (string l in Entorno.Registro.Ultimas(40)) Console.WriteLine("     " + l);
                }
                finally
                {
                    Entorno.CerrarTodo();
                }
                sw.Stop();
                string linea = string.Format("{0} {1,-58} {2,7} ms", resultado, kv.Key, sw.ElapsedMilliseconds);
                Console.WriteLine(linea);
                resumen.Add(linea);
            }
            total.Stop();
            Console.WriteLine();
            Console.WriteLine(string.Format("Pruebas: {0}, fallos: {1}, tiempo total: {2:0.0} s", hechas, fallos, total.Elapsed.TotalSeconds));
            return fallos;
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
            if (!object.Equals(esperado, real)) throw new FalloPrueba(que + ": se esperaba " + Texto(esperado) + " y llegó " + Texto(real));
        }

        public static void BytesIguales(byte[] esperado, byte[] real, string que)
        {
            if (esperado == null || real == null) throw new FalloPrueba(que + ": uno de los dos es null");
            if (esperado.Length != real.Length) throw new FalloPrueba(que + ": longitud " + esperado.Length + " frente a " + real.Length);
            for (int i = 0; i < esperado.Length; i++)
            {
                if (esperado[i] != real[i]) throw new FalloPrueba(que + ": difieren en el byte " + i + " (0x" + esperado[i].ToString("X2") + " frente a 0x" + real[i].ToString("X2") + ")");
            }
        }

        public static void IntsIguales(int[] esperado, int[] real, string que)
        {
            if (esperado == null || real == null) throw new FalloPrueba(que + ": null");
            if (string.Join(",", Array.ConvertAll(esperado, x => x.ToString())) != string.Join(",", Array.ConvertAll(real, x => x.ToString())))
            {
                throw new FalloPrueba(que + ": se esperaba [" + string.Join(",", Array.ConvertAll(esperado, x => x.ToString())) + "] y llegó [" + string.Join(",", Array.ConvertAll(real, x => x.ToString())) + "]");
            }
        }

        public static T Lanza<T>(Action a, string que) where T : Exception
        {
            try
            {
                a();
            }
            catch (T e)
            {
                return e;
            }
            catch (Exception e)
            {
                throw new FalloPrueba(que + ": se esperaba " + typeof(T).Name + " y saltó " + e.GetType().Name + ": " + e.Message);
            }
            throw new FalloPrueba(que + ": se esperaba " + typeof(T).Name + " y no saltó nada");
        }

        private static string Texto(object o)
        {
            if (o == null) return "null";
            return o.ToString();
        }
    }
}
