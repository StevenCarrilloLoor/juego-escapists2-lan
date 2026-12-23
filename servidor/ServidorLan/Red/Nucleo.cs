// Núcleo compartido por las dos escuchas: opciones, registro, contadores, cerrojo del estado y conexiones.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using ServidorLan.Lb;

namespace ServidorLan.Red
{
    /// <summary>Un solo reloj de milisegundos para todas las conexiones, maestro y juego (PROTOCOLO-PHOTON.md §1.4, §8.7).</summary>
    internal static class Reloj
    {
        public static int Ahora { get { return Environment.TickCount; } }
    }

    internal sealed class Nucleo
    {
        public readonly OpcionesServidor Op;
        public readonly object Cerrojo = new object();
        public readonly LogicaLb Logica;
        private readonly List<Conexion> conexiones = new List<Conexion>();
        private readonly Action<string> destino;
        private volatile bool protocolo;
        public volatile bool Deteniendo;
        private int siguienteId;

        // Contadores (Interlocked).
        private long aceptadas, rechazadas, tramasIn, tramasOut, bytesIn, bytesOut, operaciones, eventos, errores, fueraDeRed, consultas;

        /// <summary>Nombre del anfitrión que devuelve la consulta LAN; se cambia en marcha desde el hilo de Unity.</summary>
        public volatile string NombreAnfitrion;

        /// <summary>Red simulada para medir (Servidor.SimularRed): retardo por trama y probabilidad de parón, en milésimas.</summary>
        public volatile int SimRetardoMs;
        public volatile int SimPerdidaPorMil;
        public const int ParonSimuladoMs = 300;
        private long parones;

        public double SimPerdida { get { return SimPerdidaPorMil / 1000.0; } }

        public void ContarParonSimulado() { Interlocked.Increment(ref parones); }

        public Nucleo(OpcionesServidor op)
        {
            Op = op;
            destino = op.Registro;
            protocolo = op.RegistroProtocolo;
            NombreAnfitrion = op.NombreAnfitrion;
            SimRetardoMs = Math.Max(0, op.SimularRetardoMs);
            SimPerdidaPorMil = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, op.SimularPerdida)) * 1000);
            FijarLocalesDeConfianza(op.DireccionesLocalesDeConfianza);
            FijarPermitidas(op.DireccionesPermitidas);
            RechazarPor = op.RechazarLlegadasPor;
            Logica = new LogicaLb(this);
        }

        // ------------------------------------------------------------------ registro

        public bool ProtocoloActivo
        {
            get { return protocolo; }
            set { protocolo = value; }
        }

        public void Info(string mensaje)
        {
            Action<string> d = destino;
            if (d == null) return;
            try
            {
                d("[ServidorLan] " + mensaje);
            }
            catch (Exception)
            {
                // El registro de quien embebe nunca tumba el servidor.
            }
        }

        public void Protocolo(string mensaje)
        {
            if (protocolo) Info("[protocolo] " + mensaje);
        }

        // ------------------------------------------------------------------ contadores

        public void ContarEntrada(int bytes)
        {
            Interlocked.Increment(ref tramasIn);
            Interlocked.Add(ref bytesIn, bytes);
        }

        public void ContarSalida(int bytes)
        {
            Interlocked.Increment(ref tramasOut);
            Interlocked.Add(ref bytesOut, bytes);
        }

        public void ContarOperacion() { Interlocked.Increment(ref operaciones); }

        public void ContarEventos(int n) { Interlocked.Add(ref eventos, n); }

        public void ContarError() { Interlocked.Increment(ref errores); }

        public void ContarConsulta() { Interlocked.Increment(ref consultas); }

        // ------------------------------------------------------------------ R7: listas del filtro

        // Se reemplazan enteras (nunca se modifican): el hilo de Unity las cambia y el de cada escucha las lee sin cerrojo.
        private volatile IPAddress[] localesDeConfianza = new IPAddress[0];
        private volatile IPAddress[] permitidas = new IPAddress[0];

        /// <summary>R7: últimas direcciones rechazadas por el filtro y últimas consultas LAN de otros equipos (≤ 8 cada una).</summary>
        public readonly Vistos RechazadasPorFiltro = new Vistos();
        public readonly Vistos ConsultasDeOtros = new Vistos();

        /// <summary>F1/F2: las conexiones que el filtro rechaza reciben su marca y se cierran sin RST (Rechazos).</summary>
        public readonly Rechazos Rechazos = new Rechazos();

        /// <summary>Solo laboratorio: lo que llega por esta dirección local se rechaza salvo lo permitido (Servidor.RechazarLlegadasPor).</summary>
        public volatile IPAddress RechazarPor;

        public void FijarLocalesDeConfianza(IPAddress[] l)
        {
            localesDeConfianza = l == null ? new IPAddress[0] : (IPAddress[])l.Clone();
        }

        public void FijarPermitidas(IPAddress[] l)
        {
            permitidas = l == null ? new IPAddress[0] : (IPAddress[])l.Clone();
        }

        // ------------------------------------------------------------------ conexiones

        /// <summary>
        /// El propio anfitrión: el plugin conecta siempre con 127.0.0.1 (SERVIDOR.md, «API para el plugin»). Solo esa
        /// dirección exacta: otra de 127.0.0.0/8 se trata como un equipo más (así las pruebas simulan a otros equipos).
        /// </summary>
        public static bool EsAnfitrion(IPAddress ip)
        {
            return ip != null && ip.Equals(IPAddress.Loopback);
        }

        /// <summary>
        /// R5: cupo de una conexión que no viene de 127.0.0.1. El tope global no miraba el origen: un solo equipo lo llenaba
        /// con conexiones ociosas y ya no entraba nadie, ni el propio anfitrión. Ahora los demás equipos juntos tienen
        /// MaximoConexiones - ConexionesReservadasAnfitrion, y cada dirección MaximoConexionesPorDireccion. null si cabe.
        /// </summary>
        private string CupoDeOtros(IPAddress ip)
        {
            int deOtros = 0;
            int deEsta = 0;
            for (int i = 0; i < conexiones.Count; i++)
            {
                Conexion x = conexiones[i];
                if (x.EsAnfitrion) continue;
                deOtros++;
                if (object.Equals(ip, x.DireccionRemota)) deEsta++;
            }
            int reserva = Math.Max(0, Op.ConexionesReservadasAnfitrion);
            int cupo = Math.Max(0, Op.MaximoConexiones - reserva);
            if (deOtros >= cupo) return " (tope de " + cupo + " conexiones de otros equipos; las " + reserva + " restantes son para este PC: ConexionesReservadasAnfitrion)";
            if (deEsta >= Op.MaximoConexionesPorDireccion) return " (tope de " + Op.MaximoConexionesPorDireccion + " conexiones desde esa dirección: MaximoConexionesPorDireccion)";
            return null;
        }

        private static bool Esta(IPAddress[] lista, IPAddress ip)
        {
            if (ip == null) return false;
            for (int i = 0; i < lista.Length; i++)
            {
                if (ip.Equals(lista[i])) return true;
            }
            return false;
        }

        /// <summary>
        /// ¿Se admite? Con SoloRedesPrivadas, si se cumple cualquiera: (a) la dirección REMOTA es de este PC, de una red
        /// privada, de enlace local o de una VPN conocida (RedesLan.EsPermitida); (b) R7: llegó por una dirección LOCAL de
        /// confianza (la de un adaptador de VPN: lo que entra por ahí viene de esa VPN, tenga el rango que tenga); (c) R7: la
        /// remota está permitida a mano. Lo reenviado desde internet llega por la dirección de casa con remota pública: fuera.
        /// </summary>
        private bool DireccionAdmitida(Socket s, out string remoto, out IPAddress ip, out IPAddress local)
        {
            remoto = "?";
            ip = null;
            local = null;
            try
            {
                IPEndPoint ep = (IPEndPoint)s.RemoteEndPoint;
                ip = ep.Address;
                remoto = ep.ToString();
                local = ((IPEndPoint)s.LocalEndPoint).Address;
            }
            catch (Exception)
            {
            }
            // Solo laboratorio (Servidor.RechazarLlegadasPor): lo que llega por esa dirección local se rechaza salvo lo
            // permitido a mano. Solo resta: si no, se sigue con el filtro de siempre (apagado = null = nada cambia).
            IPAddress soloLab = RechazarPor;
            if (soloLab != null && soloLab.Equals(local) && !Esta(permitidas, ip)) return false;
            if (!Op.SoloRedesPrivadas) return true;
            if (ip == null) return false;
            Predicate<IPAddress> filtro = Op.FiltroParaPruebas ?? RedesLan.EsPermitida;
            return filtro(ip) || Esta(localesDeConfianza, local) || Esta(permitidas, ip);
        }

        public void Aceptar(Socket s, bool esMaestro)
        {
            string desde;
            IPAddress ip;
            IPAddress local;
            if (!DireccionAdmitida(s, out desde, out ip, out local))
            {
                Interlocked.Increment(ref rechazadas);
                Interlocked.Increment(ref fueraDeRed);
                RechazadasPorFiltro.Anotar(ip, local, null);
                // F1/F2: solo el filtro dice «no te dejo entrar» (su marca, ParConsulta.MarcaRechazo): el anfitrión puede
                // dejarle entrar desde su pantalla. Sin esperar a nadie: el envío no bloquea y el cierre va en otro hilo.
                Rechazos.Rechazar(s);
                Info("conexión rechazada desde " + desde + ": no es de este PC, de una red privada ni de una VPN conocida, no llegó por una dirección local de confianza ni está permitida a mano (SoloRedesPrivadas; llegó por " + (local != null ? local.ToString() : "?") + ")");
                return;
            }
            Conexion c;
            lock (Cerrojo)
            {
                // El tope (y el cierre al detener) siguen mudos: para el invitado es «otro programa» (caso conocido, F1 en
                // SERVIDOR.md, «Si algo falla»); «dejarle entrar» no lo arreglaría.
                string porQue = null;
                if (Deteniendo) porQue = " (deteniendo)";
                else if (conexiones.Count >= Op.MaximoConexiones) porQue = " (tope de " + Op.MaximoConexiones + " conexiones)";
                else if (!EsAnfitrion(ip)) porQue = CupoDeOtros(ip);
                if (porQue != null)
                {
                    Interlocked.Increment(ref rechazadas);
                    string remoto = "?";
                    try { remoto = s.RemoteEndPoint.ToString(); }
                    catch (Exception) { }
                    try { s.Close(); }
                    catch (Exception) { }
                    Info("conexión rechazada desde " + remoto + porQue);
                    return;
                }
                c = new Conexion(this, s, ++siguienteId, esMaestro);
                conexiones.Add(c);
                Interlocked.Increment(ref aceptadas);
            }
            Info(c.Etiqueta + ": conexión aceptada");
            try
            {
                c.Arrancar();
            }
            catch (Exception e)
            {
                c.Cerrar("no se pudieron arrancar sus hilos: " + e.Message);
            }
        }

        public void AlCerrarConexion(Conexion c, string motivo)
        {
            lock (Cerrojo)
            {
                if (!Deteniendo) Logica.AlDesconectar(c);
                else c.Retirada = true;
                conexiones.Remove(c);
            }
            if (c.EsConsulta && !c.Autenticada && !protocolo) return;
            Info(c.Etiqueta + ": cerrada (" + motivo + ")");
        }

        public Conexion[] Conexiones()
        {
            lock (Cerrojo)
            {
                return conexiones.ToArray();
            }
        }

        public EstadoServidor Estado(bool enMarcha, int puertoMaestro, int puertoJuego)
        {
            EstadoServidor e = new EstadoServidor();
            e.EnMarcha = enMarcha;
            e.PuertoMaestro = puertoMaestro;
            e.PuertoJuego = puertoJuego;
            lock (Cerrojo)
            {
                for (int i = 0; i < conexiones.Count; i++)
                {
                    if (conexiones[i].EsMaestro) e.ConexionesMaestro++;
                    else e.ConexionesJuego++;
                }
                Logica.LlenarEstado(e);
            }
            e.ConexionesAceptadas = Interlocked.Read(ref aceptadas);
            e.ConexionesRechazadas = Interlocked.Read(ref rechazadas);
            e.TramasRecibidas = Interlocked.Read(ref tramasIn);
            e.TramasEnviadas = Interlocked.Read(ref tramasOut);
            e.BytesRecibidos = Interlocked.Read(ref bytesIn);
            e.BytesEnviados = Interlocked.Read(ref bytesOut);
            e.OperacionesAtendidas = Interlocked.Read(ref operaciones);
            e.EventosReenviados = Interlocked.Read(ref eventos);
            e.ErroresProtocolo = Interlocked.Read(ref errores);
            e.ConexionesFueraDeRed = Interlocked.Read(ref fueraDeRed);
            e.ConsultasAtendidas = Interlocked.Read(ref consultas);
            e.ParonesSimulados = Interlocked.Read(ref parones);
            e.SimulacionRetardoMs = SimRetardoMs;
            e.SimulacionPerdida = SimPerdida;
            e.RechazadasPorFiltro = RechazadasPorFiltro.Foto();
            e.ConsultasDeOtros = ConsultasDeOtros.Foto();
            return e;
        }
    }

    /// <summary>Socket que escucha en un puerto y acepta en su propio hilo.</summary>
    internal sealed class Escucha
    {
        private readonly Nucleo n;
        private readonly bool esMaestro;
        private Socket sock;
        private Thread hilo;
        public int Puerto;

        public Escucha(Nucleo nucleo, bool maestro)
        {
            n = nucleo;
            esMaestro = maestro;
        }

        /// <summary>Lanza SocketException (AddressAlreadyInUse) si el puerto está ocupado.</summary>
        public void Abrir(IPAddress direccion, int puerto)
        {
            Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                s.Bind(new IPEndPoint(direccion, puerto));
                s.Listen(32);
            }
            catch (Exception)
            {
                try { s.Close(); }
                catch (Exception) { }
                throw;
            }
            sock = s;
            Puerto = ((IPEndPoint)s.LocalEndPoint).Port;
            hilo = new Thread(Bucle);
            hilo.Name = "ServidorLan escucha " + (esMaestro ? "maestro" : "juego") + " " + Puerto;
            hilo.IsBackground = true;
            hilo.Start();
        }

        private void Bucle()
        {
            int fallosSeguidos = 0;
            while (!n.Deteniendo)
            {
                Socket c;
                try
                {
                    c = sock.Accept();
                    fallosSeguidos = 0;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException e)
                {
                    if (n.Deteniendo) break;
                    // p. ej. un cliente que se cuelga antes de aceptarlo: se sigue escuchando.
                    fallosSeguidos++;
                    n.Info("fallo al aceptar en " + Puerto + ": " + e.SocketErrorCode);
                    if (fallosSeguidos > 20) Thread.Sleep(100);
                    continue;
                }
                n.Aceptar(c, esMaestro);
            }
        }

        public void Cerrar()
        {
            Socket s = sock;
            if (s != null)
            {
                try { s.Close(); }
                catch (Exception) { }
            }
            if (hilo != null && Thread.CurrentThread != hilo) hilo.Join(3000);
        }
    }
}
