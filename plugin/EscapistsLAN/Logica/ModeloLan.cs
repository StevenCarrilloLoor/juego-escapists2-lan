// Máquina de estados del modo LAN, sin Unity (SPEC-PLUGIN.md §1). La interfaz solo lee Vista y manda órdenes; el
// plugin llama a Actualizar(ahora) cada fotograma y entrega las consultas con RecibirConsulta. Todo en el hilo principal.
//
// Anfitrión: Crear abre el servidor y enciende el modo LAN hacia 127.0.0.1; el jugador crea la partida en el menú del
// juego. Invitado: Unirse valida la dirección y pregunta (consulta LAN) SIN tocar el juego; solo cuando la partida está
// lista enciende el modo LAN y entra por el flujo de invitación del juego. Así un «no responde» no cambia nada del juego.
using System;
using System.Collections.Generic;
using System.Net.Sockets;
using ServidorLan;

namespace EscapistsLAN.Logica
{
    public sealed class ModeloLan
    {
        public const string ModoMenu = "SHOW_FRONTEND";
        public const string ModoEnPrision = "IN_LEVEL";
        /// <summary>Nunca «localhost»: resolvería a ::1 y el servidor escucha IPv4 (SERVIDOR.md, «Si algo falla»).</summary>
        public const string IpPropia = "127.0.0.1";
        /// <summary>
        /// Lo que llega por el canal de avisos (InstantaneaJuego.UltimoError) cuando el juego limpia una invitación que el
        /// jugador canceló en su «CONECTANDO» (T17NetInvites.InviteResult.JoinCancelled; Juego\Parches.cs). No es un error.
        /// </summary>
        public const string InvitacionCancelada = "JoinCancelled";
        /// <summary>PrisonConfig.ConfigType.Cooperative: la única que la pausa del juego deja pasar de local a en línea.</summary>
        public const int TipoCooperativa = 0;
        /// <summary>PrisonConfig.ConfigType.Versus: en versus se entra al lobby sin esperar a la prisión.</summary>
        public const int TipoVersus = 1;
        /// <summary>PrisonConfig.ConfigType.Singleplayer: el tutorial y la prueba de una prisión del editor.</summary>
        public const int TipoUnJugador = 2;
        /// <summary>Esperando o eligiendo, cuántas consultas seguidas tienen que fallar para decir «no responde».</summary>
        public const int FallosSeguidosParaNoResponde = 3;
        /// <summary>
        /// Conectando, cuántas consultas sin respuesta seguidas antes de «no responde»: una VPN recién abierta (ZeroTier,
        /// Hamachi abriendo camino) pierde el primer paquete (bloque V del dueño, 27-nov). Un «rechazada» no se repite.
        /// </summary>
        public const int IntentosAlConectar = 3;
        public const double SegundosEntreConsultas = 2.0;
        public const double SegundosEntreConsultasEligiendo = 3.0;
        /// <summary>Si el consultor no contesta en este tiempo, se da por «no responde» (el plazo propio es de 3 s).</summary>
        public const double SegundosMaximoConsulta = 8.0;
        public const double SegundosMaximoEntrando = 150.0;
        /// <summary>Tras pedir pasar la prisión a en línea, cuánto se espera a que haya sala antes de decir que falló.</summary>
        public const double SegundosMaximoSubida = 30.0;
        /// <summary>Tras salir de la sala, cuánto se espera a que llegue el aviso de error antes de darlo por salida voluntaria.</summary>
        public const double SegundosParaDecidirSalida = 1.5;
        public const double SegundosEntreLecturas = 0.25;
        public const double SegundosEntreBusquedasDeRed = 15.0;
        public const double SegundosMensaje = 4.0;
        /// <summary>Encendida este tiempo sin que el juego de nadie la encuentre: «AÚN NO TE VE NADIE» (bloque V).</summary>
        public const double SegundosNadieLeVe = 45.0;
        /// <summary>R1: cada cuánto se vuelve a intentar guardar el puerto con el que encendió si el .cfg estaba bloqueado.</summary>
        public const double SegundosEntreReintentosDePuerto = 1.0;
        /// <summary>Una consulta de otro equipo así de reciente es que alguien está esperando ahora (consulta cada 2 s).</summary>
        public const double SegundosYaLeVen = 10.0;
        public const double SegundosEntreEstadosDelServidor = 1.0;
        public const int MaximoAvisos = 5;

        private readonly ConfiguracionLan config;
        private readonly IServidorEmbebido servidor;
        private readonly IConsultor consultor;
        private readonly IRedLocal red;
        private readonly IJuegoLan juego;
        private readonly IPortapapeles portapapeles;
        private readonly string versionMod;

        private double ahora;
        private long version;
        private VistaLan vista;

        private RolLan rol = RolLan.Ninguno;
        private bool lanActivo;
        private bool apagarLanEnElMenu;

        // anfitrión
        private EstadoAnfitrion estadoA = EstadoAnfitrion.Apagada;
        private int puertoEnMarcha;
        private int puertoQueFallo;
        private string textoFalloA;
        private string causaA;
        // No se pudo encender por el puerto (ocupado por otro programa o reservado por Windows): cambiarlo puede arreglarlo.
        private bool falloDePuerto;
        // F6: el puerto pedido (CambiarPuerto, «Usar otro puerto») que aún no encendió; 0 = el del .cfg. Solo se guarda en la
        // configuración cuando la partida enciende con él: «Cancelar» tras un intento fallido deja el de antes.
        private int puertoPedido;
        // R1: puerto con el que encendió y que aún no se pudo guardar (0 = nada pendiente), y cuándo se vuelve a intentar.
        private int puertoPorGuardar;
        private double proximoGuardadoPuerto;

        /// <summary>
        /// Guarda el puerto pendiente si toca: solo mientras la partida siga encendida con él (si se cerró o cambió, se
        /// deja de intentar) y como mucho una vez por SegundosEntreReintentosDePuerto. Hasta guardarlo no se da por guardado.
        /// </summary>
        private void GuardarPuertoSiToca()
        {
            if (puertoPorGuardar == 0) return;
            if (rol != RolLan.Anfitrion || estadoA != EstadoAnfitrion.Encendida || puertoEnMarcha != puertoPorGuardar)
            {
                puertoPorGuardar = 0;
                return;
            }
            if (ahora < proximoGuardadoPuerto) return;
            proximoGuardadoPuerto = ahora + SegundosEntreReintentosDePuerto;
            try
            {
                config.Puerto = puertoPorGuardar;
                puertoPorGuardar = 0;
            }
            catch (Exception)
            {
                // .cfg bloqueado: se intenta otra vez dentro de un rato.
            }
        }
        private bool pidiendoConfirmar;
        // F5: la pregunta se hizo en la prisión; si el anfitrión sale de ella (fuga, resultados), se anula.
        private bool confirmarEnPrision;
        private List<DireccionLocal> direcciones = new List<DireccionLocal>();
        private double proximaBusqueda = double.MaxValue;
        // La cooperativa se empieza en local y se pasa a en línea desde la pausa (MEDIDO por el coordinador, 27-nov):
        // el modelo lo hace solo, una vez por prisión.
        private bool subidaPedida;
        private bool subidaFallida;
        private double subidaEn;
        // Esta prisión ya tuvo sala: si se queda sin ella, el jugador eligió LOCAL en la pausa (no es un fallo).
        private bool salaTenida;
        // Bloque V: quién encuentra la partida (lo que el servidor apunta) y a quién dejó entrar el jugador a mano.
        private double encendidaDesde;
        private double proximoEstadoServidor = double.MinValue;
        private EstadoServidor estadoServidor;
        private bool alguienLaEncontro;
        private string pidiendoPermitir;

        // invitado
        private EstadoInvitado estadoI = EstadoInvitado.Inactivo;
        private string causaI;
        private DireccionLan destino;
        private string direccionTexto;
        private bool direccionRara;
        private int intentosConectando;
        private int idConsulta;
        private bool consultaPendiente;
        private bool consultaDiagnostico;
        private int fallosSeguidos;
        private double consultaPedidaEn;
        private double proximaConsulta = double.MaxValue;
        private InfoAnfitrion info;
        private SalaConsultada sala;
        private string salaElegida;
        private double entrandoDesde;
        private double saliendoDesde;
        // Causa que se enseña al terminar de salir (null = salió porque quiso: inicio).
        private string causaAlSalir;
        private double fueraDesde = -1;
        private string versionJuegoMia;
        private bool difiereJuego, difiereMod;
        private string vJuegoAnfitrion, vModAnfitrion;
        private string prisionInvitado;
        private int numeroJugador;

        // juego
        private InstantaneaJuego foto = new InstantaneaJuego();
        private double proximaLectura = double.MinValue;
        private string ultimoError;
        private double ultimoErrorEn = double.MinValue;
        private readonly List<JugadorVista> jugadores = new List<JugadorVista>();
        private readonly Dictionary<int, string> remotosDentro = new Dictionary<int, string>();
        private readonly List<AvisoVista> avisos = new List<AvisoVista>();
        private string mensaje;
        private double mensajeHasta;

        public ModeloLan(ConfiguracionLan config, IServidorEmbebido servidor, IConsultor consultor, IRedLocal red, IJuegoLan juego,
                         IPortapapeles portapapeles, string versionMod)
        {
            this.config = config;
            this.servidor = servidor;
            this.consultor = consultor;
            this.red = red;
            this.juego = juego;
            this.portapapeles = portapapeles;
            this.versionMod = versionMod;
            Reconstruir();
        }

        public VistaLan Vista { get { return vista; } }

        /// <summary>
        /// Pasar sola a en línea la prisión local del anfitrión (por defecto sí). false = el jugador lo hace a mano en la
        /// pausa (MODO → PRIVADA); lo usa el laboratorio para medir ese camino.
        /// </summary>
        public bool SubidaAutomatica = true;

        /// <summary>Modo LAN encendido (lo que miran los parches del juego a través del adaptador).</summary>
        public bool ModoLanActivo { get { return lanActivo; } }

        // ================================================================== nombre e identidad

        public string NombreEfectivo
        {
            get
            {
                string n = config.Nombre;
                if (n != null) return n;
                string m;
                string steam = null;
                try { steam = Nombres.Limpiar(juego.NombreSteam(), out m); }
                catch (Exception) { }
                return steam ?? "Jugador";
            }
        }

        /// <summary>Guarda el nombre de la partida LAN. Devuelve null si se guardó, o el motivo si no vale.</summary>
        public string CambiarNombre(string texto)
        {
            string motivo;
            string n = Nombres.Limpiar(texto, out motivo);
            if (n == null)
            {
                Avisar(motivo);
                Reconstruir();
                return motivo;
            }
            config.Nombre = n;
            if (lanActivo) juego.CambiarIdentidad(n, config.Id);
            if (servidor.EnMarcha) servidor.CambiarNombre(n);
            Avisar(Textos.NombreGuardado);
            Reconstruir();
            return null;
        }

        /// <summary>Vuelve al nombre de Steam («USAR EL DE STEAM» en la pantalla del nombre).</summary>
        public void UsarNombreDeSteam()
        {
            config.Nombre = null;
            string n = NombreEfectivo;
            if (lanActivo) juego.CambiarIdentidad(n, config.Id);
            if (servidor.EnMarcha) servidor.CambiarNombre(n);
            Avisar(Textos.NombreGuardado);
            Reconstruir();
        }

        /// <summary>El nombre de Steam ya limpio para la partida; null si no se puede leer.</summary>
        private string NombreDeSteamLimpio()
        {
            string m;
            try { return Nombres.Limpiar(juego.NombreSteam(), out m); }
            catch (Exception) { return null; }
        }

        private void EncenderLan(string ip, int puerto)
        {
            juego.ActivarLan(ip, puerto, NombreEfectivo, config.Id);
            lanActivo = true;
            apagarLanEnElMenu = false;
        }

        private void ApagarLan()
        {
            if (lanActivo) juego.DesactivarLan();
            lanActivo = false;
            apagarLanEnElMenu = false;
        }

        /// <summary>
        /// Sin sala ni conexión y quieto en el menú o en la prisión (p. ej. el invitado que eligió «Seguir sin conexión»
        /// cuando se fue el anfitrión, MEDIDO 27-nov): ahí se puede apagar el modo LAN sin pillar al juego a media carga.
        /// </summary>
        private bool JuegoQuietoSinRed
        {
            get { return !foto.EnSala && !foto.Conectado && (foto.Modo == ModoMenu || foto.Modo == ModoEnPrision); }
        }

        /// <summary>Apaga el modo LAN ya o, si el juego aún está en una sala o cargando, en cuanto quede quieto sin red.</summary>
        private void ApagarLanCuandoSePueda()
        {
            if (!lanActivo) return;
            if (JuegoQuietoSinRed) ApagarLan();
            else apagarLanEnElMenu = true;
        }

        // ================================================================== órdenes de los botones

        public void Ejecutar(TipoAccion a)
        {
            switch (a)
            {
                case TipoAccion.Crear:
                    Crear();
                    break;
                case TipoAccion.ElegirPrision:
                    break; // lo hace el jugador en el menú del juego (JUGAR → prisión → NUEVA PARTIDA)
                case TipoAccion.CopiarDireccion:
                    CopiarDireccion(null);
                    break;
                case TipoAccion.CerrarPartida:
                    CerrarPartida(false);
                    break;
                case TipoAccion.ConfirmarCerrar:
                    CerrarPartida(true);
                    break;
                case TipoAccion.SeguirJugando:
                    pidiendoConfirmar = false;
                    Reconstruir();
                    break;
                case TipoAccion.BuscarOtraVez:
                    BuscarDirecciones();
                    Reconstruir();
                    break;
                case TipoAccion.ProbarOtraVez:
                    if (rol == RolLan.Anfitrion) Crear();
                    else Unirse(direccionTexto);
                    break;
                case TipoAccion.UsarOtroPuerto:
                    UsarOtroPuerto();
                    break;
                case TipoAccion.VolverAEntrar:
                    // F3: la declaran la ficha del inicio (la última partida en la que se entró: lo mismo que su delegado,
                    // UnirseUltima) y «SE CORTÓ LA CONEXIÓN» (la partida que se cortó).
                    if (rol == RolLan.Invitado && estadoI == EstadoInvitado.SeCorto) Unirse(direccionTexto);
                    else UnirseUltima();
                    break;
                case TipoAccion.DejarEntrar:
                    DejarEntrar(true);
                    break;
                case TipoAccion.NoDejarEntrar:
                    DejarEntrar(false);
                    break;
                default: // Cancelar, CambiarDireccion, VolverAlMenu, DejarDeEsperar, SalirAlMenu
                    Cancelar();
                    break;
            }
        }

        // ================================================================== anfitrión

        public void Crear()
        {
            if (rol == RolLan.Anfitrion && estadoA == EstadoAnfitrion.Encendida)
            {
                if (subidaFallida)
                {
                    // «Probar otra vez» tras no poder abrir la prisión: se vuelve a intentar.
                    subidaPedida = false;
                    subidaFallida = false;
                }
                Reconstruir();
                return;
            }
            if (rol == RolLan.Invitado && EnLaPartidaDeOtro)
            {
                Avisar(Textos.SalAntesDeLaPartida);
                Reconstruir();
                return;
            }
            OlvidarInvitado();
            subidaPedida = false;
            subidaFallida = false;
            salaTenida = false;
            int p = PuertoParaCrear;
            rol = RolLan.Anfitrion;
            pidiendoConfirmar = false;
            try
            {
                servidor.Arrancar(p, juego.VersionJuego(), versionMod, NombreEfectivo);
            }
            catch (SocketException e)
            {
                estadoA = EstadoAnfitrion.NoSePudo;
                puertoQueFallo = p;
                falloDePuerto = e.SocketErrorCode == SocketError.AddressAlreadyInUse || e.SocketErrorCode == SocketError.AccessDenied;
                if (e.SocketErrorCode == SocketError.AddressAlreadyInUse) textoFalloA = Textos.PuertoOcupado(p);
                else if (e.SocketErrorCode == SocketError.AccessDenied) textoFalloA = Textos.PuertoReservado(p);
                else textoFalloA = Textos.NoSePudoAbrir(p, e.SocketErrorCode.ToString());
                causaA = "La partida usa los puertos " + p + " y " + (p + 1) + "; uno de los dos no se pudo abrir (" + e.SocketErrorCode + ").";
                Reconstruir();
                return;
            }
            catch (Exception e)
            {
                estadoA = EstadoAnfitrion.NoSePudo;
                puertoQueFallo = p;
                falloDePuerto = false;
                textoFalloA = Textos.NoSePudoAbrir(p, e.Message);
                causaA = e.GetType().Name + ": " + e.Message;
                Reconstruir();
                return;
            }
            estadoA = EstadoAnfitrion.Encendida;
            puertoEnMarcha = p;
            if (puertoPedido > 0)
            {
                // F6: encendió con el puerto pedido: ahora sí se guarda. Sin poder fallar: el .cfg de BepInEx puede estar
                // bloqueado un momento (P33) y la partida ya está en marcha. R1: si no se pudo, se reintenta mientras siga
                // encendida con él (GuardarPuertoSiToca); si no, la próxima partida volvía al de antes sin avisar.
                puertoPedido = 0;
                puertoPorGuardar = p;
                proximoGuardadoPuerto = double.MinValue;
                GuardarPuertoSiToca();
            }
            textoFalloA = null;
            causaA = null;
            encendidaDesde = ahora;
            alguienLaEncontro = false;
            estadoServidor = null;
            proximoEstadoServidor = double.MinValue;
            pidiendoPermitir = null;
            try { servidor.FijarPermitidas(config.Permitidas()); }
            catch (Exception) { }
            EncenderLan(IpPropia, p);
            BuscarDirecciones();
            Reconstruir();
        }

        /// <summary>
        /// «LAN» elegido en el selector de MODO de la pausa (lámina ModoLan.dc.html): enciende la partida LAN si no lo
        /// está y la prisión se abre sola en cuanto se juega; si ya lo estaba pero se volvió a LOCAL, se abre otra vez.
        /// El invitado no lo ve (la pausa del invitado no deja cambiar el modo, PauseMenu.cs:484-487).
        /// </summary>
        public void ElegirLanEnLaPausa()
        {
            if (rol == RolLan.Invitado) return;
            if (rol == RolLan.Anfitrion && estadoA == EstadoAnfitrion.Encendida)
            {
                if (!foto.EnSala)
                {
                    salaTenida = false;
                    subidaPedida = false;
                    subidaFallida = false;
                }
                Reconstruir();
                return;
            }
            Crear();
        }

        /// <summary>La fila «NO SE DEJÓ ENTRAR A …» pulsada: se pregunta «¿DEJAR ENTRAR A …?».</summary>
        public void PedirDejarEntrar(string ip)
        {
            if (rol != RolLan.Anfitrion || estadoA != EstadoAnfitrion.Encendida || string.IsNullOrEmpty(ip)) return;
            pidiendoPermitir = ip;
            Reconstruir();
        }

        /// <summary>«Dejarle entrar»: el servidor le deja pasar desde ya y se guarda para las próximas partidas.</summary>
        private void DejarEntrar(bool si)
        {
            string ip = pidiendoPermitir;
            pidiendoPermitir = null;
            if (si && ip != null)
            {
                try { config.Permitir(ip); }
                catch (Exception) { }
                try { servidor.FijarPermitidas(config.Permitidas()); }
                catch (Exception) { }
            }
            Reconstruir();
        }

        /// <summary>Las direcciones de este PC en adaptadores de VPN: lo que llega por ellas entra, tenga el rango que tenga.</summary>
        private void PasarLocalesDeConfianza()
        {
            if (!servidor.EnMarcha) return;
            List<string> l = new List<string>();
            foreach (DireccionLocal d in direcciones) if (d.EsVpn) l.Add(d.Ip);
            try { servidor.FijarLocalesDeConfianza(l); }
            catch (Exception) { }
        }

        /// <summary>
        /// Cierra la partida LAN. Con invitados dentro, la primera vez solo pide confirmación. «Cerrar la partida LAN es
        /// volver a LOCAL» (DISENO-PANEL.md): en la prisión, el anfitrión sigue en ella, en local; los invitados se cortan.
        /// </summary>
        public void CerrarPartida(bool confirmado)
        {
            if (rol != RolLan.Anfitrion)
            {
                Reconstruir();
                return;
            }
            if (estadoA == EstadoAnfitrion.Encendida && !confirmado && ContarInvitados() > 0)
            {
                pidiendoConfirmar = true;
                confirmarEnPrision = foto.Modo == ModoEnPrision;
                Reconstruir();
                return;
            }
            pidiendoConfirmar = false;
            puertoPedido = 0; // F6: desde «no se pudo encender», el pedido no se guarda
            // Una versus en línea no se puede pasar a LOCAL (la pausa lo desactiva, PauseMenu.cs:480-483): se sale.
            if (foto.EnSala && foto.Modo == ModoEnPrision && foto.TipoPartida != TipoVersus) juego.VolverALocal();
            else if (foto.EnSala) juego.SalirDeLaPartida(); // sala en el menú, a media carga o versus
            else if (subidaPedida)
            {
                // «ABRIENDO LA PARTIDA…» (también tras el tope del modelo: el juego sigue intentándolo): se anula antes de
                // parar el servidor, o el juego enseñaría su aviso de conexión fallida en la prisión.
                try { juego.CancelarSubida(); }
                catch (Exception) { }
            }
            try { servidor.Detener(); }
            catch (Exception) { }
            estadoA = EstadoAnfitrion.Apagada;
            rol = RolLan.Ninguno;
            direcciones = new List<DireccionLocal>();
            proximaBusqueda = double.MaxValue;
            ApagarLanCuandoSePueda();
            Reconstruir();
        }

        public void CambiarPuerto(int puerto)
        {
            if (!ConfiguracionLan.PuertoValido(puerto))
            {
                Avisar(Textos.PuertoDelAnfitrionNoValido);
                Reconstruir();
                return;
            }
            // F6: se usará al crear, pero no se guarda en el .cfg hasta que la partida encienda con él.
            if (estadoA != EstadoAnfitrion.Encendida) puertoPedido = puerto;
            Reconstruir();
        }

        /// <summary>El puerto con el que se creará la partida: el pedido si lo hay; si no, el del .cfg.</summary>
        private int PuertoParaCrear
        {
            get { return puertoPedido > 0 ? puertoPedido : config.Puerto; }
        }

        private void UsarOtroPuerto()
        {
            int p = (puertoQueFallo > 0 ? puertoQueFallo : PuertoParaCrear) + 2;
            if (!ConfiguracionLan.PuertoValido(p)) p = Direcciones.PuertoPorDefecto + 2;
            CambiarPuerto(p);
            Crear();
        }

        public void BuscarDirecciones()
        {
            List<InterfazLocal> l = null;
            try { l = red.Interfaces(); }
            catch (Exception) { }
            direcciones = Direcciones.DelAnfitrion(l, puertoEnMarcha > 0 ? puertoEnMarcha : PuertoParaCrear);
            proximaBusqueda = ahora + SegundosEntreBusquedasDeRed;
            PasarLocalesDeConfianza();
        }

        /// <summary>Copia una dirección (null = la principal, la que se dicta en grande).</summary>
        public bool CopiarDireccion(string texto)
        {
            if (string.IsNullOrEmpty(texto)) texto = direcciones.Count > 0 ? direcciones[0].Texto : null;
            if (string.IsNullOrEmpty(texto))
            {
                Avisar(Textos.SinDireccionQueCopiar);
                Reconstruir();
                return false;
            }
            bool ok = false;
            try { ok = portapapeles.Copiar(texto); }
            catch (Exception) { }
            Avisar(ok ? Textos.DireccionCopiada + texto : Textos.NoSePudoCopiar);
            Reconstruir();
            return ok;
        }

        // ================================================================== invitado

        /// <summary>
        /// «VOLVER A ENTRAR»: la última partida en la que se ENTRÓ (Recientes[0], la que enseña la ficha). UltimaDireccion se
        /// escribe en cada Unirse, también con una dirección que no contestó: solo vale si aún no se entró en ninguna (C4).
        /// </summary>
        public void UnirseUltima()
        {
            List<Reciente> r = null;
            try { r = config.Recientes(); }
            catch (Exception) { }
            string dir = r != null && r.Count > 0 ? r[0].Direccion : config.UltimaDireccion;
            Unirse(dir ?? string.Empty);
        }

        public void Unirse(string texto)
        {
            if (rol == RolLan.Anfitrion && estadoA == EstadoAnfitrion.Encendida)
            {
                Avisar(Textos.CierraAntesTuPartida);
                Reconstruir();
                return;
            }
            if (rol == RolLan.Invitado && EnLaPartidaDeOtro)
            {
                Avisar(Textos.SalAntesDeLaPartida);
                Reconstruir();
                return;
            }
            OlvidarInvitado();
            if (rol == RolLan.Anfitrion) estadoA = EstadoAnfitrion.Apagada;
            puertoPedido = 0; // F6: un puerto pedido que no llegó a encender no se queda para la próxima
            rol = RolLan.Invitado;
            direccionTexto = (texto ?? string.Empty).Trim();
            string motivo;
            DireccionLan d = Direcciones.Leer(direccionTexto, Direcciones.PuertoPorDefecto, out motivo);
            if (d == null)
            {
                estadoI = EstadoInvitado.DireccionNoValida;
                causaI = motivo;
                Reconstruir();
                return;
            }
            destino = d;
            direccionTexto = d.Texto;
            direccionRara = d.Rara;
            intentosConectando = 1;
            config.UltimaDireccion = d.Texto;
            try { versionJuegoMia = juego.VersionJuego(); }
            catch (Exception) { versionJuegoMia = null; }
            estadoI = EstadoInvitado.Conectando;
            PedirConsulta(false);
            Reconstruir();
        }

        public void Elegir(string nombreSala)
        {
            if (estadoI != EstadoInvitado.Eligiendo || info == null) return;
            salaElegida = nombreSala;
            Evaluar(info);
            Reconstruir();
        }

        /// <summary>Deja de esperar, cancela la entrada o sale de la partida; vuelve al inicio.</summary>
        public void Cancelar()
        {
            pidiendoConfirmar = false;
            if (rol == RolLan.Anfitrion)
            {
                if (estadoA != EstadoAnfitrion.Encendida)
                {
                    estadoA = EstadoAnfitrion.Apagada;
                    rol = RolLan.Ninguno;
                    puertoPedido = 0; // F6: «Cancelar» tras no poder encender deja el puerto como antes de CREAR
                }
            }
            else if (rol == RolLan.Invitado)
            {
                if (estadoI == EstadoInvitado.Saliendo)
                {
                    Reconstruir(); // ya está saliendo
                    return;
                }
                if (estadoI == EstadoInvitado.Entrando || estadoI == EstadoInvitado.Dentro)
                {
                    bool salio = false;
                    try { salio = juego.SalirDeLaPartida(); }
                    catch (Exception) { }
                    if (!salio)
                    {
                        EmpezarASalir(null);
                        Reconstruir();
                        return;
                    }
                }
                OlvidarInvitado();
                rol = RolLan.Ninguno;
                ApagarLanCuandoSePueda();
            }
            Reconstruir();
        }

        /// <summary>Entrando, dentro o saliendo de la partida de otro: no se puede crear ni unirse a otra.</summary>
        private bool EnLaPartidaDeOtro
        {
            get { return estadoI == EstadoInvitado.Entrando || estadoI == EstadoInvitado.Dentro || estadoI == EstadoInvitado.Saliendo; }
        }

        /// <summary>
        /// El juego está cargando (o cerrando) un nivel y no se puede salir ahora: se pedirá en cada lectura hasta que
        /// acepte o vuelva solo al menú. Mientras, ni se pasa a «Dentro» ni se apaga el modo LAN.
        /// </summary>
        private void EmpezarASalir(string causa)
        {
            idConsulta++;
            consultaPendiente = false;
            consultaDiagnostico = false;
            proximaConsulta = double.MaxValue;
            estadoI = EstadoInvitado.Saliendo;
            saliendoDesde = ahora;
            causaAlSalir = causa;
            causaI = null;
        }

        /// <summary>Saliendo: en el menú ya está fuera; si no, se pide otra vez. Con el tope de la entrada, se rinde.</summary>
        private void SeguirSaliendo()
        {
            bool fuera = foto.Modo == ModoMenu && !foto.EnSala;
            if (!fuera)
            {
                try { fuera = juego.SalirDeLaPartida(); }
                catch (Exception) { }
            }
            if (fuera)
            {
                string causa = causaAlSalir;
                OlvidarInvitado();
                if (causa == null)
                {
                    rol = RolLan.Ninguno;
                }
                else
                {
                    estadoI = EstadoInvitado.SeCorto;
                    causaI = causa;
                }
                ApagarLanCuandoSePueda();
            }
            else if (ahora - saliendoDesde > SegundosMaximoEntrando)
            {
                estadoI = EstadoInvitado.SeCorto;
                causaI = Textos.CausaCorteTardo;
                ApagarLanCuandoSePueda();
            }
        }

        private void OlvidarInvitado()
        {
            idConsulta++;
            consultaPendiente = false;
            consultaDiagnostico = false;
            fallosSeguidos = 0;
            proximaConsulta = double.MaxValue;
            estadoI = EstadoInvitado.Inactivo;
            causaI = null;
            info = null;
            sala = null;
            salaElegida = null;
            destino = null;
            difiereJuego = difiereMod = false;
            vJuegoAnfitrion = vModAnfitrion = null;
            prisionInvitado = null;
            numeroJugador = 0;
            fueraDesde = -1;
            causaAlSalir = null;
            direccionRara = false;
            intentosConectando = 0;
        }

        private void PedirConsulta(bool diagnostico)
        {
            if (destino == null) return;
            idConsulta++;
            consultaPendiente = true;
            consultaDiagnostico = diagnostico;
            consultaPedidaEn = ahora;
            proximaConsulta = double.MaxValue;
            // Con el nombre LAN: el anfitrión ve quién le busca («<nombre> te está esperando», bloque V).
            consultor.Pedir(idConsulta, destino.Ip, destino.Puerto, NombreEfectivo);
        }

        /// <summary>Resultado de una consulta pedida con IConsultor.Pedir. Las de un id viejo (canceladas) se ignoran.</summary>
        public void RecibirConsulta(int id, RespuestaConsulta r)
        {
            if (id != idConsulta || !consultaPendiente || r == null) return;
            consultaPendiente = false;
            LimpiarLoDeFuera(r.Info);
            if (consultaDiagnostico)
            {
                consultaDiagnostico = false;
                if (estadoI == EstadoInvitado.SeCorto)
                {
                    bool sigue = r.Resultado == ResultadoConsulta.Ok && r.Info != null && r.Info.Salas.Count > 0;
                    causaI = (causaI == null ? "" : causaI + " ") + (sigue ? Textos.CausaCorteSigue : Textos.CausaCorteAnfitrionCerro);
                }
                Reconstruir();
                return;
            }
            if (estadoI != EstadoInvitado.Conectando && estadoI != EstadoInvitado.Esperando && estadoI != EstadoInvitado.Eligiendo) return;
            if (estadoI == EstadoInvitado.Conectando && r.Resultado == ResultadoConsulta.SinRespuesta && intentosConectando < IntentosAlConectar)
            {
                // Sin respuesta al llamar: otra vez enseguida, sin cambiar de pantalla (la VPN puede estar abriendo camino).
                intentosConectando++;
                PedirConsulta(false);
                Reconstruir();
                return;
            }
            // Tras una respuesta buena, un «no es partida LAN» suelto es casi siempre un corte a media consulta (el
            // anfitrión cerró con una en vuelo, o la cerró sin un byte mientras se detenía: F1/F2), no otra versión: también
            // cuenta como fallo.
            bool fallo = r.Resultado == ResultadoConsulta.Rechazada || r.Resultado == ResultadoConsulta.SinRespuesta
                         || (r.Resultado == ResultadoConsulta.NoEsPartidaLan && estadoI != EstadoInvitado.Conectando);
            if (!fallo) fallosSeguidos = 0;
            else if (estadoI != EstadoInvitado.Conectando && ++fallosSeguidos < FallosSeguidosParaNoResponde)
            {
                // Ya contestó antes: un fallo suelto (un paquete perdido por la VPN, el anfitrión cargando) no echa.
                proximaConsulta = ahora + (estadoI == EstadoInvitado.Eligiendo ? SegundosEntreConsultasEligiendo : SegundosEntreConsultas);
                Reconstruir();
                return;
            }
            switch (r.Resultado)
            {
                case ResultadoConsulta.Ok:
                    Evaluar(r.Info);
                    break;
                case ResultadoConsulta.Rechazada:
                    // Su PC contesta y corta: es una respuesta, no un intento perdido (bloque V: «No le dejan»).
                    estadoI = EstadoInvitado.NoLeDejan;
                    causaI = Textos.CausaRechazada;
                    break;
                case ResultadoConsulta.SinRespuesta:
                    estadoI = EstadoInvitado.NoResponde;
                    causaI = Textos.CausaSinRespuesta;
                    break;
                case ResultadoConsulta.NoEsPartidaLan:
                    // F7: la escucha de juego de un ServidorLan (el puerto + 1) también habla Photon, pero no es otra versión:
                    // es el puerto equivocado («… comprueba la dirección y el puerto»).
                    if (r.RespondioPhoton && !r.EscuchaDeJuego)
                    {
                        estadoI = EstadoInvitado.OtraVersion;
                        difiereMod = true;
                        vModAnfitrion = Textos.VersionDesconocida;
                    }
                    else
                    {
                        estadoI = EstadoInvitado.NoEsPartidaLan;
                    }
                    causaI = null;
                    break;
                default:
                    // DireccionNoValida del consultor: algo que Direcciones.Leer ya habría rechazado (0/8, multidifusión).
                    // Una de rango «de internet» ya no es un motivo (bloque V; hace falta que ConsultaLan la deje salir).
                    estadoI = EstadoInvitado.DireccionNoValida;
                    causaI = Textos.DireccionMalEscrita;
                    break;
            }
            Reconstruir();
        }

        /// <summary>
        /// C2: los nombres que manda quien contesta (el del anfitrión y el de cada sala, propiedad C5) acaban en los diálogos
        /// del juego, que leen «&lt;» y «[» como marcas, y en el .cfg: se limpian nada más llegar (TextoSeguro). F8: las
        /// versiones (del mod, del juego y la VersionApp de cada sala) van a «TENÉIS VERSIONES DISTINTAS…» y a su clave, que
        /// se rehace en cada fotograma: limpias y con tope. F9: la clave de la prisión (propiedad «12») va a la tabla de
        /// textos del juego, que guarda para siempre las que no conoce: solo si tiene la forma de una del juego.
        /// </summary>
        private static void LimpiarLoDeFuera(InfoAnfitrion i)
        {
            if (i == null) return;
            i.NombreAnfitrion = TextoSeguro.Limpiar(i.NombreAnfitrion);
            i.VersionMod = TextoSeguro.Version(i.VersionMod);
            i.VersionJuego = TextoSeguro.Version(i.VersionJuego);
            if (i.Salas == null) return;
            foreach (SalaConsultada s in i.Salas)
            {
                if (s == null) continue;
                s.NombreAnfitrionSala = TextoSeguro.Limpiar(s.NombreAnfitrionSala);
                s.VersionApp = TextoSeguro.Version(s.VersionApp);
                // F9: lo que no es una clave del juego (el título libre de una prisión del editor) se queda como título limpio,
                // aparte: si no, un título recortado podría tomar la forma de una clave y acabar en la tabla de textos.
                if (!TextoSeguro.EsClaveDePrision(s.ClavePrision))
                {
                    s.TituloPrision = TextoSeguro.TituloDePrision(s.ClavePrision);
                    s.ClavePrision = null;
                }
            }
        }

        private static string SinSufijoDePun(string versionApp)
        {
            if (string.IsNullOrEmpty(versionApp)) return versionApp;
            int i = versionApp.LastIndexOf('_');
            return i > 0 ? versionApp.Substring(0, i) : versionApp;
        }

        /// <summary>F8: la versión propia del juego pasada por el mismo limpiador que las de fuera, para compararlas.</summary>
        private string VersionJuegoMiaComparable
        {
            get { return TextoSeguro.Version(versionJuegoMia); }
        }

        private bool VersionCompatible(string versionApp)
        {
            if (string.IsNullOrEmpty(versionApp) || string.IsNullOrEmpty(versionJuegoMia)) return true;
            string mia = VersionJuegoMiaComparable;
            return versionApp == mia || SinSufijoDePun(versionApp) == mia;
        }

        private string PrisionDe(SalaConsultada s)
        {
            if (s == null) return null;
            // F9: solo una clave del juego pasa por su tabla de textos; una prisión del editor se enseña con su título limpio.
            if (!TextoSeguro.EsClaveDePrision(s.ClavePrision)) return s.TituloPrision ?? TextoSeguro.TituloDePrision(s.ClavePrision);
            try { return juego.TraducirPrision(s.ClavePrision); }
            catch (Exception) { return null; }
        }

        private string NombreModoDe(int modo)
        {
            if (modo < 0) return null;
            try { return juego.NombreModo(modo); }
            catch (Exception) { return null; }
        }

        private void Evaluar(InfoAnfitrion i)
        {
            info = i;
            vJuegoAnfitrion = i.VersionJuego;
            vModAnfitrion = i.VersionMod;
            // F8: las de fuera llegan limpias (LimpiarLoDeFuera); las propias se limpian igual para comparar.
            difiereMod = !string.IsNullOrEmpty(i.VersionMod) && i.VersionMod != TextoSeguro.Version(versionMod);
            difiereJuego = !string.IsNullOrEmpty(i.VersionJuego) && !string.IsNullOrEmpty(versionJuegoMia) && i.VersionJuego != VersionJuegoMiaComparable;
            List<SalaConsultada> mias = new List<SalaConsultada>();
            List<SalaConsultada> otras = new List<SalaConsultada>();
            foreach (SalaConsultada s in i.Salas)
            {
                if (VersionCompatible(s.VersionApp)) mias.Add(s);
                else otras.Add(s);
            }
            if (!difiereJuego && !difiereMod && mias.Count == 0 && otras.Count > 0)
            {
                difiereJuego = true;
                vJuegoAnfitrion = SinSufijoDePun(otras[0].VersionApp);
            }
            if (difiereJuego || difiereMod)
            {
                estadoI = EstadoInvitado.OtraVersion;
                return;
            }
            if (mias.Count == 0)
            {
                sala = null;
                prisionInvitado = null;
                estadoI = EstadoInvitado.Esperando;
                proximaConsulta = ahora + SegundosEntreConsultas;
                return;
            }
            SalaConsultada elegida = null;
            if (mias.Count == 1) elegida = mias[0];
            else if (salaElegida != null)
            {
                foreach (SalaConsultada s in mias) if (s.Nombre == salaElegida) elegida = s;
            }
            if (elegida == null)
            {
                estadoI = EstadoInvitado.Eligiendo;
                proximaConsulta = ahora + SegundosEntreConsultasEligiendo;
                return;
            }
            sala = elegida;
            prisionInvitado = PrisionDe(elegida);
            if (elegida.Llena || !elegida.Abierta)
            {
                estadoI = EstadoInvitado.Llena;
                return;
            }
            bool lista = elegida.TipoPartida == TipoVersus || NombreModoDe(elegida.EstadoJuego) == ModoEnPrision;
            if (!lista)
            {
                estadoI = EstadoInvitado.Esperando;
                proximaConsulta = ahora + SegundosEntreConsultas;
                return;
            }
            Entrar(elegida);
        }

        private void Entrar(SalaConsultada s)
        {
            // Un aviso que el juego enseñó antes de entrar (otra partida, la nube) no puede cortar esta: ni el ya leído
            // ni el que el juego dio desde la última lectura y aún no se ha leído (segunda revisión, P7).
            ultimoError = null;
            ultimoErrorEn = double.MinValue;
            try { juego.DescartarAviso(); }
            catch (Exception) { }
            EncenderLan(destino.Ip, destino.Puerto);
            bool ok = false;
            try { ok = juego.Unirse(s.Nombre); }
            catch (Exception) { }
            numeroJugador = s.Jugadores + 1;
            if (!ok)
            {
                estadoI = EstadoInvitado.SeCorto;
                causaI = Textos.CausaCorteNoEntro;
                ApagarLanCuandoSePueda();
            }
            else
            {
                estadoI = EstadoInvitado.Entrando;
                entrandoDesde = ahora;
                fueraDesde = -1;
            }
            // Lo último y sin poder fallar: el .cfg de BepInEx se guarda en el acto y puede estar bloqueado un momento; si
            // eso cortara aquí, el juego ya estaría entrando con el modelo sin enterarse (segunda revisión, P6).
            try { config.Recordar(destino.Texto, NombreAnfitrionDe(info, s), prisionInvitado); }
            catch (Exception) { }
        }

        private static string NombreAnfitrionDe(InfoAnfitrion i, SalaConsultada s)
        {
            if (i != null && !string.IsNullOrEmpty(i.NombreAnfitrion)) return i.NombreAnfitrion;
            return s != null ? s.NombreAnfitrionSala : null;
        }

        private static string CausaDe(string error)
        {
            switch (error)
            {
                case "DisconnectedDuringLoad": return Textos.CausaCorteCargando;
                case "InviteFailedToConnect":
                case "InviteJoinFailed":
                case "InviteFailedToGoOnline":
                case "OnFailedToConnectToPhoton": return Textos.CausaCorteNoEntro;
                case "Kicked": return Textos.CausaCorteEchado;
                default: return Textos.CausaCorteConexion;
            }
        }

        private void Corte(string error, string causa)
        {
            if (error == "InviteRoomFull")
            {
                estadoI = EstadoInvitado.Llena;
                causaI = null;
            }
            else
            {
                estadoI = EstadoInvitado.SeCorto;
                causaI = causa ?? CausaDe(error);
                PedirConsulta(true);
            }
            remotosDentro.Clear();
            ApagarLanCuandoSePueda();
        }

        // ================================================================== cada fotograma

        public void Actualizar(double t)
        {
            ahora = t;
            bool cambio = false;
            if (t >= proximaLectura)
            {
                proximaLectura = t + SegundosEntreLecturas;
                InstantaneaJuego f = null;
                try { f = juego.Leer(); }
                catch (Exception) { }
                foto = f ?? new InstantaneaJuego();
                Procesar();
                cambio = true;
            }
            if (consultaPendiente && t - consultaPedidaEn > SegundosMaximoConsulta)
            {
                RespuestaConsulta r = new RespuestaConsulta();
                r.Resultado = ResultadoConsulta.SinRespuesta;
                r.Detalle = "la consulta no volvió en " + SegundosMaximoConsulta + " s";
                RecibirConsulta(idConsulta, r);
                cambio = true;
            }
            if (!consultaPendiente && t >= proximaConsulta && (estadoI == EstadoInvitado.Esperando || estadoI == EstadoInvitado.Eligiendo))
            {
                PedirConsulta(false);
                cambio = true;
            }
            // Recorrer los adaptadores de red se hace en el hilo del juego: en la prisión, solo si lo pide el jugador.
            if (rol == RolLan.Anfitrion && estadoA == EstadoAnfitrion.Encendida && t >= proximaBusqueda && foto.Modo != ModoEnPrision)
            {
                BuscarDirecciones();
                cambio = true;
            }
            if (mensaje != null && t > mensajeHasta)
            {
                mensaje = null;
                cambio = true;
            }
            if (cambio) Reconstruir();
        }

        private void Procesar()
        {
            GuardarPuertoSiToca();
            if (foto.UltimoError != null)
            {
                ultimoError = foto.UltimoError;
                ultimoErrorEn = ahora;
            }
            ActualizarJugadores();
            // F5: «¿CERRAR LA PARTIDA LAN?» solo mientras hay a quién echar y, si se preguntó en la prisión, mientras siga en
            // ella. Acabada (fuga, resultados), el juego oculta la caja (ReleaseAll), la interfaz la vuelve a pedir y saldría
            // sobre los resultados o en el menú, de una prisión que ya no existe.
            if (pidiendoConfirmar && (ContarInvitados() == 0 || (confirmarEnPrision && foto.Modo != ModoEnPrision))) pidiendoConfirmar = false;
            if (rol == RolLan.Invitado && estadoI == EstadoInvitado.Saliendo) SeguirSaliendo();
            if (apagarLanEnElMenu && JuegoQuietoSinRed) ApagarLan();

            if (rol == RolLan.Invitado && sala != null)
            {
                bool enLaSala = foto.EnSala && foto.Sala == sala.Nombre;
                if (estadoI == EstadoInvitado.Entrando)
                {
                    // En versus se entra al lobby (en el menú) y se espera ahí a que empiece: en la sala ya es «dentro».
                    if (enLaSala && (foto.Modo == ModoEnPrision || sala.TipoPartida == TipoVersus))
                    {
                        estadoI = EstadoInvitado.Dentro;
                        if (!string.IsNullOrEmpty(foto.Prision)) prisionInvitado = foto.Prision;
                    }
                    else if (ultimoError == InvitacionCancelada && ultimoErrorEn >= entrandoDesde)
                    {
                        // El jugador pulsó CANCELAR en el «CONECTANDO» del juego: el juego ya volvió al menú sin aviso. No es
                        // un corte (antes, 10 s después, «SE CORTÓ… el juego no consiguió entrar»; auditoría
                        // estado-cancelar-del-juego-al-entrar-acaba-en-se-corto). Pero el juego sigue conectado al servidor del
                        // anfitrión: su CANCELAR no se desconecta. Se le pide salir de la red, como el CANCELAR propio
                        // (Cancelar), y así el modo LAN se apaga en cuanto queda sin conexión. Antes seguía encendido y
                        // conectado (MEDIDO 17-dic, 15 s después; revisión estado-cancelar-del-juego-deja-lan-encendido-y-conectado).
                        try { juego.SalirDeLaPartida(); }
                        catch (Exception) { }
                        OlvidarInvitado();
                        rol = RolLan.Ninguno;
                        ApagarLanCuandoSePueda();
                    }
                    else if (ultimoError != null && ultimoErrorEn >= entrandoDesde)
                    {
                        Corte(ultimoError, null);
                    }
                    else if (!enLaSala && ahora - entrandoDesde > SegundosMaximoEntrando)
                    {
                        // Ya en la sala no se corta por tiempo: una prisión que tarda en cargar sigue siendo esta partida.
                        bool salio = false;
                        try { salio = juego.SalirDeLaPartida(); }
                        catch (Exception) { }
                        if (salio) Corte(null, Textos.CausaCorteTardo);
                        else EmpezarASalir(Textos.CausaCorteTardo); // cargando: sin partida local fantasma
                    }
                    else if (ahora - entrandoDesde > 10 && foto.Modo == ModoMenu && !foto.EnSala)
                    {
                        // El flujo de invitación del juego se rindió sin aviso y volvió al menú.
                        Corte(null, Textos.CausaCorteNoEntro);
                    }
                }
                else if (estadoI == EstadoInvitado.Dentro)
                {
                    bool sigue = enLaSala && (foto.Conectado || foto.Modo != ModoEnPrision);
                    if (sigue)
                    {
                        fueraDesde = -1;
                    }
                    else
                    {
                        if (fueraDesde < 0) fueraDesde = ahora;
                        if (ultimoError != null && ultimoError != InvitacionCancelada && ultimoErrorEn >= fueraDesde - SegundosParaDecidirSalida)
                        {
                            Corte(ultimoError, null);
                        }
                        else if (ahora - fueraDesde > SegundosParaDecidirSalida)
                        {
                            // Sin aviso de error: salió él (menú de pausa → salir).
                            OlvidarInvitado();
                            rol = RolLan.Ninguno;
                            Avisar(Textos.SalisteDeLaPartida);
                            ApagarLanCuandoSePueda();
                        }
                    }
                }
            }

            if (rol == RolLan.Anfitrion && estadoA == EstadoAnfitrion.Encendida && servidor.EnMarcha) SubirALineaSiHaceFalta();
            if (rol == RolLan.Anfitrion && estadoA == EstadoAnfitrion.Encendida && servidor.EnMarcha) LeerQuienBusca();

            if (rol == RolLan.Anfitrion && estadoA == EstadoAnfitrion.Encendida && !servidor.EnMarcha)
            {
                estadoA = EstadoAnfitrion.NoSePudo;
                puertoQueFallo = puertoEnMarcha;
                falloDePuerto = false;
                textoFalloA = Textos.NoSePudoAbrir(puertoEnMarcha, "la partida se apagó");
                causaA = null;
                ApagarLanCuandoSePueda();
            }
        }

        /// <summary>
        /// Anfitrión en la prisión en LOCAL con la partida encendida: se pasa a en línea privada como la pausa (MODO →
        /// PRIVADA), una sola vez por prisión. Si el jugador vuelve a LOCAL en la pausa, no se insiste.
        /// </summary>
        private void SubirALineaSiHaceFalta()
        {
            if (foto.Modo == ModoMenu && !foto.EnSala)
            {
                subidaPedida = false;
                subidaFallida = false;
                salaTenida = false;
                return;
            }
            if (foto.EnSala)
            {
                subidaFallida = false;
                salaTenida = true;
                return;
            }
            if (salaTenida) return; // eligió LOCAL en la pausa: ni se insiste ni es un fallo
            if (PartidaSoloDeEstePc) return; // tutorial, editor o versus local: la pausa tampoco deja (PauseMenu.cs:478-499)
            // Como haría el jugador (elegir personaje y luego PAUSA → MODO → PRIVADA): pasar a en línea con «Elige tu
            // personaje» abierto dejó la selección a medias (MEDIDO 27-nov, etapa InGame en vez de EnabledInGame).
            if (foto.Modo != ModoEnPrision || !foto.Jugando || !SubidaAutomatica) return;
            if (!subidaPedida)
            {
                subidaPedida = true;
                subidaEn = ahora;
                bool ok = false;
                try { ok = juego.PasarAEnLinea(); }
                catch (Exception) { }
                subidaFallida = !ok;
            }
            else if (!subidaFallida && ahora - subidaEn > SegundosMaximoSubida)
            {
                subidaFallida = true;
            }
        }

        /// <summary>
        /// Lo que el servidor apuntó de otros equipos (bloque V): consultas de quien busca la partida y conexiones que el
        /// filtro no dejó entrar. Una vez por segundo: ObtenerEstado copia listas bajo cerrojo.
        /// </summary>
        private void LeerQuienBusca()
        {
            if (ContarInvitados() > 0) alguienLaEncontro = true;
            if (ahora < proximoEstadoServidor) return;
            proximoEstadoServidor = ahora + SegundosEntreEstadosDelServidor;
            try { estadoServidor = servidor.Estado(); }
            catch (Exception) { estadoServidor = null; }
            if (estadoServidor != null && (estadoServidor.ConsultasDeOtros.Count > 0 || estadoServidor.RechazadasPorFiltro.Count > 0))
                alguienLaEncontro = true;
        }

        /// <summary>La consulta de otro equipo más reciente si es de hace nada (está esperando ahora); null si no.</summary>
        private DireccionVista QuienEspera()
        {
            if (estadoServidor == null) return null;
            foreach (DireccionVista c in estadoServidor.ConsultasDeOtros)
            {
                if (c != null && c.HaceMs <= SegundosYaLeVen * 1000) return c;
            }
            return null;
        }

        /// <summary>La última dirección que el filtro no dejó entrar y que el jugador aún no ha permitido; null si ninguna.</summary>
        private string UltimoRechazado()
        {
            if (estadoServidor == null || estadoServidor.RechazadasPorFiltro.Count == 0) return null;
            List<string> permitidas = config.Permitidas();
            foreach (DireccionVista r in estadoServidor.RechazadasPorFiltro)
            {
                if (r == null || r.Direccion == null) continue;
                string ip = r.Direccion.ToString();
                if (!permitidas.Contains(ip)) return ip;
            }
            return null;
        }

        /// <summary>Un jugador (tutorial, prueba del editor) o versus: no se pasan de local a en línea. Sin dato, no.</summary>
        private bool PartidaSoloDeEstePc
        {
            get { return foto.TipoPartida == TipoUnJugador || foto.TipoPartida == TipoVersus; }
        }

        private int ContarInvitados()
        {
            int n = 0;
            foreach (JugadorVista j in jugadores) if (!j.EsTu) n++;
            return n;
        }

        private void ActualizarJugadores()
        {
            jugadores.Clear();
            if (!foto.EnSala || foto.Jugadores == null)
            {
                remotosDentro.Clear();
                return;
            }
            List<JugadorJuego> l = new List<JugadorJuego>(foto.Jugadores);
            l.Sort(delegate (JugadorJuego a, JugadorJuego b)
            {
                if (a.Local != b.Local) return a.Local ? -1 : 1;
                return a.Actor.CompareTo(b.Actor);
            });
            Dictionary<int, bool> presentes = new Dictionary<int, bool>();
            foreach (JugadorJuego j in l)
            {
                JugadorVista v = new JugadorVista();
                // C2: el nombre de otro jugador llega por la red y va, entre otros, al diálogo «¿CERRAR LA PARTIDA LAN?».
                v.Nombre = TextoSeguro.Limpiar(j.Nombre) ?? Textos.UnJugador;
                v.EsTu = j.Local;
                v.Actor = j.Actor;
                v.Estado = j.Local || j.ConPersonaje ? EstadoJugador.Dentro : EstadoJugador.Entrando;
                v.EstadoTexto = v.Estado == EstadoJugador.Dentro ? Textos.EstadoDentro : Textos.EstadoEntrando;
                jugadores.Add(v);
                if (j.Local) continue;
                presentes[j.Actor] = true;
                if (v.Estado == EstadoJugador.Dentro)
                {
                    if (!remotosDentro.ContainsKey(j.Actor)) NuevoAviso(Textos.HaEntrado(v.Nombre));
                    remotosDentro[j.Actor] = v.Nombre;
                }
            }
            List<int> idos = new List<int>();
            foreach (KeyValuePair<int, string> kv in remotosDentro) if (!presentes.ContainsKey(kv.Key)) idos.Add(kv.Key);
            foreach (int a in idos)
            {
                NuevoAviso(Textos.HaSalido(remotosDentro[a]));
                remotosDentro.Remove(a);
            }
        }

        private void NuevoAviso(string texto)
        {
            AvisoVista a = new AvisoVista();
            a.Texto = texto;
            a.Cuando = ahora;
            avisos.Add(a);
            if (avisos.Count > MaximoAvisos) avisos.RemoveAt(0);
        }

        /// <summary>Al cerrar el juego: libera los puertos y deja el juego sin parches.</summary>
        public void AlSalirDelJuego()
        {
            try { if (servidor.EnMarcha) servidor.Detener(); }
            catch (Exception) { }
            if (lanActivo)
            {
                try { juego.DesactivarLan(); }
                catch (Exception) { }
            }
            lanActivo = false;
        }

        // ================================================================== vista

        private void Avisar(string texto)
        {
            mensaje = texto;
            mensajeHasta = ahora + SegundosMensaje;
        }

        private void Reconstruir()
        {
            VistaLan v = new VistaLan();
            v.Version = ++version;
            v.Rol = rol;
            v.ModoLanActivo = lanActivo;
            v.VersionMod = versionMod;
            v.Nombre = NombreEfectivo;
            v.NombreDeSteam = config.Nombre == null;
            v.NombreSteam = NombreDeSteamLimpio();
            v.EnMenu = foto.Modo == ModoMenu;

            v.Anfitrion = estadoA;
            v.Puerto = estadoA == EstadoAnfitrion.Encendida ? puertoEnMarcha : PuertoParaCrear;
            v.PuertoEsElDeSiempre = v.Puerto == Direcciones.PuertoPorDefecto;
            v.PuertoQueFallo = puertoQueFallo;
            v.Direcciones = new List<DireccionLocal>(direcciones);
            v.SinVpn = estadoA == EstadoAnfitrion.Encendida && !Direcciones.HayVpn(direcciones);
            v.PartidaCreada = rol == RolLan.Anfitrion && foto.EnSala;
            v.EnPrision = foto.EnSala && foto.Modo == ModoEnPrision;
            v.PidiendoConfirmarCierre = pidiendoConfirmar;
            v.InvitadosDentro = ContarInvitados();
            if (rol == RolLan.Anfitrion && estadoA == EstadoAnfitrion.Encendida)
            {
                if (v.InvitadosDentro == 0)
                {
                    DireccionVista espera = QuienEspera();
                    if (espera != null)
                    {
                        v.Visto = QuienLeVe.YaLeVen;
                        v.VistoPor = espera.Nombre;
                    }
                    else if (!alguienLaEncontro && ahora - encendidaDesde >= SegundosNadieLeVe)
                    {
                        v.Visto = QuienLeVe.NadieLeVe;
                    }
                }
                v.Rechazado = UltimoRechazado();
                v.PidiendoPermitir = pidiendoPermitir;
            }

            v.Invitado = estadoI;
            v.Direccion = direccionTexto;
            v.DireccionRara = rol == RolLan.Invitado && direccionRara;
            v.AvisoDireccion = v.DireccionRara ? Textos.DireccionRara : null;
            v.NombreAnfitrion = NombreAnfitrionDe(info, sala);
            v.DifiereJuego = difiereJuego;
            v.DifiereMod = difiereMod;
            v.VersionJuegoMia = versionJuegoMia;
            v.VersionJuegoAnfitrion = vJuegoAnfitrion;
            v.VersionModMia = versionMod;
            v.VersionModAnfitrion = vModAnfitrion;
            v.NumeroJugador = numeroJugador;
            if (sala != null)
            {
                v.JugadoresSala = sala.Jugadores;
                v.MaximoSala = sala.Maximo;
            }
            if (estadoI == EstadoInvitado.Eligiendo && info != null)
            {
                foreach (SalaConsultada s in info.Salas)
                {
                    if (!VersionCompatible(s.VersionApp)) continue;
                    SalaVista sv = new SalaVista();
                    sv.Nombre = s.Nombre;
                    sv.Prision = PrisionDe(s);
                    sv.NombreAnfitrion = NombreAnfitrionDe(info, s);
                    sv.Jugadores = s.Jugadores;
                    sv.Maximo = s.Maximo;
                    v.SalasParaElegir.Add(sv);
                }
            }

            v.Prision = rol == RolLan.Invitado ? (prisionInvitado ?? foto.Prision) : foto.Prision;
            v.Jugadores = new List<JugadorVista>(jugadores);
            v.Maximo = sala != null && sala.Maximo > 0 ? sala.Maximo : (info != null && info.TopeJugadores > 0 ? info.TopeJugadores : 4);
            v.Avisos = new List<AvisoVista>(avisos);
            v.UltimaDireccion = config.UltimaDireccion;
            v.Recientes = config.Recientes();
            v.Mensaje = mensaje;
            Textear(v);
            vista = v;
        }

        /// <summary>Título, texto, causa y botones del estado (docs\DISENO-PANEL.md, «Estados y sus textos»).</summary>
        private void Textear(VistaLan v)
        {
            if (rol == RolLan.Anfitrion)
            {
                if (estadoA == EstadoAnfitrion.NoSePudo)
                {
                    v.Titulo = Textos.NoSePudoTitulo;
                    v.Texto = textoFalloA;
                    v.Causa = causaA;
                    // C3: el diálogo del juego es modal y no reparte tres botones (MEDIDO por el coordinador, 28-nov): el
                    // que arregla según la causa, con el foco, y «Cancelar», que apaga y vuelve al inicio (Cancelar()).
                    if (falloDePuerto) v.Acciones.Add(new AccionVista(Textos.BotonOtroPuerto, TipoAccion.UsarOtroPuerto));
                    else v.Acciones.Add(new AccionVista(Textos.BotonProbarOtraVez, TipoAccion.ProbarOtraVez));
                    v.Acciones.Add(new AccionVista(Textos.BotonCancelar, TipoAccion.Cancelar));
                    return;
                }
                if (estadoA == EstadoAnfitrion.Encendida)
                {
                    if (pidiendoConfirmar)
                    {
                        string primero = Textos.UnJugador;
                        foreach (JugadorVista j in jugadores) if (!j.EsTu) { primero = j.Nombre; break; }
                        v.Titulo = Textos.CerrarTitulo;
                        v.Texto = Textos.CerrarTexto(primero, v.InvitadosDentro);
                        v.Acciones.Add(new AccionVista(Textos.BotonSeguirJugando, TipoAccion.SeguirJugando));
                        v.Acciones.Add(new AccionVista(Textos.BotonCerrarPartida, TipoAccion.ConfirmarCerrar));
                        return;
                    }
                    v.Titulo = Textos.EncendidaTitulo;
                    bool conVpn = direcciones.Count > 0 && !v.SinVpn;
                    if (direcciones.Count == 0) v.Texto = Textos.SinDireccionesTexto;
                    else if (v.SinVpn) v.Texto = Textos.SinVpnTexto;
                    else v.Texto = direcciones[0].Explicacion;
                    bool enPrisionSinSala = !v.PartidaCreada && foto.Modo == ModoEnPrision;
                    if (enPrisionSinSala && PartidaSoloDeEstePc)
                    {
                        v.PasoTitulo = Textos.SoloEstePcTitulo;
                        v.PasoTexto = Textos.SoloEstePcTexto;
                    }
                    else if (enPrisionSinSala && (salaTenida || !SubidaAutomatica))
                    {
                        // Volvió a LOCAL en la pausa (o el laboratorio la abre a mano): la partida sigue encendida.
                        v.PasoTitulo = Textos.EnLocalTitulo;
                        v.PasoTexto = Textos.EnLocalTexto;
                    }
                    else if (!v.PartidaCreada && subidaFallida)
                    {
                        v.PasoTitulo = Textos.SubidaFallidaTitulo;
                        v.PasoTexto = Textos.SubidaFallidaTexto;
                        v.Acciones.Add(new AccionVista(Textos.BotonProbarOtraVez, TipoAccion.ProbarOtraVez));
                    }
                    else if (enPrisionSinSala && !foto.Jugando)
                    {
                        v.PasoTitulo = Textos.EligePersonajeTitulo;
                        v.PasoTexto = Textos.EligePersonajeTexto;
                    }
                    else if (enPrisionSinSala)
                    {
                        v.PasoTitulo = Textos.SubiendoTitulo;
                        v.PasoTexto = Textos.SubiendoTexto;
                    }
                    else if (!v.PartidaCreada)
                    {
                        // Antes de la prisión: filas «Encendida» y «Nadie aún» de la tabla.
                        if (conVpn) v.Texto = Textos.EncendidaTexto(direcciones[0].Explicacion);
                        v.PasoTitulo = Textos.EnLaPartidaTitulo(1, v.Maximo);
                        v.PasoTexto = Textos.NadieAunTexto;
                        v.Acciones.Add(new AccionVista(Textos.BotonElegirPrision, TipoAccion.ElegirPrision));
                    }
                    else
                    {
                        v.PasoTitulo = Textos.EnLaPartidaTitulo(Math.Max(1, jugadores.Count), v.Maximo);
                    }
                    if (direcciones.Count > 0) v.Acciones.Add(new AccionVista(Textos.BotonCopiarDireccion, TipoAccion.CopiarDireccion));
                    if (!conVpn) v.Acciones.Add(new AccionVista(Textos.BotonBuscarOtraVez, TipoAccion.BuscarOtraVez));
                    v.Acciones.Add(new AccionVista(Textos.BotonCerrarLan, TipoAccion.CerrarPartida));
                    return;
                }
            }
            if (rol == RolLan.Invitado)
            {
                string dir = direccionTexto ?? string.Empty;
                string anfitrion = v.NombreAnfitrion;
                switch (estadoI)
                {
                    case EstadoInvitado.DireccionNoValida:
                        v.Texto = causaI;
                        v.Causa = causaI;
                        v.Acciones.Add(new AccionVista(Textos.BotonCambiarDireccion, TipoAccion.CambiarDireccion));
                        return;
                    case EstadoInvitado.Conectando:
                        v.Titulo = Textos.ConectandoTitulo(dir);
                        v.Texto = Textos.ConectandoTexto;
                        v.Acciones.Add(new AccionVista(Textos.BotonCancelar, TipoAccion.Cancelar));
                        return;
                    case EstadoInvitado.NoResponde:
                        v.Titulo = Textos.SinRespuestaTitulo(dir);
                        v.Texto = Textos.SinRespuestaTexto;
                        v.Causa = causaI;
                        v.Acciones.Add(new AccionVista(Textos.BotonProbarOtraVez, TipoAccion.ProbarOtraVez));
                        v.Acciones.Add(new AccionVista(Textos.BotonCambiarDireccion, TipoAccion.CambiarDireccion));
                        return;
                    case EstadoInvitado.NoLeDejan:
                        v.Titulo = Textos.NoLeDejanTitulo(dir);
                        v.Texto = Textos.NoLeDejanTexto;
                        v.Causa = causaI;
                        v.Acciones.Add(new AccionVista(Textos.BotonProbarOtraVez, TipoAccion.ProbarOtraVez));
                        v.Acciones.Add(new AccionVista(Textos.BotonCambiarDireccion, TipoAccion.CambiarDireccion));
                        return;
                    case EstadoInvitado.NoEsPartidaLan:
                        v.Titulo = Textos.NoEsPartidaTitulo(dir);
                        v.Texto = Textos.NoEsPartidaTexto;
                        v.Acciones.Add(new AccionVista(Textos.BotonCambiarDireccion, TipoAccion.CambiarDireccion));
                        v.Acciones.Add(new AccionVista(Textos.BotonVolverAlMenu, TipoAccion.VolverAlMenu));
                        return;
                    case EstadoInvitado.OtraVersion:
                        if (difiereMod)
                        {
                            v.Titulo = Textos.VersionesModTitulo;
                            v.Texto = Textos.VersionesTexto(true, versionMod, anfitrion, vModAnfitrion);
                        }
                        else
                        {
                            v.Titulo = Textos.VersionesJuegoTitulo;
                            v.Texto = Textos.VersionesTexto(false, versionJuegoMia, anfitrion, vJuegoAnfitrion);
                        }
                        v.Acciones.Add(new AccionVista(Textos.BotonVolverAlMenu, TipoAccion.VolverAlMenu));
                        return;
                    case EstadoInvitado.Llena:
                        // El máximo siempre: la sala cerrada (un segundo jugador local del anfitrión la cierra con 3 en
                        // Photon) o el «llena» del juego al entrar dejan en la sala un número viejo (segunda revisión, P8).
                        v.Titulo = Textos.LlenaTitulo(v.Maximo, v.Maximo);
                        v.Texto = Textos.LlenaTexto(anfitrion);
                        v.Acciones.Add(new AccionVista(Textos.BotonProbarOtraVez, TipoAccion.ProbarOtraVez));
                        v.Acciones.Add(new AccionVista(Textos.BotonVolverAlMenu, TipoAccion.VolverAlMenu));
                        return;
                    case EstadoInvitado.Esperando:
                        v.Titulo = Textos.EsperandoTitulo(anfitrion);
                        v.Texto = sala == null ? Textos.EsperandoTexto : Textos.EsperandoCargandoTexto(prisionInvitado);
                        v.Acciones.Add(new AccionVista(Textos.BotonDejarDeEsperar, TipoAccion.DejarDeEsperar));
                        return;
                    case EstadoInvitado.Eligiendo:
                        v.Titulo = Textos.EligiendoTitulo(dir);
                        v.Texto = Textos.EligiendoTexto;
                        v.Acciones.Add(new AccionVista(Textos.BotonCancelar, TipoAccion.Cancelar));
                        return;
                    case EstadoInvitado.Entrando:
                        v.Titulo = Textos.EntrandoTitulo(prisionInvitado);
                        v.Texto = Textos.EntrandoTexto(anfitrion, numeroJugador, v.Maximo);
                        return;
                    case EstadoInvitado.Dentro:
                        v.Titulo = Textos.DentroTitulo(Math.Max(1, jugadores.Count), v.Maximo);
                        v.Texto = Textos.DentroTexto(anfitrion, v.Prision);
                        return;
                    case EstadoInvitado.Saliendo:
                        v.Titulo = Textos.SaliendoTitulo;
                        v.Texto = Textos.SaliendoTexto;
                        v.Causa = causaAlSalir;
                        return;
                    case EstadoInvitado.SeCorto:
                        v.Titulo = Textos.CortadaTitulo;
                        v.Texto = Textos.CortadaTexto(anfitrion);
                        v.Causa = causaI;
                        v.Acciones.Add(new AccionVista(Textos.BotonVolverAEntrar, TipoAccion.VolverAEntrar));
                        v.Acciones.Add(new AccionVista(Textos.BotonSalirAlMenu, TipoAccion.SalirAlMenu));
                        return;
                }
            }
            v.Titulo = Textos.ApagadaTitulo;
            v.Acciones.Add(new AccionVista(Textos.BotonCrear, TipoAccion.Crear));
        }
    }
}
