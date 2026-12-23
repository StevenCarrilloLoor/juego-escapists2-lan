// Lo que el modelo necesita del mundo, como interfaces: así ModeloLan no depende de Unity ni del juego y se prueba con
// dobles (pruebas\Plugin\). Las implementaciones reales están en plugin\EscapistsLAN\Juego\.
// Todo se llama desde el hilo principal de Unity salvo lo que se dice.
using System.Collections.Generic;
using ServidorLan;

namespace EscapistsLAN.Logica
{
    /// <summary>Valores guardados entre sesiones (en el juego: BepInEx\config\escapistslan.cfg).</summary>
    public interface IAlmacen
    {
        string Leer(string clave, string porDefecto);
        void Escribir(string clave, string valor);
    }

    /// <summary>El ServidorLan del anfitrión.</summary>
    public interface IServidorEmbebido
    {
        /// <summary>Abre los puertos. Lanza System.Net.Sockets.SocketException si están ocupados o reservados.</summary>
        void Arrancar(int puerto, string versionJuego, string versionMod, string nombreAnfitrion);
        void Detener();
        bool EnMarcha { get; }
        void CambiarNombre(string nombreAnfitrion);
        /// <summary>null si no está en marcha.</summary>
        EstadoServidor Estado();
        /// <summary>
        /// Direcciones de este PC en adaptadores de VPN: lo que llega por ellas entra tenga el rango que tenga (bloque V,
        /// Servidor.FijarDireccionesLocalesDeConfianza). Textos IPv4; las que no se lean se ignoran.
        /// </summary>
        void FijarLocalesDeConfianza(IList<string> ips);
        /// <summary>Direcciones remotas que el jugador dejó entrar a mano (Servidor.FijarDireccionesPermitidas).</summary>
        void FijarPermitidas(IList<string> ips);
    }

    /// <summary>Pide consultas LAN sin bloquear. El resultado llega después por ModeloLan.RecibirConsulta(id, …).</summary>
    public interface IConsultor
    {
        /// <summary><paramref name="nombre"/>: el nombre LAN del invitado, para que el anfitrión vea quién le busca (null = sin nombre).</summary>
        void Pedir(int id, string ip, int puerto, string nombre);
    }

    /// <summary>Un adaptador de red con una IPv4, tal como lo cuenta Windows.</summary>
    public sealed class InterfazLocal
    {
        public string Nombre;
        public string Descripcion;
        /// <summary>NetworkInterfaceType como texto: «Wireless80211», «Ethernet», «Loopback», «Ppp», «Tunnel», «Unknown»…</summary>
        public string Tipo;
        public string Ip;
        public bool Activa = true;

        public InterfazLocal() { }

        public InterfazLocal(string nombre, string descripcion, string tipo, string ip)
        {
            Nombre = nombre;
            Descripcion = descripcion;
            Tipo = tipo;
            Ip = ip;
        }
    }

    public interface IRedLocal
    {
        List<InterfazLocal> Interfaces();
    }

    public interface IPortapapeles
    {
        bool Copiar(string texto);
    }

    /// <summary>Un jugador tal como lo ve el juego (Gamer + PhotonPlayer).</summary>
    public sealed class JugadorJuego
    {
        public int Actor;
        public string Nombre;
        public bool Local;
        /// <summary>Ya tiene personaje en la prisión (Gamer.m_PlayerObject): «dentro». Si no, «entrando».</summary>
        public bool ConPersonaje;

        public JugadorJuego() { }

        public JugadorJuego(int actor, string nombre, bool local, bool conPersonaje)
        {
            Actor = actor;
            Nombre = nombre;
            Local = local;
            ConPersonaje = conPersonaje;
        }
    }

    /// <summary>Foto del juego en un fotograma: lo que el modelo necesita para decidir.</summary>
    public sealed class InstantaneaJuego
    {
        /// <summary>GLOBALSTART_MODE como texto: «SHOW_FRONTEND», «IN_LEVEL», «START_LEVEL_LOAD»…</summary>
        public string Modo;
        /// <summary>Conectado a un servidor de verdad (no el modo sin conexión).</summary>
        public bool Conectado;
        /// <summary>En una sala de verdad (no la «offline room»).</summary>
        public bool EnSala;
        public string Sala;
        public bool SoyMaestro;
        /// <summary>El jugador primario ya eligió personaje y está jugando (Gamer.m_eCharacterSelectionStage == EnabledInGame).</summary>
        public bool Jugando;
        /// <summary>Nombre de la prisión de la sala, ya traducido; null si no se sabe.</summary>
        public string Prision;
        public List<JugadorJuego> Jugadores = new List<JugadorJuego>();
        /// <summary>Último aviso de ErrorDialogHandler desde la foto anterior («PhotonDisconnected», «Kicked»…); null si ninguno.</summary>
        public string UltimoError;
        /// <summary>
        /// Tipo de la partida en curso (ConfigManager.gameType = PrisonConfig.ConfigType): ModeloLan.TipoCooperativa,
        /// TipoVersus o TipoUnJugador (tutorial, prueba del editor). -1 si no se sabe.
        /// </summary>
        public int TipoPartida = -1;
    }

    /// <summary>El juego, visto por el modelo.</summary>
    public interface IJuegoLan
    {
        InstantaneaJuego Leer();
        /// <summary>Cadena de emparejamiento del juego (T17NetConnectAndJoinRoom.AppVersion).</summary>
        string VersionJuego();
        /// <summary>Nombre de Steam (para el nombre por defecto); null si no se puede leer.</summary>
        string NombreSteam();
        /// <summary>Nombre de un GLOBALSTART_MODE por su número (la propiedad «C2» de la sala); null si no existe.</summary>
        string NombreModo(int modo);
        /// <summary>Nombre de la prisión en el idioma del juego a partir de su clave (propiedad «12»); null si no hay.</summary>
        string TraducirPrision(string clave);
        /// <summary>Enciende el modo LAN: parches de plataforma, conexión a ip:puerto por TCP, identidad propia.</summary>
        void ActivarLan(string ip, int puerto, string nombre, string id);
        void CambiarIdentidad(string nombre, string id);
        /// <summary>Apaga el modo LAN y deja el juego como sin el mod (protocolo, identidad de Steam, conexión por defecto).</summary>
        void DesactivarLan();
        /// <summary>Entra en la sala con el flujo de invitación del juego (T17NetInvites.StartJoiningRoom).</summary>
        bool Unirse(string sala);
        /// <summary>
        /// Sale de la partida en curso (GlobalStart.DisconnectAndEndLevel), de la sala en el menú, o anula una entrada por
        /// invitación que aún no ha llegado a la prisión. Devuelve true si ya salió o lo pidió; false si el juego está
        /// cargando o cerrando un nivel: entonces no toca nada y hay que pedirlo otra vez más tarde (pedir «sin conexión»
        /// a media carga no la para: el invitado acababa en una copia local de la prisión, MEDIDO 27-nov).
        /// </summary>
        bool SalirDeLaPartida();
        /// <summary>
        /// El anfitrión pasa su prisión en línea a LOCAL sin salir de ella, como la pausa con MODO → LOCAL
        /// (PauseMenu.OnPlaymodeContextItemClicked caso 0 + OnOfflineRequest). Los invitados pierden la conexión.
        /// </summary>
        void VolverALocal();
        /// <summary>
        /// Pasa la prisión local en curso a partida en línea PRIVADA, por el mismo camino que la pausa (MODO → PRIVADA:
        /// PauseMenu.OnOnlineRequest). Con el modo LAN encendido acaba en nuestro servidor. Devuelve si se pudo pedir.
        /// </summary>
        bool PasarAEnLinea();
        /// <summary>
        /// Anula un PasarAEnLinea que aún no tiene sala (NetGoOnlineHelper.Cancel) sin que el juego enseñe su aviso de
        /// conexión fallida; la prisión sigue en local.
        /// </summary>
        void CancelarSubida();
        /// <summary>Olvida el aviso de error que el juego haya dado desde la última lectura y que aún no se ha leído.</summary>
        void DescartarAviso();
    }
}
