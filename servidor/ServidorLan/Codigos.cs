// Códigos del protocolo LoadBalancing de Photon tal como los usa el cliente del juego
// (PUN clásico 1.81, Photon3Unity3D 4.1.1.9). Fuente: PROTOCOLO-PHOTON.md §6-§8 y el cliente descompilado.
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Conformidad")]

namespace ServidorLan
{
    /// <summary>Códigos de operación (byte 0 de la petición).</summary>
    internal static class Op
    {
        public const byte InitEncryption = 0;      // operación interna (tipo de mensaje 6/7)
        public const byte PingInterno = 1;         // operación interna, solo sin tramas (WebSocket)
        public const byte Authenticate = 230;
        public const byte AuthenticateOnce = 231;
        public const byte JoinLobby = 229;
        public const byte LeaveLobby = 228;
        public const byte CreateGame = 227;
        public const byte JoinGame = 226;
        public const byte JoinRandomGame = 225;
        public const byte FindFriends = 222;
        public const byte GetRegions = 220;
        public const byte GetGameList = 217;
        public const byte Leave = 254;
        public const byte RaiseEvent = 253;
        public const byte SetProperties = 252;
        public const byte GetProperties = 251;
        public const byte ChangeGroups = 248;
        /// <summary>Propia de ServidorLan (no es de Photon; PUN nunca la manda): versión del anfitrión y salas con su estado.</summary>
        public const byte ConsultaLan = ParConsulta.Operacion;
    }

    /// <summary>
    /// Operación «consulta LAN» (código 120): la manda el plugin del invitado ANTES de que el juego conecte, en claro y sin
    /// autenticar, para saber si hay partida, de qué versión y en qué estado. La entienden ConsultaLan (cliente) y LogicaLb.
    /// </summary>
    public static class ParConsulta
    {
        public const byte Operacion = 120;
        public const string Formato = "EscapistsLAN-consulta/1";
        public const byte ClaveFormato = 1;          // string
        public const byte VersionJuego = 2;          // string (puede faltar)
        public const byte VersionMod = 3;            // string (puede faltar)
        public const byte NombreAnfitrion = 4;       // string (puede faltar)
        public const byte TopeJugadores = 5;         // int
        public const byte VersionServidor = 6;       // string
        public const byte SalaNombre = 10;           // string[]
        public const byte SalaLobby = 11;            // string[]
        public const byte SalaJugadores = 12;        // int[]
        public const byte SalaMaximo = 13;           // int[] (máximo efectivo, con el tope del servidor)
        public const byte SalaAbierta = 14;          // bool[]
        public const byte SalaVisible = 15;          // bool[]
        public const byte SalaVersionApp = 16;       // string[] (parámetro 220 de quien la creó)
        /// <summary>
        /// Hashtable {nombre de sala → propiedades de lobby EN BRUTO}, la misma forma que la op 217 (D4: el servidor no las
        /// interpreta; las lee ConsultaLan en el cliente: «C2» GameState, «C3» prisión, «12» clave de la prisión, «C5» anfitrión).
        /// </summary>
        public const byte SalaPropiedades = 17;

        /// <summary>
        /// R7, en la PETICIÓN (opcional): nombre de quien pregunta, para que el anfitrión vea quién le está buscando. Un
        /// ServidorLan anterior no mira los parámetros de la petición (lo ignora) y un cliente anterior no lo manda.
        /// </summary>
        public const byte NombreQuienPregunta = 20;

        /// <summary>Caracteres que se guardan del nombre de quien pregunta (después de quitar controles y bytes que no eran UTF-8).</summary>
        public const int MaximoNombre = 16;

        /// <summary>
        /// F7 (28-nov): código de retorno de la op 120 en la escucha de JUEGO (el puerto del anfitrión + 1): ahí no se busca
        /// la partida. ConsultaLan lo da como NoEsPartidaLan con RespuestaConsulta.EscuchaDeJuego. No es un código de Photon.
        /// </summary>
        public const short CodigoEscuchaDeJuego = 1120;

        /// <summary>
        /// F1/F2 (28-nov): lo que el filtro de direcciones escribe antes de cerrar una conexión que no admite, para que la
        /// consulta del invitado distinga «el anfitrión no te deja entrar» (Rechazada) de un cierre sin un byte (otro programa,
        /// o el tope de conexiones lleno: NoEsPartidaLan). Ocho bytes ASCII («E2LAN:NO»): menos que los 9 de la cabecera de
        /// una trama de Photon, así que el cliente del juego que la recibe nunca lee una longitud de ella y cae igual que con
        /// un corte (SocketTcp.ReceiveLoop: DisconnectByServer, MEDIDO en I31); y empieza por «E», ni FB ni F0. Una vez
        /// repartida no se cambia: es lo que reconocen los invitados.
        /// </summary>
        internal static readonly byte[] MarcaRechazo = { 0x45, 0x32, 0x4C, 0x41, 0x4E, 0x3A, 0x4E, 0x4F };
    }

    /// <summary>Claves de parámetro (tabla de parámetros de petición, respuesta y evento).</summary>
    internal static class Par
    {
        public const byte ClavePublica = 1;        // InitEncryption: clave pública (cliente y servidor)
        public const byte AmigosIds = 1;           // FindFriends petición: string[]; respuesta: bool[]
        public const byte AmigosSalas = 2;         // FindFriends respuesta: string[]
        public const byte NuevoMaestro = 203;      // evento Leave
        public const byte Region = 210;
        public const byte TipoLobby = 212;
        public const byte NombreLobby = 213;
        public const byte ModoUnion = 215;         // JoinGame: 1 crear si no existe, 3 solo volver
        public const byte VersionApp = 220;
        public const byte Token = 221;
        public const byte ListaSalas = 222;        // GetGameList respuesta
        public const byte ModoEmparejar = 223;
        public const byte AppId = 224;             // NUNCA se registra ni se guarda
        public const byte UserId = 225;
        public const byte DireccionServidor = 230;
        public const byte Esperadas = 231;         // SetProperties: valores esperados (CAS)
        public const byte Inactivo = 233;
        public const byte Webhook = 234;
        public const byte GruposAnadir = 238;      // ChangeGroups
        public const byte GruposQuitar = 239;      // ChangeGroups
        public const byte PublicarUserId = 239;    // CreateGame (mismo número, otra operación)
        public const byte Grupo = 240;             // RaiseEvent
        public const byte LimpiarCache = 241;      // CreateGame
        public const byte Codigo = 244;            // RaiseEvent: código del evento
        public const byte Datos = 245;             // RaiseEvent: carga; JoinRandom: filtro SQL
        public const byte Receptores = 246;
        public const byte Cache = 247;
        public const byte PropsSala = 248;
        public const byte PropsActor = 249;
        public const byte Difundir = 250;
        public const byte Propiedades = 251;       // SetProperties y evento PropertiesChanged
        public const byte Actores = 252;           // int[]: lista de actores o actores destino
        public const byte ObjetivoProps = 253;     // evento PropertiesChanged: 0 sala, si no actorNr
        public const byte ActorNr = 254;
        public const byte NombreSala = 255;
    }

    /// <summary>Códigos de evento que genera el propio servidor.</summary>
    internal static class Ev
    {
        public const byte Join = 255;
        public const byte Leave = 254;
        public const byte PropertiesChanged = 253;
    }

    /// <summary>Claves bien conocidas de las propiedades de sala (GamePropertyKey).</summary>
    internal static class PropSala
    {
        public const byte MaxJugadores = 255;      // byte
        public const byte Visible = 254;           // bool
        public const byte Abierta = 253;           // bool
        public const byte NumJugadores = 252;      // byte (solo en listas de lobby)
        public const byte Quitada = 251;           // bool (solo en actualizaciones de lista)
        public const byte ListadasEnLobby = 250;   // string[]
        public const byte LimpiarCache = 249;      // bool
        public const byte Maestro = 248;           // int
        public const byte UsuariosEsperados = 247; // string[]
    }

    /// <summary>Claves bien conocidas de las propiedades de actor.</summary>
    internal static class PropActor
    {
        public const byte Apodo = 255;             // string
        public const byte Inactivo = 254;          // bool
        public const byte UserId = 253;            // string
    }

    /// <summary>Códigos de retorno (ErrorCode de Photon; los que trata el juego: 32765, 32764, 32758).</summary>
    internal static class Err
    {
        public const short Ok = 0;
        public const short NoPermitidoEnEsteEstado = -3;   // OperationNotAllowedInCurrentState
        public const short OperacionInvalida = -2;         // InvalidOperationCode / InvalidOperation
        public const short ErrorInterno = -1;              // InternalServerError
        public const short SalaYaExiste = 32766;           // GameIdAlreadyExists
        public const short SalaLlena = 32765;              // GameFull
        public const short SalaCerrada = 32764;            // GameClosed
        public const short NingunaSalaLibre = 32760;       // NoRandomMatchFound
        public const short SalaNoExiste = 32758;           // GameDoesNotExist
    }

    /// <summary>Modos de caché de RaiseEvent (EventCaching).</summary>
    internal static class Cache
    {
        public const byte NoGuardar = 0;
        public const byte AnadirSala = 4;          // AddToRoomCache
        public const byte AnadirSalaGlobal = 5;    // AddToRoomCacheGlobal
        public const byte Quitar = 6;              // RemoveFromRoomCache
        public const byte QuitarDeAusentes = 7;    // RemoveFromRoomCacheForActorsLeft
    }

    /// <summary>Tipos de mensaje del transporte (EgMessageType), byte 1 tras la firma F3.</summary>
    internal static class TipoMensaje
    {
        public const byte Init = 0;
        public const byte InitResponse = 1;
        public const byte Operacion = 2;
        public const byte RespuestaOperacion = 3;
        public const byte Evento = 4;
        public const byte OperacionInterna = 6;
        public const byte RespuestaInterna = 7;
        public const byte BitCifrado = 0x80;
    }
}
