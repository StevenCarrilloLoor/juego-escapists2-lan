// Servidor de pruebas en puertos altos (15055/15056) y registro de todo lo abierto para cerrarlo al final de cada prueba.
using System;
using System.Collections.Generic;
using ServidorLan;

namespace Conformidad
{
    internal sealed class RegistroCapturado
    {
        private readonly List<string> lineas = new List<string>();
        private const int Maximo = 20000;

        public void Anotar(string l)
        {
            lock (lineas)
            {
                if (lineas.Count >= Maximo) lineas.RemoveRange(0, Maximo / 2);
                lineas.Add(DateTime.Now.ToString("HH:mm:ss.fff") + " " + l);
            }
        }

        public void Clear()
        {
            lock (lineas) lineas.Clear();
        }

        public List<string> Ultimas(int n)
        {
            lock (lineas)
            {
                int ini = Math.Max(0, lineas.Count - n);
                return lineas.GetRange(ini, lineas.Count - ini);
            }
        }

        public bool Contiene(string trozo)
        {
            lock (lineas)
            {
                foreach (string l in lineas)
                {
                    if (l.IndexOf(trozo, StringComparison.Ordinal) >= 0) return true;
                }
                return false;
            }
        }

        /// <summary>El servidor escribe «cerrada (motivo)» justo después de cortar el socket: el cliente puede enterarse antes.</summary>
        public bool Esperar(string trozo, int ms)
        {
            int fin = Environment.TickCount + ms;
            while (true)
            {
                if (Contiene(trozo)) return true;
                if (Environment.TickCount > fin) return false;
                System.Threading.Thread.Sleep(10);
            }
        }

        public int Cuenta(string trozo)
        {
            int c = 0;
            lock (lineas)
            {
                foreach (string l in lineas)
                {
                    if (l.IndexOf(trozo, StringComparison.Ordinal) >= 0) c++;
                }
            }
            return c;
        }
    }

    internal static class Entorno
    {
        public const int PuertoMaestro = 15055;
        public const int PuertoJuego = 15056;
        /// <summary>Valor falso de AppId: sirve para comprobar que nunca aparece en el registro.</summary>
        public const string AppIdDePrueba = "AppIdQueNuncaDebeVerseEnElRegistro";

        public static readonly RegistroCapturado Registro = new RegistroCapturado();
        private static Servidor actual;
        private static readonly List<IDisposable> abiertos = new List<IDisposable>();

        public static Servidor Servidor()
        {
            return Servidor(null);
        }

        public static Servidor Servidor(Action<OpcionesServidor> ajustar)
        {
            if (actual != null)
            {
                actual.Detener();
                actual = null;
            }
            OpcionesServidor o = new OpcionesServidor();
            o.PuertoMaestro = PuertoMaestro;
            o.PuertoJuego = PuertoJuego;
            o.Registro = Registro.Anotar;
            o.RegistroProtocolo = true;
            if (ajustar != null) ajustar(o);
            actual = new Servidor(o);
            actual.Iniciar();
            return actual;
        }

        public static EstadoServidor Estado()
        {
            return actual.ObtenerEstado();
        }

        public static ClientePun Cliente(string nombre)
        {
            ClientePun c = new ClientePun(nombre);
            lock (abiertos) abiertos.Add(c);
            return c;
        }

        public static ClienteCrudo Crudo(int puerto)
        {
            ClienteCrudo c = new ClienteCrudo(puerto);
            lock (abiertos) abiertos.Add(c);
            return c;
        }

        /// <summary>Cliente crudo que sale de otra dirección local (127.0.0.2…): para el servidor es otro equipo.</summary>
        public static ClienteCrudo Crudo(int puerto, System.Net.IPAddress origen)
        {
            return Crudo(puerto, origen, null);
        }

        /// <summary>Y que llega por la dirección local 'destino' (127.0.0.3…): para el servidor, por otro adaptador.</summary>
        public static ClienteCrudo Crudo(int puerto, System.Net.IPAddress origen, System.Net.IPAddress destino)
        {
            ClienteCrudo c = new ClienteCrudo(puerto, origen, destino);
            lock (abiertos) abiertos.Add(c);
            return c;
        }

        public static void CerrarTodo()
        {
            IDisposable[] todos;
            lock (abiertos)
            {
                todos = abiertos.ToArray();
                abiertos.Clear();
            }
            foreach (IDisposable d in todos)
            {
                try { d.Dispose(); }
                catch (Exception) { }
            }
            if (actual != null)
            {
                actual.Detener();
                actual = null;
            }
        }
    }
}
