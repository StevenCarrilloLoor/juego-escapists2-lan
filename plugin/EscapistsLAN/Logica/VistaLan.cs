// Lo que la interfaz lee del modelo: una foto completa, ya con los textos. La interfaz no guarda estado propio
// (docs\DISENO-PANEL.md): pinta esto y manda órdenes al ModeloLan (Ejecutar, Unirse, CambiarNombre, CopiarDireccion…).
using System.Collections.Generic;

namespace EscapistsLAN.Logica
{
    public enum RolLan { Ninguno, Anfitrion, Invitado }

    public enum EstadoAnfitrion
    {
        /// <summary>Sin partida LAN.</summary>
        Apagada,
        /// <summary>El servidor está en marcha y el modo LAN encendido.</summary>
        Encendida,
        /// <summary>No se pudo abrir el puerto (PuertoQueFallo, Causa).</summary>
        NoSePudo,
    }

    public enum EstadoInvitado
    {
        Inactivo,
        /// <summary>Lo escrito no es una dirección admitida (Causa dice por qué). No se intentó conectar.</summary>
        DireccionNoValida,
        /// <summary>Preguntando a la dirección.</summary>
        Conectando,
        /// <summary>Nadie contesta en esa dirección (Causa distingue «PC sin partida» de «no contesta nada»).</summary>
        NoResponde,
        /// <summary>Contesta otro programa que no es una partida LAN.</summary>
        NoEsPartidaLan,
        /// <summary>Otra versión del juego o del mod (las cuatro versiones en la vista).</summary>
        OtraVersion,
        /// <summary>La partida está llena (JugadoresSala de MaximoSala).</summary>
        Llena,
        /// <summary>Conectado; el anfitrión aún no ha empezado la prisión (o la está cargando). Entra solo cuando empiece.</summary>
        Esperando,
        /// <summary>Hay varias partidas en esa dirección: SalasParaElegir.</summary>
        Eligiendo,
        /// <summary>El juego está entrando y cargando la prisión.</summary>
        Entrando,
        /// <summary>Jugando en la partida LAN.</summary>
        Dentro,
        /// <summary>Se cortó (o no se pudo terminar de entrar): Causa dice qué pasó.</summary>
        SeCorto,
        /// <summary>Canceló con la prisión ya cargando: se sale en cuanto el juego lo permita (sin botones).</summary>
        Saliendo,
        /// <summary>Su PC contesta pero corta (sin partida encendida o sin dejarle entrar): «&lt;dirección&gt; NO TE DEJA ENTRAR».</summary>
        NoLeDejan,
    }

    public enum EstadoJugador { Entrando, Dentro }

    /// <summary>Lo que hace cada botón: la interfaz llama a ModeloLan.Ejecutar(accion).</summary>
    public enum TipoAccion
    {
        Crear,
        ElegirPrision,
        CopiarDireccion,
        CerrarPartida,
        ConfirmarCerrar,
        SeguirJugando,
        BuscarOtraVez,
        ProbarOtraVez,
        UsarOtroPuerto,
        Cancelar,
        CambiarDireccion,
        VolverAlMenu,
        DejarDeEsperar,
        VolverAEntrar,
        SalirAlMenu,
        /// <summary>«Dejarle entrar» en «¿DEJAR ENTRAR A …?»: el servidor le deja pasar desde ya y se guarda.</summary>
        DejarEntrar,
        /// <summary>«No dejarle»: se cierra la pregunta.</summary>
        NoDejarEntrar,
    }

    /// <summary>Qué sabe el anfitrión de quien busca su partida (caja de la columna derecha mientras no hay nadie dentro).</summary>
    public enum QuienLeVe
    {
        /// <summary>Recién encendida: «Aún no ha entrado nadie».</summary>
        NadieAun,
        /// <summary>El juego de un amigo encontró la partida (su consulta llegó): «&lt;NOMBRE&gt; TE ESTÁ ESPERANDO».</summary>
        YaLeVen,
        /// <summary>45 s encendida sin que nadie la encuentre: «AÚN NO TE VE NADIE» con la pista del cortafuegos y la VPN.</summary>
        NadieLeVe,
    }

    public sealed class AccionVista
    {
        public string Texto;
        public TipoAccion Accion;

        public AccionVista(string texto, TipoAccion accion)
        {
            Texto = texto;
            Accion = accion;
        }
    }

    public sealed class JugadorVista
    {
        public string Nombre;
        public EstadoJugador Estado;
        /// <summary>«Dentro» o «Entrando».</summary>
        public string EstadoTexto;
        public bool EsTu;
        public int Actor;
    }

    public sealed class SalaVista
    {
        public string Nombre;
        public string Prision;
        public string NombreAnfitrion;
        public int Jugadores;
        public int Maximo;
    }

    public sealed class AvisoVista
    {
        public string Texto;
        /// <summary>Segundos del reloj del modelo en que ocurrió (la interfaz decide cuánto enseñarlo).</summary>
        public double Cuando;
    }

    public sealed class VistaLan
    {
        /// <summary>Sube con cada cambio: la interfaz puede repintar solo cuando cambia.</summary>
        public long Version;
        public RolLan Rol;
        public bool ModoLanActivo;
        public string VersionMod;

        // --- nombre
        public string Nombre;
        public bool NombreDeSteam;
        /// <summary>El nombre de Steam ya limpio (para «USAR EL DE STEAM»); null si no se pudo leer.</summary>
        public string NombreSteam;
        /// <summary>El juego está en su menú principal (no cargando ni en una prisión): ahí van los diálogos del invitado.</summary>
        public bool EnMenu;

        // --- texto del estado actual (DISENO-PANEL.md, «Estados y sus textos»); Acciones[0] lleva el foco
        public string Titulo;
        public string Texto;
        /// <summary>La causa concreta (por qué no responde, por qué se cortó, qué puerto está ocupado…). null si no hay.</summary>
        public string Causa;
        public List<AccionVista> Acciones = new List<AccionVista>();

        // --- anfitrión
        public EstadoAnfitrion Anfitrion;
        public int Puerto;
        public bool PuertoEsElDeSiempre;
        public int PuertoQueFallo;
        /// <summary>VPN primero; Direcciones[0] es la que se dicta en grande.</summary>
        public List<DireccionLocal> Direcciones = new List<DireccionLocal>();
        public bool SinVpn;
        /// <summary>Ya hay sala (el anfitrión creó la partida en el menú del juego).</summary>
        public bool PartidaCreada;
        public bool EnPrision;
        public bool PidiendoConfirmarCierre;
        /// <summary>Invitados en la sala (dentro o entrando), sin contarte a ti.</summary>
        public int InvitadosDentro;
        /// <summary>Mientras no ha entrado nadie: si ya le ven, si nadie le ve o ninguna de las dos (bloque V).</summary>
        public QuienLeVe Visto;
        /// <summary>Con YaLeVen, el nombre que mandó en su consulta (null si no lo mandó: «ALGUIEN»).</summary>
        public string VistoPor;
        /// <summary>La última dirección que el filtro no dejó entrar y no está permitida: fila «NO SE DEJÓ ENTRAR A …»; null si ninguna.</summary>
        public string Rechazado;
        /// <summary>«¿DEJAR ENTRAR A …?» abierta para esta dirección (null si no); Acciones lleva «No dejarle» · «Dejarle entrar».</summary>
        public string PidiendoPermitir;
        /// <summary>
        /// Segunda ficha del anfitrión: «EN LA PARTIDA · n DE 4» (antes de la prisión con «Aún no ha entrado nadie…»),
        /// o lo que pasa con la prisión: «ELIGE TU PERSONAJE», «ABRIENDO LA PARTIDA…», «NO SE PUDO ABRIR…», «TU PRISIÓN ESTÁ EN LOCAL».
        /// </summary>
        public string PasoTitulo;
        public string PasoTexto;

        // --- invitado
        public EstadoInvitado Invitado;
        /// <summary>La dirección que se intenta o en la que se está, como la vería el anfitrión.</summary>
        public string Direccion;
        /// <summary>La dirección no parece de casa ni de una VPN (rango «de internet»): se avisa bajo el campo, sin impedir.</summary>
        public bool DireccionRara;
        /// <summary>Texto del aviso bajo el campo de la dirección (null si no hay).</summary>
        public string AvisoDireccion;
        public string NombreAnfitrion;
        public bool DifiereJuego, DifiereMod;
        public string VersionJuegoMia, VersionJuegoAnfitrion, VersionModMia, VersionModAnfitrion;
        public int NumeroJugador;
        public int JugadoresSala, MaximoSala;
        public List<SalaVista> SalasParaElegir = new List<SalaVista>();

        // --- partida (anfitrión e invitado)
        public string Prision;
        /// <summary>Quien está en la partida, empezando por ti. La interfaz rellena hasta Maximo con «Libre».</summary>
        public List<JugadorVista> Jugadores = new List<JugadorVista>();
        public int Maximo = 4;
        public List<AvisoVista> Avisos = new List<AvisoVista>();

        // --- común
        public string UltimaDireccion;
        public List<Reciente> Recientes = new List<Reciente>();
        /// <summary>Aviso breve de la última orden («Dirección copiada: …», «Nombre guardado»). null si no hay.</summary>
        public string Mensaje;
    }
}
