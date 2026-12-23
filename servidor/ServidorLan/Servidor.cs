// Punto de entrada para quien embebe el servidor: el plugin del anfitrión o ServidorLan.Consola.
//
//   var s = new ServidorLan.Servidor(new OpcionesServidor { PuertoMaestro = 5055, Registro = Log });
//   s.Iniciar();            // lanza SocketException si un puerto está ocupado; no deja nada abierto en ese caso
//   EstadoServidor e = s.ObtenerEstado();
//   s.RegistroProtocolo = true;
//   s.Detener();            // cierra escuchas y conexiones y espera a sus hilos; los puertos quedan libres
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using ServidorLan.Red;

namespace ServidorLan
{
    public sealed class Servidor : IDisposable
    {
        /// <summary>
        /// Versión de ServidorLan. 1.1: consulta LAN (op 120) y filtro de direcciones (SoloRedesPrivadas). 1.3: el filtro manda
        /// su marca de rechazo antes de cerrar (F1/F2) y la escucha de juego contesta a la op 120 que no es ahí (F7).
        /// </summary>
        public const string Version = "1.3.0";

        private readonly OpcionesServidor opciones;
        private readonly object cerrojoVida = new object();
        private readonly object cerrojoListas = new object(); // R7: listas del filtro, que el plugin cambia desde el hilo de Unity
        private Nucleo nucleo;
        private Escucha maestro;
        private Escucha juego;
        private bool enMarcha;

        public Servidor(OpcionesServidor opciones)
        {
            if (opciones == null) throw new ArgumentNullException("opciones");
            this.opciones = opciones.Copiar();
        }

        /// <summary>Atajo: servidor con los puertos dados y una función de registro.</summary>
        public static Servidor Arrancar(int puertoMaestro, int puertoJuego, Action<string> registro)
        {
            OpcionesServidor o = new OpcionesServidor();
            o.PuertoMaestro = puertoMaestro;
            o.PuertoJuego = puertoJuego;
            o.Registro = registro;
            Servidor s = new Servidor(o);
            s.Iniciar();
            return s;
        }

        public bool EnMarcha
        {
            get
            {
                lock (cerrojoVida) return enMarcha;
            }
        }

        public int PuertoMaestro { get { return opciones.PuertoMaestro; } }

        public int PuertoJuego { get { return opciones.PuertoJuegoEfectivo; } }

        /// <summary>
        /// SOLO PARA MEDIR: red simulada en marcha (retardo por trama hacia los clientes y probabilidad de un parón de 300 ms,
        /// como un reenvío de TCP). (0, 0) la apaga. Ver OpcionesServidor.SimularRetardoMs / SimularPerdida.
        /// </summary>
        public void SimularRed(int retardoMs, double perdida)
        {
            opciones.SimularRetardoMs = Math.Max(0, retardoMs);
            opciones.SimularPerdida = Math.Max(0.0, Math.Min(1.0, perdida));
            Nucleo nu = nucleo;
            if (nu != null)
            {
                nu.SimRetardoMs = opciones.SimularRetardoMs;
                nu.SimPerdidaPorMil = (int)Math.Round(opciones.SimularPerdida * 1000);
            }
        }

        /// <summary>
        /// SOLO PARA EL LABORATORIO: rechaza lo que llega por esa dirección local salvo lo permitido a mano (ver
        /// OpcionesServidor.RechazarLlegadasPor). null lo apaga. En marcha y desde cualquier hilo; no corta a nadie conectado.
        /// </summary>
        public void RechazarLlegadasPor(IPAddress local)
        {
            opciones.RechazarLlegadasPor = local;
            Nucleo nu = nucleo;
            if (nu != null) nu.RechazarPor = local;
        }

        /// <summary>Nombre del anfitrión que devuelve la consulta LAN. Se puede cambiar en marcha desde cualquier hilo.</summary>
        public string NombreAnfitrion
        {
            get { Nucleo nu = nucleo; return nu != null ? nu.NombreAnfitrion : opciones.NombreAnfitrion; }
            set
            {
                opciones.NombreAnfitrion = value;
                Nucleo nu = nucleo;
                if (nu != null) nu.NombreAnfitrion = value;
            }
        }

        /// <summary>
        /// R7: reemplaza la lista de direcciones LOCALES de confianza (las de los adaptadores de VPN de este PC; ver
        /// OpcionesServidor.DireccionesLocalesDeConfianza). En marcha y desde cualquier hilo; no corta a nadie: vale para las
        /// conexiones que lleguen después. null o vacía = ninguna.
        /// </summary>
        public void FijarDireccionesLocalesDeConfianza(IEnumerable<IPAddress> direcciones)
        {
            lock (cerrojoListas)
            {
                opciones.DireccionesLocalesDeConfianza = SinRepetir(direcciones);
                Nucleo nu = nucleo;
                if (nu != null) nu.FijarLocalesDeConfianza(opciones.DireccionesLocalesDeConfianza);
            }
        }

        /// <summary>R7: reemplaza la lista de direcciones REMOTAS permitidas a mano. En marcha y desde cualquier hilo; no corta a nadie.</summary>
        public void FijarDireccionesPermitidas(IEnumerable<IPAddress> direcciones)
        {
            lock (cerrojoListas)
            {
                opciones.DireccionesPermitidas = SinRepetir(direcciones);
                Nucleo nu = nucleo;
                if (nu != null) nu.FijarPermitidas(opciones.DireccionesPermitidas);
            }
        }

        /// <summary>R7: «dejarle entrar»: añade una dirección remota a las permitidas a mano. En marcha y desde cualquier hilo.</summary>
        public void PermitirDireccion(IPAddress direccion)
        {
            if (direccion == null) return;
            lock (cerrojoListas)
            {
                List<IPAddress> l = new List<IPAddress>(opciones.DireccionesPermitidas ?? new IPAddress[0]);
                l.Add(direccion);
                FijarDireccionesPermitidas(l);
            }
        }

        /// <summary>R7: copia de las direcciones locales de confianza vigentes.</summary>
        public IPAddress[] DireccionesLocalesDeConfianza
        {
            get { lock (cerrojoListas) return (IPAddress[])(opciones.DireccionesLocalesDeConfianza ?? new IPAddress[0]).Clone(); }
        }

        /// <summary>R7: copia de las direcciones remotas permitidas a mano vigentes.</summary>
        public IPAddress[] DireccionesPermitidas
        {
            get { lock (cerrojoListas) return (IPAddress[])(opciones.DireccionesPermitidas ?? new IPAddress[0]).Clone(); }
        }

        private static IPAddress[] SinRepetir(IEnumerable<IPAddress> direcciones)
        {
            List<IPAddress> l = new List<IPAddress>();
            if (direcciones != null)
            {
                foreach (IPAddress d in direcciones)
                {
                    if (d != null && !l.Contains(d)) l.Add(d);
                }
            }
            return l.ToArray();
        }

        /// <summary>Activa o apaga el registro de cada mensaje en caliente.</summary>
        public bool RegistroProtocolo
        {
            get { Nucleo nu = nucleo; return nu != null ? nu.ProtocoloActivo : opciones.RegistroProtocolo; }
            set
            {
                opciones.RegistroProtocolo = value;
                Nucleo nu = nucleo;
                if (nu != null) nu.ProtocoloActivo = value;
            }
        }

        /// <summary>
        /// Abre los dos puertos. Si uno falla, cierra el otro y relanza la excepción (SocketException si está ocupado,
        /// ArgumentOutOfRangeException si un puerto no está entre 1 y 65535).
        /// </summary>
        public void Iniciar()
        {
            lock (cerrojoVida)
            {
                if (enMarcha) return;
                if (opciones.PuertoMaestro < 1 || opciones.PuertoMaestro > 65535 || opciones.PuertoJuegoEfectivo < 1 || opciones.PuertoJuegoEfectivo > 65535 || opciones.PuertoMaestro == opciones.PuertoJuegoEfectivo)
                {
                    throw new ArgumentOutOfRangeException("opciones", "puertos no válidos: maestro " + opciones.PuertoMaestro + ", juego " + opciones.PuertoJuegoEfectivo);
                }
                Nucleo nu = new Nucleo(opciones);
                Escucha m = new Escucha(nu, true);
                Escucha j = new Escucha(nu, false);
                try
                {
                    m.Abrir(opciones.DireccionEscucha, opciones.PuertoMaestro);
                    j.Abrir(opciones.DireccionEscucha, opciones.PuertoJuegoEfectivo);
                }
                catch (Exception e)
                {
                    nu.Deteniendo = true;
                    m.Cerrar();
                    j.Cerrar();
                    SocketException se = e as SocketException;
                    nu.Info("no se pudo abrir el puerto: " + (se != null ? se.SocketErrorCode.ToString() : e.GetType().Name) + " (" + e.Message + ")");
                    throw;
                }
                nucleo = nu;
                maestro = m;
                juego = j;
                enMarcha = true;
                // R7: lo que se cambió mientras se arrancaba no se pierde.
                lock (cerrojoListas)
                {
                    nu.FijarLocalesDeConfianza(opciones.DireccionesLocalesDeConfianza);
                    nu.FijarPermitidas(opciones.DireccionesPermitidas);
                }
                nu.Info("en marcha: maestro " + opciones.DireccionEscucha + ":" + opciones.PuertoMaestro + ", juego " + opciones.PuertoJuegoEfectivo
                    + ", tope " + opciones.TopeJugadoresPorSala + " jugadores por sala");
            }
        }

        /// <summary>Cierra las escuchas y todas las conexiones, y espera a sus hilos (como mucho unos segundos).</summary>
        public void Detener()
        {
            Nucleo nu;
            Escucha m;
            Escucha j;
            lock (cerrojoVida)
            {
                if (!enMarcha) return;
                enMarcha = false;
                nu = nucleo;
                m = maestro;
                j = juego;
            }
            nu.Deteniendo = true;
            m.Cerrar();
            j.Cerrar();
            nu.Rechazos.CerrarTodo();
            Conexion[] todas = nu.Conexiones();
            for (int i = 0; i < todas.Length; i++) todas[i].Cerrar("servidor detenido");
            for (int i = 0; i < todas.Length; i++) todas[i].Esperar(2000);
            lock (nu.Cerrojo) nu.Logica.Vaciar();
            nu.Info("detenido (" + todas.Length + " conexiones cerradas)");
        }

        public EstadoServidor ObtenerEstado()
        {
            Nucleo nu;
            bool marcha;
            lock (cerrojoVida)
            {
                nu = nucleo;
                marcha = enMarcha;
            }
            if (nu == null)
            {
                EstadoServidor e = new EstadoServidor();
                e.PuertoMaestro = opciones.PuertoMaestro;
                e.PuertoJuego = opciones.PuertoJuegoEfectivo;
                return e;
            }
            return nu.Estado(marcha, opciones.PuertoMaestro, opciones.PuertoJuegoEfectivo);
        }

        public void Dispose()
        {
            Detener();
        }
    }
}
