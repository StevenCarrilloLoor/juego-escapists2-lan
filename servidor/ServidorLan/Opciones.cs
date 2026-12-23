// API pública para quien embeba el servidor (el plugin del anfitrión o la consola).
using System;
using System.Collections.Generic;
using System.Net;

namespace ServidorLan
{
    /// <summary>Ajustes del servidor. Los valores por defecto son los del juego (4 jugadores, puertos 5055/5056).</summary>
    public sealed class OpcionesServidor
    {
        /// <summary>Puerto TCP del maestro (adonde llama PhotonNetwork.ConnectToMaster).</summary>
        public int PuertoMaestro = 5055;

        /// <summary>Puerto TCP del servidor de juego. 0 = PuertoMaestro + 1.</summary>
        public int PuertoJuego = 0;

        /// <summary>Dirección local en la que se escucha. Por defecto todas las IPv4 (LAN y VPN).</summary>
        public IPAddress DireccionEscucha = IPAddress.Any;

        /// <summary>
        /// IP que se anuncia al cliente como servidor de juego. null = la IP local por la que entró
        /// esa conexión al maestro (127.0.0.1 para el anfitrión, la IP de VPN para los demás).
        /// </summary>
        public string DireccionJuegoAnunciada = null;

        /// <summary>Destino de los mensajes del servidor. Se llama desde hilos del servidor: quien lo reciba debe ser seguro entre hilos.</summary>
        public Action<string> Registro = null;

        /// <summary>Registro detallado de cada mensaje (códigos, claves, tamaños; nunca el AppId ni el contenido de las cargas).</summary>
        public bool RegistroProtocolo = false;

        /// <summary>Tope de jugadores por sala. El efectivo es min(MaxPlayers de la sala, este tope); 0 = sin tope del servidor.</summary>
        public int TopeJugadoresPorSala = 4;

        /// <summary>Conexiones TCP simultáneas como máximo (maestro y juego juntos). Las demás se cierran al aceptarlas.</summary>
        public int MaximoConexiones = 32;

        /// <summary>
        /// Conexiones simultáneas desde una misma dirección que no sea 127.0.0.1 (el anfitrión no tiene este tope). Así un solo
        /// equipo no llena el servidor con conexiones ociosas. De dónde sale: cada jugador usa 1 conexión a la vez (maestro y
        /// luego juego, nunca las dos: MEDIDO, como mucho 2 conexiones vivas a la vez con DOS jugadores en las 25 sesiones de
        /// docs\evidencia\20261127\dos-*, a-LogOutput.log) más la consulta LAN, que se cierra al contestar. 12 dejan entrar
        /// desde una sola dirección (hermanos tras el mismo router, una VPN con NAT) a los 3 invitados que caben en una sala
        /// de 4, con 4 conexiones cada uno: maestro, juego, consulta y una caída que el servidor aún no ha cerrado (60 s).
        /// </summary>
        public int MaximoConexionesPorDireccion = 12;

        /// <summary>
        /// De MaximoConexiones, las que solo puede usar 127.0.0.1: los demás equipos juntos no pasan de MaximoConexiones menos
        /// esta reserva (32 - 8 = 24 por defecto), así el juego del propio anfitrión siempre puede conectar y consultar. 8 =
        /// las dos instancias del laboratorio en este PC (maestro, juego y consulta cada una) con margen.
        /// </summary>
        public int ConexionesReservadasAnfitrion = 8;

        /// <summary>Tamaño máximo de una trama que manda un cliente. Una cabecera que anuncie más cierra la conexión.</summary>
        public int TamanoMaximoTrama = 10 * 1024 * 1024;

        /// <summary>Segundos sin recibir nada (ni pings) antes de cerrar la conexión. El cliente hace ping cada 1 s (10 s en cargas).</summary>
        public int SegundosInactividad = 60;

        /// <summary>Segundos máximos para recibir el resto de una trama empezada. Corta a quien se queda a medias.</summary>
        public int SegundosTramaIncompleta = 30;

        /// <summary>
        /// Bytes pendientes de enviar a un cliente antes de darlo por atascado y cerrarlo (con la cola vacía cabe cualquier
        /// mensaje). Cuenta lo que espera, así que una ráfaga mayor también corta a quien sí lee: el juego anda muy por debajo.
        /// </summary>
        public long MaximoBytesEnCola = 32L * 1024 * 1024;

        /// <summary>
        /// Bytes de propiedades que guarda una sala: las suyas más las de todos sus actores (clave y valor en bruto). Lo que
        /// lo pasaría se rechaza con -2 (CreateGame/JoinGame con 248/249, SetProperties). Reemplazar o borrar nunca se rechaza.
        /// De dónde sale: el juego real guarda como mucho 2 869 B en la sala (29 claves) y 111 B en la tabla de 2 actores
        /// (MEDIDO: resp 226 de b-red-traza.jsonl, 25 sesiones de dos jugadores de docs\evidencia\20261127\dos-*); 4 MB son
        /// más de 1000 veces eso y dejan pasar I15 (≈ 730 KB de propiedades de prueba).
        /// </summary>
        public long MaximoBytesPropiedadesPorSala = 4L * 1024 * 1024;

        /// <summary>
        /// Bytes (propiedades de sala y actores + caché de eventos) que pueden guardar ENTRE TODAS las salas en las que no hay
        /// nadie de este PC (127.0.0.1). La sala del anfitrión no cuenta ni se frena aquí (solo con sus topes por sala): así un
        /// equipo hostil de la red no puede ni agotar la memoria del proceso de 32 bits ni dejar sin sitio a la partida del
        /// anfitrión. Lo que lo pasaría: -2 en propiedades; un evento con caché se reenvía pero no se guarda (como con la caché
        /// llena). SUPUESTO el presupuesto: 96 MB caben de sobra en el proceso del juego; lo legítimo medido es ~3 KB por sala.
        /// </summary>
        public long MaximoBytesSalasSinAnfitrion = 96L * 1024 * 1024;

        /// <summary>
        /// Bytes de las propiedades listadas en el lobby (las claves de la 250) que se copian por sala en cada consulta LAN
        /// (op 120, sin autenticar, cada 2 s por invitado que espera) y en cada lista 217. Sin tope, una sala de 4 MB listados
        /// hacía que cada consulta reservara megas en el proceso de 32 bits. Lo que no cabe no se lista (sí lo demás). De
        /// dónde sale: la entrada entera de una sala del juego en la consulta ocupa 319 B (MEDIDO: resp 120, parámetro 17,
        /// en a-LogOutput.log de docs\evidencia\20261127\dos-*).
        /// </summary>
        public int MaximoBytesLobbyPorSala = 16 * 1024;

        /// <summary>
        /// Actores en la lista de destinos (252) de un RaiseEvent; una más larga se rechaza con -2 antes de recorrer la caché.
        /// De dónde sale: MaxPlayers es un byte (≤ 255 actores en una sala) y el juego manda siempre 1 (MEDIDO: 44 025
        /// RaiseEvent con 252, todos Int32[1], en las *-red-traza.jsonl de docs\evidencia\20261127\dos-*).
        /// </summary>
        public int MaximoDestinosPorEvento = 256;

        /// <summary>
        /// Bytes de una clave de propiedad tal como viaja (con su tipo y longitud): una más larga se rechaza con -2 en
        /// CreateGame/JoinGame (248, 249), SetProperties (251, 231) y JoinRandom. De dónde sale: las claves del juego ocupan
        /// 6 B como mucho (MEDIDO: la más larga de las trazas se escribe con 3 caracteres; LEÍDO: bytes como 255 y textos de
        /// 1-2 caracteres como 'C9' o '19', T17NetRoomGameView.cs:32-62 y NetMatchmakingConfig.cs:22-62).
        /// </summary>
        public int MaximoBytesClavePropiedad = 64;

        /// <summary>
        /// Entradas de la propiedad de sala 250 (claves que se enseñan en la lista y la consulta LAN, que las busca una a una
        /// en cada sala). Más: -2. De dónde sale: el juego lista 12 (MEDIDO: 250 = String[12] en resp 226 de las trazas).
        /// </summary>
        public int MaximoClavesListadasEnLobby = 128;

        /// <summary>
        /// Bytes UTF-8 de las cadenas que el servidor guarda y vuelve a escribir en otras respuestas: userId (225), versión de
        /// app (220), nombre de sala (255), lobby (213) y entradas de la 250. Se miden YA decodificadas: un byte que no es
        /// UTF-8 válido se lee como U+FFFD y vuelve a salir con 3 bytes. Más: -2 (y sin tocar el estado). Como mucho 32 767
        /// (lo que cabe en una cadena de Photon). De dónde sale: la más larga del juego es la versión de app, 52 bytes
        /// ('Escapists2_Desktop_Crossplay_Final_1.0.666175_1.81b1'); userId 36, nombre de sala 24, lobby 27 (MEDIDO en el
        /// registro de protocolo a-LogOutput.log de las 25 sesiones de docs\evidencia\20261127\dos-*).
        /// </summary>
        public int MaximoBytesCadena = 1024;

        /// <summary>Separar salas por la versión de app (parámetro 220), como hace Photon: versiones distintas no se ven.</summary>
        public bool SepararPorVersion = true;

        /// <summary>Cifrar las respuestas y eventos cuando la petición que los causa llegó cifrada (como Photon). false = todo en claro.</summary>
        public bool CifrarSalida = true;

        /// <summary>
        /// Solo se aceptan conexiones desde bucle local, redes privadas, enlace local y VPN conocidas (RedesLan.EsPermitida).
        /// false = desde cualquier dirección: solo si el anfitrión lo abre a propósito (SPEC-PLUGIN.md §2, Seguridad).
        /// </summary>
        public bool SoloRedesPrivadas = true;

        /// <summary>
        /// R7: direcciones LOCALES de este PC (las de los adaptadores de VPN del anfitrión). Con SoloRedesPrivadas, una conexión
        /// que llega por una de ellas (LocalEndPoint del socket aceptado) se admite tenga la dirección remota que tenga: lo que
        /// entra por el adaptador de una VPN viene de esa VPN, sea cual sea su rango (ZeroTier o WireGuard con rangos propios,
        /// Hamachi antiguo en 5/8…). No pongas aquí la de la red de casa: por ella llega lo reenviado desde internet. null o
        /// vacía = ninguna. En marcha: Servidor.FijarDireccionesLocalesDeConfianza.
        /// </summary>
        public IPAddress[] DireccionesLocalesDeConfianza = null;

        /// <summary>
        /// R7: direcciones REMOTAS permitidas a mano (el botón «dejarle entrar»): se admiten por cualquier dirección local. En
        /// marcha: Servidor.PermitirDireccion y Servidor.FijarDireccionesPermitidas.
        /// </summary>
        public IPAddress[] DireccionesPermitidas = null;

        /// <summary>Versión del juego del anfitrión (la cadena de emparejamiento, sin el sufijo de PUN). La devuelve la consulta LAN.</summary>
        public string VersionJuego = null;

        /// <summary>Versión del mod del anfitrión. La devuelve la consulta LAN para que el invitado diga «otra versión».</summary>
        public string VersionMod = null;

        /// <summary>Nombre del anfitrión que ve el invitado al consultar (se puede cambiar en marcha con Servidor.NombreAnfitrion).</summary>
        public string NombreAnfitrion = null;

        /// <summary>
        /// SOLO PARA MEDIR (0 = apagado): milisegundos que espera cada trama hacia los clientes antes de salir. El simulador de
        /// red de Photon no actúa sobre TCP (TPeer no lo llama), así que el retardo se simula aquí. Cambiable en marcha:
        /// Servidor.SimularRed.
        /// </summary>
        public int SimularRetardoMs = 0;

        /// <summary>
        /// SOLO PARA MEDIR (0 = apagado): probabilidad (0-1) por trama hacia un cliente de un parón de 300 ms antes de enviarla,
        /// como un reenvío de TCP tras perder un paquete (lo que viene detrás espera). Cambiable en marcha: Servidor.SimularRed.
        /// </summary>
        public double SimularPerdida = 0;

        /// <summary>Solo para las pruebas: sustituye a RedesLan.EsPermitida en el filtro de direcciones.</summary>
        internal Predicate<IPAddress> FiltroParaPruebas = null;

        /// <summary>
        /// SOLO PARA EL LABORATORIO (ApiLan.RechazarLlegadasPor, lan.py caso=rechazado): además del filtro normal, se rechaza
        /// lo que LLEGA POR esta dirección local (p. ej. 127.0.0.2), salvo las remotas permitidas a mano; lo que llega por
        /// cualquier otra (127.0.0.1: el propio anfitrión) sigue el filtro normal. Solo hace el filtro más estricto, nunca más
        /// abierto. null = apagado (lo de siempre). En marcha: Servidor.RechazarLlegadasPor.
        /// </summary>
        public IPAddress RechazarLlegadasPor = null;

        internal int PuertoJuegoEfectivo
        {
            get { return PuertoJuego > 0 ? PuertoJuego : PuertoMaestro + 1; }
        }

        internal OpcionesServidor Copiar()
        {
            OpcionesServidor o = (OpcionesServidor)MemberwiseClone();
            // Las listas se copian: cambiar el arreglo de quien llama no debe cambiar el servidor por la espalda.
            if (DireccionesLocalesDeConfianza != null) o.DireccionesLocalesDeConfianza = (IPAddress[])DireccionesLocalesDeConfianza.Clone();
            if (DireccionesPermitidas != null) o.DireccionesPermitidas = (IPAddress[])DireccionesPermitidas.Clone();
            return o;
        }
    }

    /// <summary>
    /// R7: una dirección que el servidor vio hace poco (un rechazo del filtro de direcciones, o una consulta LAN de otro equipo).
    /// El estado guarda como mucho 8 por lista, la más reciente primero.
    /// </summary>
    public sealed class DireccionVista
    {
        /// <summary>Dirección remota.</summary>
        public IPAddress Direccion;
        /// <summary>Dirección local de este PC por la que llegó (null si no se pudo leer).</summary>
        public IPAddress DireccionLocal;
        /// <summary>Solo en consultas: el nombre que mandó quien pregunta, ya limpio (≤ 16 caracteres, sin controles); null si no lo mandó.</summary>
        public string Nombre;
        public long Veces;
        /// <summary>Milisegundos desde la última vez, al sacar el estado.</summary>
        public long HaceMs;

        public override string ToString()
        {
            return Direccion + " por " + DireccionLocal + (Nombre != null ? " ('" + Nombre + "')" : "") + ": " + Veces + " vez/veces, la última hace " + (HaceMs / 1000) + " s";
        }
    }

    /// <summary>Foto del estado del servidor en un instante.</summary>
    public sealed class EstadoServidor
    {
        public bool EnMarcha;
        public int PuertoMaestro;
        public int PuertoJuego;
        public int ConexionesMaestro;
        public int ConexionesJuego;
        public long ConexionesAceptadas;
        public long ConexionesRechazadas;
        public long TramasRecibidas;
        public long TramasEnviadas;
        public long BytesRecibidos;
        public long BytesEnviados;
        public long OperacionesAtendidas;
        public long EventosReenviados;
        public long ErroresProtocolo;
        /// <summary>Conexiones cortadas al aceptarlas porque venían de fuera de las redes permitidas (incluidas en ConexionesRechazadas).</summary>
        public long ConexionesFueraDeRed;
        public long ConsultasAtendidas;
        /// <summary>Red simulada (solo para medir): retardo vigente, probabilidad de parón y parones hechos.</summary>
        public int SimulacionRetardoMs;
        public double SimulacionPerdida;
        public long ParonesSimulados;
        /// <summary>Lo que cuenta para MaximoBytesSalasSinAnfitrion: propiedades y caché de las salas sin nadie de este PC.</summary>
        public long BytesSalasSinAnfitrion;
        /// <summary>R7: últimas direcciones que el filtro de direcciones rechazó (≤ 8, la más reciente primero).</summary>
        public List<DireccionVista> RechazadasPorFiltro = new List<DireccionVista>();
        /// <summary>R7: últimos equipos (no 127.0.0.1) que hicieron la consulta LAN, con su nombre si lo mandaron (≤ 8, la más reciente primero).</summary>
        public List<DireccionVista> ConsultasDeOtros = new List<DireccionVista>();
        public List<EstadoSala> Salas = new List<EstadoSala>();

        public override string ToString()
        {
            int jugadores = 0;
            for (int i = 0; i < Salas.Count; i++) jugadores += Salas[i].Jugadores;
            return string.Format(
                "{0} maestro:{1} juego:{2} | conexiones {3}+{4} (aceptadas {5}, rechazadas {6}, fuera de red {16}) | salas {7}, jugadores {8} | tramas in {9} out {10} | bytes in {11} out {12} | ops {13}, eventos {14}, errores {15}, consultas {17}",
                EnMarcha ? "EN MARCHA" : "PARADO", PuertoMaestro, PuertoJuego, ConexionesMaestro, ConexionesJuego,
                ConexionesAceptadas, ConexionesRechazadas, Salas.Count, jugadores, TramasRecibidas, TramasEnviadas,
                BytesRecibidos, BytesEnviados, OperacionesAtendidas, EventosReenviados, ErroresProtocolo, ConexionesFueraDeRed, ConsultasAtendidas);
        }
    }

    /// <summary>Foto de una sala.</summary>
    public sealed class EstadoSala
    {
        public string Nombre;
        public string Lobby;
        public string VersionApp;
        public int Jugadores;
        public int MaxJugadores;
        public bool Abierta;
        public bool Visible;
        public int Maestro;
        public int[] Actores;
        public int EventosEnCache;
        /// <summary>Bytes de las propiedades de la sala (sin las de sus actores).</summary>
        public long BytesPropiedades;
        /// <summary>Bytes de las propiedades de todos sus actores.</summary>
        public long BytesPropiedadesActores;
        public long BytesEnCache;
        /// <summary>Hay alguien de este PC (127.0.0.1) en la sala: no cuenta para MaximoBytesSalasSinAnfitrion.</summary>
        public bool ConAnfitrion;

        public override string ToString()
        {
            return string.Format("'{0}' lobby '{1}' {2}/{3} {4} {5} maestro {6} actores [{7}] cache {8} ({11} B) props {9} B + actores {10} B{12}",
                Nombre, Lobby, Jugadores, MaxJugadores, Abierta ? "abierta" : "cerrada", Visible ? "visible" : "oculta",
                Maestro, UnirInts(Actores), EventosEnCache, BytesPropiedades, BytesPropiedadesActores, BytesEnCache, ConAnfitrion ? ", con el anfitrión" : "");
        }

        private static string UnirInts(int[] v)
        {
            if (v == null) return "";
            string[] s = new string[v.Length];
            for (int i = 0; i < v.Length; i++) s[i] = v[i].ToString();
            return string.Join(",", s);
        }
    }
}
