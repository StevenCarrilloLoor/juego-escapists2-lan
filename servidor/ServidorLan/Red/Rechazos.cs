// F1/F2 (verificación de los arreglos, 28-nov): el filtro de direcciones contesta su marca antes de cerrar, sin bloquear
// el bucle de aceptar y sin que un RST se la coma al invitado.
using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;

namespace ServidorLan.Red
{
    /// <summary>
    /// Manda ParConsulta.MarcaRechazo a una conexión que el filtro no admite, cierra su envío (el FIN va detrás de la marca) y
    /// la cierra del todo más tarde, en un hilo propio, cuando el otro cierra o pasan PlazoMs; lo que llegue mientras se lee y
    /// se tira. Por qué no se cierra en el acto, MEDIDO el 28-nov en Windows por el bucle local (20 intentos de cada): si el
    /// inicio del cliente ya llegó y nadie lo leyó, cerrar manda un RST y el cliente pierde la marca (20 de 20); con
    /// Shutdown antes de cerrar la ve (20 de 20); pero si el inicio llega DESPUÉS del cierre, el socket ya no existe, contesta
    /// RST y la marca se pierde igual (20 de 20, con y sin Shutdown).
    /// </summary>
    internal sealed class Rechazos
    {
        /// <summary>Conexiones rechazadas esperando su cierre a la vez; con más (un escáner, una avalancha) se cierran ya, sin garantía de marca.</summary>
        public const int MaximoPendientes = 16;

        /// <summary>Lo que se espera a que el otro cierre. La consulta lee la marca en milisegundos y tiene un plazo total de 3 s.</summary>
        public const int PlazoMs = 2000;

        /// <summary>Bytes que se leen y se tiran por conexión en cada vuelta (el inicio de un cliente son 48).</summary>
        private const int MaximoPorVuelta = 64 * 1024;

        private const int VueltaMs = 20;

        private sealed class Pendiente
        {
            public Socket S;
            public int Hasta;
        }

        private readonly object cerrojo = new object();
        private readonly List<Pendiente> pendientes = new List<Pendiente>();
        private readonly byte[] tirar = new byte[4096]; // solo lo usa el hilo de los rechazos
        private Thread hilo;
        private bool parado;

        /// <summary>
        /// Manda la marca y deja el cierre a cargo de este objeto. Nunca bloquea al que acepta: el socket pasa a no bloqueante y,
        /// si la marca no cabe entera en el búfer de envío (en uno recién aceptado siempre cabe), se cierra sin ella. Nunca lanza.
        /// </summary>
        public void Rechazar(Socket s)
        {
            bool aplazado = false;
            try
            {
                s.Blocking = false;
                byte[] marca = ParConsulta.MarcaRechazo;
                SocketError e;
                int n = s.Send(marca, 0, marca.Length, SocketFlags.None, out e);
                if (n == marca.Length && e == SocketError.Success)
                {
                    s.Shutdown(SocketShutdown.Send);
                    aplazado = Aplazar(s);
                }
            }
            catch (Exception)
            {
            }
            if (!aplazado) Cerrar(s);
        }

        private bool Aplazar(Socket s)
        {
            lock (cerrojo)
            {
                if (parado || pendientes.Count >= MaximoPendientes) return false;
                Pendiente p = new Pendiente();
                p.S = s;
                p.Hasta = Environment.TickCount + PlazoMs;
                pendientes.Add(p);
                if (hilo != null) return true;
                try
                {
                    Thread h = new Thread(Bucle);
                    h.Name = "ServidorLan rechazos";
                    h.IsBackground = true;
                    h.Start();
                    hilo = h;
                    return true;
                }
                catch (Exception)
                {
                    pendientes.Remove(p);
                    return false;
                }
            }
        }

        /// <summary>Al detener el servidor: cierra lo que queda; lo que se rechace después se cierra en el acto.</summary>
        public void CerrarTodo()
        {
            Pendiente[] copia;
            lock (cerrojo)
            {
                parado = true;
                copia = pendientes.ToArray();
                pendientes.Clear();
            }
            for (int i = 0; i < copia.Length; i++) Cerrar(copia[i].S);
        }

        /// <summary>El hilo vive mientras haya pendientes: con la lista vacía se va (y Aplazar lo vuelve a crear).</summary>
        private void Bucle()
        {
            while (true)
            {
                Thread.Sleep(VueltaMs);
                Pendiente[] copia;
                lock (cerrojo)
                {
                    if (pendientes.Count == 0)
                    {
                        hilo = null;
                        return;
                    }
                    copia = pendientes.ToArray();
                }
                for (int i = 0; i < copia.Length; i++)
                {
                    if (!Terminada(copia[i])) continue;
                    lock (cerrojo) pendientes.Remove(copia[i]);
                    Cerrar(copia[i].S);
                }
            }
        }

        /// <summary>true si ya se puede cerrar sin RST: el otro cerró o cortó, o pasó el plazo. Lee y tira lo que haya llegado.</summary>
        private bool Terminada(Pendiente p)
        {
            try
            {
                int leidos = 0;
                while (leidos < MaximoPorVuelta && p.S.Poll(0, SelectMode.SelectRead))
                {
                    int hay = p.S.Available;
                    if (hay <= 0) return true; // legible sin datos: cerró o cortó
                    int n = p.S.Receive(tirar, 0, Math.Min(hay, tirar.Length), SocketFlags.None);
                    if (n <= 0) return true;
                    leidos += n;
                }
            }
            catch (Exception)
            {
                return true; // cortó (RST) o ya se cerró al detener
            }
            return Environment.TickCount - p.Hasta >= 0;
        }

        private static void Cerrar(Socket s)
        {
            try { s.Close(); }
            catch (Exception) { }
        }
    }
}
