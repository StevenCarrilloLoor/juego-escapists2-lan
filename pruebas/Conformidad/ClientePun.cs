// Cliente de pruebas hecho con el PhotonPeer REAL (Photon3Unity3D.dll del juego), por TCP, que envía las mismas
// operaciones y parámetros que PUN 1.81 (LoadBalancingPeer.cs / NetworkingPeer.cs) y sigue su misma ruta:
// maestro → cifrado → Authenticate → Create/Join → desconectar → servidor de juego → cifrado → Authenticate → Create/Join.
using System;
using System.Collections.Generic;
using System.Threading;
using ExitGames.Client.Photon;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Conformidad
{
    internal sealed class OpcionesEvento
    {
        public byte Cache;        // EventCaching
        public byte Receptores;   // 0 Others, 1 All, 2 MasterClient
        public byte Grupo;
        public int[] Destinos;
        public byte Canal;
        public bool Cifrar;
        public bool Fiable = true;
    }

    internal sealed class OpcionesSala
    {
        public Hashtable Propiedades = new Hashtable();
        public string[] ListadasEnLobby = new string[0];
        public byte MaxJugadores = 4;
        public bool Visible = true;
        public bool Abierta = true;
        public string Lobby = "DesktopCrossplayCooperative";
        public byte TipoLobby = 2; // SqlLobby, como el juego
        public bool LimpiarCache = true;
        public bool PublicarUserId = true;
    }

    internal sealed class ClientePun : IPhotonPeerListener, IDisposable
    {
        public readonly string Nombre;
        public readonly PhotonPeer Peer;
        private readonly object cerrojo = new object();
        private readonly List<StatusCode> estados = new List<StatusCode>();
        private readonly List<OperationResponse> respuestas = new List<OperationResponse>();
        private readonly List<EventData> eventos = new List<EventData>();
        public readonly List<string> Depuracion = new List<string>();
        private volatile bool vivo = true;

        public string VersionApp = "1.0.6_1.81b1";
        public string UserId;
        public int ActorNr = -1;
        public string SalaActual;
        public string DireccionJuego;
        public string Maestro = "127.0.0.1:" + Entorno.PuertoMaestro;
        /// <summary>El evento Join (255) del propio actor, el que dispara OnJoinedRoom en PUN.</summary>
        public EventData UltimoJoinPropio;

        public ClientePun(string nombre)
        {
            Nombre = nombre;
            Peer = new PhotonPeer(this, ConnectionProtocol.Tcp);
            // Los ajustes que pone el juego al arrancar (T17NetManager.cs:237-253).
            Peer.ChannelCount = 19;
            Peer.DisconnectTimeout = 60000;
            Peer.SentCountAllowance = 10;
            Peer.TimePingInterval = 1000;
            Peer.LimitOfUnreliableCommands = 0;
            Peer.MaximumTransferUnit = 1200;
            lock (Vivos)
            {
                Vivos.Add(this);
                if (bomba == null)
                {
                    bomba = new Thread(Bombear);
                    bomba.IsBackground = true;
                    bomba.Name = "bomba de los clientes";
                    bomba.Start();
                }
            }
        }

        // TRAMPA (medida el 27-nov-2026): todos los PhotonPeer comparten el Protocol16 estático (PeerBase.protocol =
        // Protocol.ProtocolDefault) y su DeserializeString usa un búfer sin cerrojo. Con un hilo de Service por
        // cliente, las cadenas de un cliente salían con bytes de otro. Como en Unity (un solo hilo principal),
        // un único hilo llama Service() de todos los clientes, cada 2 ms.
        private static readonly List<ClientePun> Vivos = new List<ClientePun>();
        private static Thread bomba;

        private static void Bombear()
        {
            while (true)
            {
                ClientePun[] todos;
                lock (Vivos) todos = Vivos.ToArray();
                foreach (ClientePun c in todos)
                {
                    if (!c.vivo) continue;
                    try
                    {
                        c.Peer.Service();
                    }
                    catch (Exception e)
                    {
                        lock (c.cerrojo) c.Depuracion.Add("excepción en Service: " + e);
                    }
                }
                Thread.Sleep(2);
            }
        }

        // ---------------------------------------------------------------- IPhotonPeerListener

        public void DebugReturn(DebugLevel level, string message)
        {
            lock (cerrojo)
            {
                Depuracion.Add(level + ": " + message);
                Monitor.PulseAll(cerrojo);
            }
        }

        public void OnOperationResponse(OperationResponse r)
        {
            lock (cerrojo)
            {
                respuestas.Add(r);
                Monitor.PulseAll(cerrojo);
            }
        }

        public void OnStatusChanged(StatusCode s)
        {
            lock (cerrojo)
            {
                estados.Add(s);
                Monitor.PulseAll(cerrojo);
            }
        }

        public void OnEvent(EventData e)
        {
            lock (cerrojo)
            {
                eventos.Add(e);
                Monitor.PulseAll(cerrojo);
            }
        }

        // ---------------------------------------------------------------- esperas

        private bool Esperar(Func<bool> condicion, int ms)
        {
            int fin = Environment.TickCount + ms;
            lock (cerrojo)
            {
                while (!condicion())
                {
                    int queda = fin - Environment.TickCount;
                    if (queda <= 0) return false;
                    Monitor.Wait(cerrojo, Math.Min(queda, 20));
                }
                return true;
            }
        }

        public void EsperarEstado(StatusCode s, int ms)
        {
            bool ok = Esperar(delegate { return estados.Contains(s); }, ms);
            if (!ok) throw new FalloPrueba(Nombre + ": no llegó el estado " + s + " en " + ms + " ms (llegaron: " + string.Join(",", estados.ConvertAll(x => x.ToString()).ToArray()) + "; depuración: " + UltimaDepuracion() + ")");
            lock (cerrojo) estados.Remove(s);
        }

        public bool LlegaEstado(StatusCode s, int ms)
        {
            return Esperar(delegate { return estados.Contains(s); }, ms);
        }

        public List<StatusCode> Estados()
        {
            lock (cerrojo) return new List<StatusCode>(estados);
        }

        public string UltimaDepuracion()
        {
            lock (cerrojo)
            {
                return Depuracion.Count == 0 ? "-" : Depuracion[Depuracion.Count - 1];
            }
        }

        public OperationResponse EsperarRespuesta(byte op, int ms)
        {
            OperationResponse r = null;
            bool ok = Esperar(delegate
            {
                r = respuestas.Find(x => x.OperationCode == op);
                return r != null;
            }, ms);
            if (!ok) throw new FalloPrueba(Nombre + ": no llegó la respuesta a la op " + op + " en " + ms + " ms (depuración: " + UltimaDepuracion() + ")");
            lock (cerrojo) respuestas.Remove(r);
            return r;
        }

        public bool LlegaRespuesta(byte op, int ms)
        {
            return Esperar(delegate { return respuestas.Exists(x => x.OperationCode == op); }, ms);
        }

        /// <summary>Espera un evento que cumpla el filtro y lo saca de la lista.</summary>
        public EventData EsperarEvento(Predicate<EventData> filtro, int ms, string que)
        {
            EventData e = null;
            bool ok = Esperar(delegate
            {
                e = eventos.Find(filtro);
                return e != null;
            }, ms);
            if (!ok) throw new FalloPrueba(Nombre + ": no llegó " + que + " en " + ms + " ms (eventos en cola: " + DescribirEventos() + ")");
            lock (cerrojo) eventos.Remove(e);
            return e;
        }

        public EventData EsperarEvento(byte codigo, int ms)
        {
            return EsperarEvento(x => x.Code == codigo, ms, "el evento " + codigo);
        }

        /// <summary>true si en ms llega un evento que cumpla el filtro (sin sacarlo).</summary>
        public bool LlegaEvento(Predicate<EventData> filtro, int ms)
        {
            return Esperar(delegate { return eventos.Exists(filtro); }, ms);
        }

        public List<EventData> Eventos(Predicate<EventData> filtro)
        {
            lock (cerrojo) return eventos.FindAll(filtro);
        }

        public void OlvidarEventos()
        {
            lock (cerrojo) eventos.Clear();
        }

        public string DescribirEventos()
        {
            lock (cerrojo)
            {
                List<string> s = new List<string>();
                foreach (EventData e in eventos) s.Add(e.Code + (e.Parameters.ContainsKey(254) ? "@" + e[254] : ""));
                return s.Count == 0 ? "ninguno" : string.Join(" ", s.ToArray());
            }
        }

        // ---------------------------------------------------------------- operaciones

        public void Conectar(string direccion, bool cifrar)
        {
            lock (cerrojo) estados.Clear();
            if (!Peer.Connect(direccion, string.Empty)) throw new FalloPrueba(Nombre + ": Connect devolvió false");
            EsperarEstado(StatusCode.Connect, 5000);
            if (cifrar)
            {
                if (!Peer.EstablishEncryption()) throw new FalloPrueba(Nombre + ": EstablishEncryption devolvió false");
                EsperarEstado(StatusCode.EncryptionEstablished, 5000);
                Afirmar.Cierto(Peer.IsEncryptionAvailable, Nombre + ": tras EncryptionEstablished el cifrado no está disponible");
            }
        }

        public void Desconectar()
        {
            if (Peer.PeerState == PeerStateValue.Disconnected) return;
            lock (cerrojo) estados.Remove(StatusCode.Disconnect);
            Peer.Disconnect();
            EsperarEstado(StatusCode.Disconnect, 5000);
        }

        public OperationResponse Op(byte op, Dictionary<byte, object> parametros, bool cifrar)
        {
            return Op(op, parametros, cifrar, 0, 5000);
        }

        public OperationResponse Op(byte op, Dictionary<byte, object> parametros, bool cifrar, byte canal, int ms)
        {
            lock (cerrojo) respuestas.RemoveAll(x => x.OperationCode == op);
            if (!Peer.OpCustom(op, parametros, true, canal, cifrar)) throw new FalloPrueba(Nombre + ": OpCustom(" + op + ") devolvió false");
            return EsperarRespuesta(op, ms);
        }

        public void Enviar(byte op, Dictionary<byte, object> parametros, bool cifrar, byte canal)
        {
            if (!Peer.OpCustom(op, parametros, true, canal, cifrar)) throw new FalloPrueba(Nombre + ": OpCustom(" + op + ") devolvió false");
        }

        /// <summary>Authenticate como LoadBalancingPeer.OpAuthenticate (cifrada si ya hay claves).</summary>
        public OperationResponse Autenticar()
        {
            Dictionary<byte, object> p = new Dictionary<byte, object>();
            p[220] = VersionApp;
            p[224] = Entorno.AppIdDePrueba;
            p[210] = "none";
            if (!string.IsNullOrEmpty(UserId)) p[225] = UserId;
            OperationResponse r = Op(230, p, Peer.IsEncryptionAvailable);
            if (r.ReturnCode == 0 && r.Parameters.ContainsKey(225)) UserId = (string)r[225];
            return r;
        }

        public void IrAlMaestro()
        {
            Conectar(Maestro, true);
            OperationResponse r = Autenticar();
            Afirmar.Igual((short)0, r.ReturnCode, Nombre + ": Authenticate en el maestro");
        }

        /// <summary>Opciones de sala como LoadBalancingPeer.RoomOptionsToOpParameters.</summary>
        private static void OpcionesAParametros(Dictionary<byte, object> op, OpcionesSala o)
        {
            Hashtable h = new Hashtable();
            h[(byte)253] = o.Abierta;
            h[(byte)254] = o.Visible;
            h[(byte)250] = o.ListadasEnLobby ?? new string[0];
            foreach (System.Collections.DictionaryEntry kv in o.Propiedades)
            {
                if (kv.Key is string) h[kv.Key] = kv.Value;
            }
            if (o.MaxJugadores > 0) h[(byte)255] = o.MaxJugadores;
            op[248] = h;
            op[241] = o.LimpiarCache;
            if (o.LimpiarCache) h[(byte)249] = true;
            if (o.PublicarUserId) op[239] = true;
        }

        private static Hashtable PropsJugador()
        {
            Hashtable h = new Hashtable();
            h[(byte)255] = string.Empty; // AllProperties: NickName, que el juego deja vacío
            return h;
        }

        /// <summary>CreateRoom completo (maestro → juego). Devuelve la respuesta del servidor de juego.</summary>
        public OperationResponse CrearSala(string nombre, OpcionesSala o)
        {
            IrAlMaestro();
            Dictionary<byte, object> m = new Dictionary<byte, object>();
            if (!string.IsNullOrEmpty(nombre)) m[255] = nombre;
            if (!string.IsNullOrEmpty(o.Lobby))
            {
                m[213] = o.Lobby;
                m[212] = o.TipoLobby;
            }
            OperationResponse rm = Op(227, m, false);
            if (rm.ReturnCode != 0) return rm;
            DireccionJuego = (string)rm[230];
            string nombreFinal = rm.Parameters.ContainsKey(255) ? (string)rm[255] : nombre;
            Desconectar();

            Conectar(DireccionJuego, true);
            OperationResponse ra = Autenticar();
            Afirmar.Igual((short)0, ra.ReturnCode, Nombre + ": Authenticate en el servidor de juego");
            Dictionary<byte, object> j = new Dictionary<byte, object>();
            j[255] = nombreFinal;
            if (!string.IsNullOrEmpty(o.Lobby))
            {
                j[213] = o.Lobby;
                j[212] = o.TipoLobby;
            }
            j[249] = PropsJugador();
            j[250] = true;
            OpcionesAParametros(j, o);
            OperationResponse r = Op(227, j, false);
            if (r.ReturnCode == 0)
            {
                ActorNr = (int)r[254];
                SalaActual = nombreFinal;
                UltimoJoinPropio = EsperarEvento(x => x.Code == 255 && (int)x[254] == ActorNr, 5000, "el evento Join propio");
            }
            return r;
        }

        /// <summary>JoinRoom completo (maestro → juego). modo 1 = JoinOrCreate.</summary>
        public OperationResponse UnirseSala(string nombre, byte modo, OpcionesSala o)
        {
            IrAlMaestro();
            Dictionary<byte, object> m = new Dictionary<byte, object>();
            m[255] = nombre;
            if (modo == 1)
            {
                m[215] = (byte)1;
                if (o != null)
                {
                    m[213] = o.Lobby;
                    m[212] = o.TipoLobby;
                }
            }
            OperationResponse rm = Op(226, m, false);
            if (rm.ReturnCode != 0) return rm;
            Afirmar.Cierto(!rm.Parameters.ContainsKey(255) || (string)rm[255] == nombre, "el maestro no debe cambiar el nombre en JoinGame");
            DireccionJuego = (string)rm[230];
            Desconectar();
            return UnirseEnJuego(nombre, modo, o);
        }

        /// <summary>Solo la parte del servidor de juego (para probar lo que pasa allí aunque el maestro dijera otra cosa).</summary>
        public OperationResponse UnirseEnJuego(string nombre, byte modo, OpcionesSala o)
        {
            Conectar(DireccionJuego ?? ("127.0.0.1:" + Entorno.PuertoJuego), true);
            OperationResponse ra = Autenticar();
            Afirmar.Igual((short)0, ra.ReturnCode, Nombre + ": Authenticate en el servidor de juego");
            Dictionary<byte, object> j = new Dictionary<byte, object>();
            j[255] = nombre;
            if (modo == 1)
            {
                j[215] = (byte)1;
                if (o != null)
                {
                    j[213] = o.Lobby;
                    j[212] = o.TipoLobby;
                }
            }
            j[249] = PropsJugador();
            j[250] = true;
            if (modo == 1) OpcionesAParametros(j, o ?? new OpcionesSala());
            OperationResponse r = Op(226, j, false);
            if (r.ReturnCode == 0)
            {
                ActorNr = (int)r[254];
                SalaActual = nombre;
                UltimoJoinPropio = EsperarEvento(x => x.Code == 255 && (int)x[254] == ActorNr, 5000, "el evento Join propio");
            }
            return r;
        }

        /// <summary>LeaveRoom de PUN: op 254 sin parámetros, luego desconecta.</summary>
        public void Salir()
        {
            OperationResponse r = Op(254, null, false);
            Afirmar.Igual((short)0, r.ReturnCode, Nombre + ": Leave");
            Desconectar();
            ActorNr = -1;
            SalaActual = null;
        }

        /// <summary>RaiseEvent como LoadBalancingPeer.OpRaiseEvent.</summary>
        public void Evento(byte codigo, object datos, OpcionesEvento o)
        {
            Dictionary<byte, object> p = new Dictionary<byte, object>();
            p[244] = codigo;
            if (datos != null) p[245] = datos;
            if (o == null) o = new OpcionesEvento();
            if (o.Cache != 0) p[247] = o.Cache;
            if (o.Receptores != 0) p[246] = o.Receptores;
            if (o.Grupo != 0) p[240] = o.Grupo;
            if (o.Destinos != null) p[252] = o.Destinos;
            if (!Peer.OpCustom(253, p, o.Fiable, o.Canal, o.Cifrar)) throw new FalloPrueba(Nombre + ": OpRaiseEvent devolvió false");
        }

        /// <summary>ChangeGroups como LoadBalancingPeer.OpChangeGroups.</summary>
        public void CambiarGrupos(byte[] quitar, byte[] anadir)
        {
            Dictionary<byte, object> p = new Dictionary<byte, object>();
            if (quitar != null) p[239] = quitar;
            if (anadir != null) p[238] = anadir;
            Enviar(248, p, false, 0);
        }

        /// <summary>SetProperties de sala (actor = 0) o de actor, como OpSetPropertiesOfRoom / OpSetPropertiesOfActor.</summary>
        public OperationResponse PonerPropiedades(int actor, Hashtable props, Hashtable esperadas)
        {
            Dictionary<byte, object> p = new Dictionary<byte, object>();
            p[251] = props;
            if (actor > 0) p[254] = actor;
            p[250] = true;
            if (esperadas != null && esperadas.Count > 0) p[231] = esperadas;
            return Op(252, p, false);
        }

        public void Dispose()
        {
            try
            {
                if (Peer.PeerState != PeerStateValue.Disconnected) Peer.Disconnect();
            }
            catch (Exception)
            {
            }
            vivo = false;
            lock (Vivos) Vivos.Remove(this);
            try
            {
                Peer.StopThread();
            }
            catch (Exception)
            {
            }
        }
    }
}
