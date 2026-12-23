// Implementaciones reales de los contratos del modelo que no son el juego: servidor, consultas, red, configuración y
// portapapeles. Lo que corre en otros hilos (registro del servidor, consultas) solo encola; Update lo saca en el hilo
// principal (AGENTS.md §4: Servidor.Registro llega desde hilos del servidor).
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using BepInEx.Configuration;
using EscapistsLAN.Logica;
using ServidorLan;
using UnityEngine;

namespace EscapistsLAN.Juego
{
    /// <summary>Cola con tope para pasar cosas de hilos del servidor al hilo de Unity sin crecer sin límite (32 bits).</summary>
    public sealed class ColaSegura<T>
    {
        private readonly Queue<T> cola = new Queue<T>();
        private readonly int tope;
        public long Descartados;

        public ColaSegura(int tope)
        {
            this.tope = tope;
        }

        public void Poner(T x)
        {
            lock (cola)
            {
                if (cola.Count >= tope)
                {
                    cola.Dequeue();
                    Descartados++;
                }
                cola.Enqueue(x);
            }
        }

        public T[] Copia()
        {
            lock (cola) return cola.ToArray();
        }

        public List<T> SacarTodo()
        {
            lock (cola)
            {
                List<T> l = new List<T>(cola);
                cola.Clear();
                return l;
            }
        }
    }

    public sealed class ServidorReal : IServidorEmbebido
    {
        public readonly ColaSegura<string> Registro = new ColaSegura<string>(5000);
        private readonly Func<bool> detallado;
        private ServidorLan.Servidor s;

        public ServidorReal(Func<bool> registroDetallado)
        {
            detallado = registroDetallado;
        }

        public void Arrancar(int puerto, string versionJuego, string versionMod, string nombreAnfitrion)
        {
            Detener();
            OpcionesServidor o = new OpcionesServidor();
            o.PuertoMaestro = puerto;
            o.Registro = Registro.Poner;
            o.RegistroProtocolo = detallado();
            o.VersionJuego = versionJuego;
            o.VersionMod = versionMod;
            o.NombreAnfitrion = nombreAnfitrion;
            ServidorLan.Servidor nuevo = new ServidorLan.Servidor(o);
            nuevo.Iniciar(); // SocketException si el puerto está ocupado: no deja nada abierto
            s = nuevo;
        }

        public void Detener()
        {
            ServidorLan.Servidor x = s;
            s = null;
            if (x != null) x.Detener();
        }

        public bool EnMarcha
        {
            get { ServidorLan.Servidor x = s; return x != null && x.EnMarcha; }
        }

        public void CambiarNombre(string nombreAnfitrion)
        {
            ServidorLan.Servidor x = s;
            if (x != null) x.NombreAnfitrion = nombreAnfitrion;
        }

        public EstadoServidor Estado()
        {
            ServidorLan.Servidor x = s;
            return x == null ? null : x.ObtenerEstado();
        }

        private static List<IPAddress> Direcciones(IList<string> ips)
        {
            List<IPAddress> l = new List<IPAddress>();
            if (ips == null) return l;
            foreach (string t in ips)
            {
                IPAddress ip;
                if (RedesLan.IntentarLeerIPv4(t, out ip)) l.Add(ip);
            }
            return l;
        }

        public void FijarLocalesDeConfianza(IList<string> ips)
        {
            ServidorLan.Servidor x = s;
            if (x != null) x.FijarDireccionesLocalesDeConfianza(Direcciones(ips));
        }

        public void FijarPermitidas(IList<string> ips)
        {
            ServidorLan.Servidor x = s;
            if (x != null) x.FijarDireccionesPermitidas(Direcciones(ips));
        }

        public bool RegistroProtocolo
        {
            set { ServidorLan.Servidor x = s; if (x != null) x.RegistroProtocolo = value; }
        }

        /// <summary>Solo para medir en el laboratorio (ApiLan.SimularRed): retardo y parones hacia los invitados.</summary>
        public bool SimularRed(int retardoMs, double perdida)
        {
            ServidorLan.Servidor x = s;
            if (x == null) return false;
            x.SimularRed(retardoMs, perdida);
            return true;
        }

        /// <summary>Solo laboratorio: rechazar lo que llega por esa dirección local (vacío = apagado). Hasta el siguiente Crear.</summary>
        public bool RechazarLlegadasPor(string local)
        {
            ServidorLan.Servidor x = s;
            if (x == null) return false;
            x.RechazarLlegadasPor(string.IsNullOrEmpty(local) ? null : System.Net.IPAddress.Parse(local));
            return true;
        }
    }

    /// <summary>Cada consulta en su hilo de fondo (bloquea hasta 3 s); el resultado se encola para el hilo de Unity.</summary>
    public sealed class ConsultorReal : IConsultor
    {
        public sealed class Resultado
        {
            public int Id;
            public RespuestaConsulta Respuesta;
        }

        public const int PlazoMs = 3000;
        public readonly ColaSegura<Resultado> Resultados = new ColaSegura<Resultado>(64);
        public long Pedidas;

        public void Pedir(int id, string ip, int puerto, string nombre)
        {
            Interlocked.Increment(ref Pedidas);
            Thread h = new Thread(delegate ()
            {
                Resultado r = new Resultado();
                r.Id = id;
                r.Respuesta = ConsultaLan.Consultar(ip, puerto, PlazoMs, nombre);
                Resultados.Poner(r);
            });
            h.IsBackground = true;
            h.Name = "EscapistsLAN consulta " + id;
            h.Start();
        }
    }

    public sealed class RedLocalReal : IRedLocal
    {
        public string UltimoFallo;
        public string Fuente;

        public List<InterfazLocal> Interfaces()
        {
            List<InterfazLocal> l = new List<InterfazLocal>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    bool activa = ni.OperationalStatus == OperationalStatus.Up || ni.OperationalStatus == OperationalStatus.Unknown;
                    IPInterfaceProperties props;
                    try { props = ni.GetIPProperties(); }
                    catch (Exception) { continue; }
                    foreach (UnicastIPAddressInformation u in props.UnicastAddresses)
                    {
                        if (u.Address == null || u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        InterfazLocal i = new InterfazLocal(ni.Name, ni.Description, ni.NetworkInterfaceType.ToString(), u.Address.ToString());
                        i.Activa = activa;
                        l.Add(i);
                    }
                }
                Fuente = "NetworkInterface";
                UltimoFallo = null;
                if (l.Count > 0) return l;
            }
            catch (Exception e)
            {
                UltimoFallo = "NetworkInterface: " + e.GetType().Name + ": " + e.Message;
            }
            // Respaldo: solo las IP, sin el nombre del adaptador (la VPN se reconoce entonces por su rango).
            try
            {
                foreach (IPAddress a in Dns.GetHostAddresses(Dns.GetHostName()))
                {
                    if (a.AddressFamily == AddressFamily.InterNetwork) l.Add(new InterfazLocal(null, null, "Unknown", a.ToString()));
                }
                Fuente = "Dns.GetHostAddresses";
            }
            catch (Exception e)
            {
                UltimoFallo = (UltimoFallo == null ? "" : UltimoFallo + " | ") + "Dns: " + e.GetType().Name + ": " + e.Message;
            }
            return l;
        }
    }

    /// <summary>La configuración del modo LAN en BepInEx\config\escapistslan.cfg, sección [LAN].</summary>
    public sealed class AlmacenBepInEx : IAlmacen
    {
        private readonly ConfigFile cfg;
        private readonly Dictionary<string, ConfigEntry<string>> entradas = new Dictionary<string, ConfigEntry<string>>();

        public AlmacenBepInEx(ConfigFile cfg)
        {
            this.cfg = cfg;
            Atar(ConfiguracionLan.ClaveNombre, "", "Nombre en la partida LAN (vacío = el de Steam). Sin comas; 16 caracteres como mucho.");
            Atar(ConfiguracionLan.ClaveId, "", "Identificador de red de este jugador (se crea solo). No es el SteamID ni toca los guardados.");
            Atar(ConfiguracionLan.ClavePuerto, "5055", "Puerto del anfitrión (usa este y el siguiente). Entre 1024 y 65534.");
            Atar(ConfiguracionLan.ClaveUltima, "", "Última dirección a la que te uniste (F8).");
            Atar(ConfiguracionLan.ClaveRecientes, "", "Partidas recientes (lo escribe el mod).");
            Atar(ConfiguracionLan.ClaveDetallado, "false", "true = el registro del servidor apunta cada mensaje (para depurar; pesa).");
            Atar(ConfiguracionLan.ClavePermitidas, "", "Direcciones que dejaste entrar a mano en tus partidas («Dejarle entrar»), separadas por comas; 8 como mucho. Bórralas para quitarles el permiso.");
        }

        private ConfigEntry<string> Atar(string clave, string porDefecto, string descripcion)
        {
            ConfigEntry<string> e = cfg.Bind("LAN", clave, porDefecto, descripcion);
            entradas[clave] = e;
            return e;
        }

        public string Leer(string clave, string porDefecto)
        {
            ConfigEntry<string> e;
            if (!entradas.TryGetValue(clave, out e)) e = Atar(clave, porDefecto, "");
            return e.Value ?? porDefecto;
        }

        public void Escribir(string clave, string valor)
        {
            ConfigEntry<string> e;
            if (!entradas.TryGetValue(clave, out e)) e = Atar(clave, "", "");
            e.Value = valor ?? "";
        }
    }

    public sealed class PortapapelesUnity : IPortapapeles
    {
        public bool Copiar(string texto)
        {
            GUIUtility.systemCopyBuffer = texto;
            return GUIUtility.systemCopyBuffer == texto;
        }
    }
}
