// La máquina de estados ModeloLan con dobles: anfitrión, invitado, identidad, avisos y textos de cada estado.
using System.Collections.Generic;
using System.Net.Sockets;
using EscapistsLAN.Logica;
using ServidorLan;

namespace PruebasPlugin
{
    internal sealed class Banco
    {
        public readonly AlmacenMemoria Almacen = new AlmacenMemoria();
        public readonly ServidorFalso Servidor = new ServidorFalso();
        public readonly ConsultorFalso Consultor = new ConsultorFalso();
        public readonly RedFalsa Red = new RedFalsa();
        public readonly JuegoFalso Juego = new JuegoFalso();
        public readonly PortapapelesFalso Portapapeles = new PortapapelesFalso();
        public readonly ConfiguracionLan Config;
        public readonly ModeloLan M;
        public double T;

        public const string Version = "Escapists2_Desktop_Crossplay_Final_1.0.666175";
        public const string Mod = "0.2.0";

        public Banco()
        {
            Config = new ConfiguracionLan(Almacen, delegate { return new byte[] { 0xA1, 0xB2, 0xC3, 0xD4, 1, 2, 3, 4 }; });
            Red.Lista.Add(new InterfazLocal("Wi-Fi", "Intel", "Wireless80211", "192.168.1.20"));
            Red.Lista.Add(new InterfazLocal("Tailscale", "Tailscale Tunnel", "Unknown", "100.101.102.103"));
            M = new ModeloLan(Config, Servidor, Consultor, Red, Juego, Portapapeles, Mod);
            Paso(0);
        }

        /// <summary>Avanza el reloj del modelo (y lee el juego).</summary>
        public void Paso(double segundos)
        {
            T += segundos;
            M.Actualizar(T);
        }

        public VistaLan V { get { return M.Vista; } }

        public void Responder(RespuestaConsulta r)
        {
            M.RecibirConsulta(Consultor.Ultimo.Id, r);
        }

        public static RespuestaConsulta Fallo(ResultadoConsulta x, bool photon)
        {
            RespuestaConsulta r = new RespuestaConsulta();
            r.Resultado = x;
            r.RespondioPhoton = photon;
            r.Detalle = "prueba";
            return r;
        }

        public static RespuestaConsulta Info(string versionJuego, string versionMod, string anfitrion, params SalaConsultada[] salas)
        {
            RespuestaConsulta r = new RespuestaConsulta();
            r.Resultado = ResultadoConsulta.Ok;
            r.RespondioPhoton = true;
            r.Info = new InfoAnfitrion();
            r.Info.Formato = ParConsulta.Formato;
            r.Info.VersionJuego = versionJuego;
            r.Info.VersionMod = versionMod;
            r.Info.NombreAnfitrion = anfitrion;
            r.Info.TopeJugadores = 4;
            r.Info.Salas.AddRange(salas);
            return r;
        }

        public static SalaConsultada Sala(string nombre, int jugadores, int estado)
        {
            SalaConsultada s = new SalaConsultada();
            s.Nombre = nombre;
            s.Lobby = "DesktopCrossplayCooperative";
            s.Jugadores = jugadores;
            s.Maximo = 4;
            s.Abierta = true;
            s.Visible = false;
            s.VersionApp = Version + "_1.81b1";
            s.EstadoJuego = estado;
            s.TipoPartida = 0;
            s.ClavePrision = "Text.Prison.CentrePerks";
            s.NombreAnfitrionSala = "ana";
            return s;
        }
    }

    internal static class PruebasModelo
    {
        public static void Registrar()
        {
            Programa.Registrar("P05 anfitrión: crear abre el servidor y el modo LAN hacia 127.0.0.1", AnfitrionCrear);
            Programa.Registrar("P06 anfitrión: puerto ocupado sin tocar el juego; otro puerto", AnfitrionPuertoOcupado);
            Programa.Registrar("P07 anfitrión: jugadores dentro y entrando, avisos de entrada y salida", AnfitrionJugadores);
            Programa.Registrar("P08 anfitrión: cerrar con gente pide confirmación; cerrar vuelve a LOCAL y libera todo", AnfitrionCerrar);
            Programa.Registrar("P09 anfitrión: sin VPN, buscar otra vez, copiar dirección", AnfitrionSinVpnYCopiar);
            Programa.Registrar("P10 invitado: no responde (dos causas) sin tocar el juego", InvitadoNoResponde);
            Programa.Registrar("P11 invitado: otra versión del mod, del juego, y servidor sin consulta", InvitadoOtraVersion);
            Programa.Registrar("P12 invitado: esperando → cargando → entrando → dentro", InvitadoEsperaYEntra);
            Programa.Registrar("P13 invitado: partida llena (y cerrada)", InvitadoLlena);
            Programa.Registrar("P14 invitado: se cortó + diagnóstico; LAN apagado al volver al menú", InvitadoSeCorta);
            Programa.Registrar("P15 invitado: salida voluntaria sin aviso de error", InvitadoSaleSolo);
            Programa.Registrar("P16 invitado: cancelar ignora respuestas tardías; dirección no válida", InvitadoCancelar);
            Programa.Registrar("P17 invitado: varias partidas, elegir; fallo al entrar", InvitadoEligeYFalla);
            Programa.Registrar("P18 identidad: nombre de Steam por defecto, id estable, cambiar nombre en marcha", Identidad);
            Programa.Registrar("P19 roles: el anfitrión no se une; consulta perdida da «no responde»", Roles);
            Programa.Registrar("P20 anfitrión: la prisión local pasa sola a en línea, una vez por prisión", AnfitrionSubeALinea);
            // Hallazgos de la revisión en contexto limpio del 27-nov (cada uno con su número de hallazgo).
            Programa.Registrar("P21 anfitrión: cerrar en local no toca la prisión; con sala en el menú sale de la sala (h1)", AnfitrionCerrarSinSacar);
            Programa.Registrar("P22 invitado: versus entra al lobby; una carga lenta dentro de la sala no se corta (h2)", InvitadoVersusYCargaLenta);
            Programa.Registrar("P23 invitado: esperando aguanta fallos sueltos de la consulta (h3)", InvitadoEsperandoAguanta);
            Programa.Registrar("P24 anfitrión: volver a LOCAL en la pausa tras tener sala no es un fallo (h5)", AnfitrionLocalTrasSala);
            Programa.Registrar("P25 invitado: un aviso de antes de entrar no corta la partida (h7)", InvitadoAvisoViejo);
            Programa.Registrar("P26 anfitrión: en la prisión no se recorre la red cada 15 s (h10)", AnfitrionRedEnLaPrision);
            Programa.Registrar("P27 invitado: cancelar con la prisión cargando es una salida aplazada, nunca una partida local", InvitadoCancelaCargando);
            // Segunda revisión en contexto limpio (docs\revision\20261127-plugin-hallazgos.txt): «r2 Pn» es su número.
            Programa.Registrar("P30 anfitrión: tutorial, editor y versus local no se abren; cerrar en versus sale (r2 P4)", AnfitrionSoloCooperativa);
            Programa.Registrar("P31 invitado: un corte suelto de la consulta no es «otra versión del mod» (r2 P1)", InvitadoCorteSueltoNoEsVersion);
            Programa.Registrar("P33 invitado: si no se puede guardar el reciente, la entrada sigue (r2 P6)", InvitadoRecienteSinGuardar);
            Programa.Registrar("P34 invitado: un aviso del juego aún sin leer al entrar no corta (r2 P7)", InvitadoAvisoSinLeer);
            Programa.Registrar("P35 invitado: llena por sala cerrada o por el juego dice el máximo (r2 P8)", InvitadoLlenaConElMaximo);
            Programa.Registrar("P36 anfitrión: cerrar mientras se abre la partida anula la subida (r2 P5)", AnfitrionCerrarAbriendo);
        }

        /// <summary>Anfitrión con la partida encendida, ya jugando en una prisión local del tipo dado.</summary>
        private static Banco AnfitrionJugandoEnLocal(int tipo)
        {
            Banco b = new Banco();
            b.M.Crear();
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Juego.Foto.Jugando = true;
            b.Juego.Foto.TipoPartida = tipo;
            b.Paso(0.3);
            return b;
        }

        private static void AnfitrionSoloCooperativa()
        {
            // La pausa del juego oculta MODO en un jugador (tutorial, prueba del editor) y lo desactiva en versus
            // (PauseMenu.cs:478-499): el modelo tampoco las pasa a en línea.
            foreach (int tipo in new int[] { ModeloLan.TipoUnJugador, ModeloLan.TipoVersus })
            {
                Banco b = AnfitrionJugandoEnLocal(tipo);
                b.Paso(ModeloLan.SegundosMaximoSubida + 5);
                Afirmar.Igual(0, b.Juego.Cuenta("PasarAEnLinea"), "tipo " + tipo + ": no se abre a los amigos");
                Afirmar.Igual(Textos.SoloEstePcTitulo, b.V.PasoTitulo, "tipo " + tipo + ": se dice por qué");
                Afirmar.Igual(Textos.SoloEstePcTexto, b.V.PasoTexto, "tipo " + tipo + ": y qué hacer");
                Afirmar.Cierto(b.Servidor.EnMarcha && b.V.ModoLanActivo, "tipo " + tipo + ": la partida LAN sigue encendida");
                // Al volver al menú y empezar una cooperativa, sí.
                b.Juego.AlMenu();
                b.Paso(0.3);
                b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
                b.Juego.Foto.TipoPartida = ModeloLan.TipoCooperativa;
                b.Paso(0.3);
                Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "tipo " + tipo + ": después, una cooperativa sí se abre");
            }
            // Si no se sabe el tipo (una actualización cambió el dato), se sigue como antes.
            Banco c = AnfitrionJugandoEnLocal(-1);
            Afirmar.Igual(1, c.Juego.Cuenta("PasarAEnLinea"), "tipo desconocido: como antes");
            // Versus en línea en la prisión: cerrar la partida LAN no la pasa a LOCAL (la pausa no lo permite): se sale.
            Banco v = new Banco();
            v.M.Crear();
            v.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, "Luis", false, true));
            v.Juego.Foto.TipoPartida = ModeloLan.TipoVersus;
            v.Paso(0.3);
            v.M.CerrarPartida(true);
            Afirmar.Igual(0, v.Juego.Cuenta("VolverALocal"), "versus: sin VolverALocal");
            Afirmar.Igual(1, v.Juego.Cuenta("Salir"), "versus: sale de la partida");
            Afirmar.Cierto(!v.Servidor.EnMarcha, "servidor parado");
        }

        private static void InvitadoCorteSueltoNoEsVersion()
        {
            // El anfitrión cierra con una consulta en vuelo: el servidor corta después de su InitResponse y la consulta
            // vuelve como NoEsPartidaLan con RespondioPhoton (ConsultaLan.cs:148, :390-401).
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "esperando (preparación)");
            b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
            b.Responder(Banco.Fallo(ResultadoConsulta.NoEsPartidaLan, true));
            Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "un corte suelto no cambia de estado");
            Afirmar.NoContiene("anterior", b.V.Texto, "no manda a reinstalar el mod");
            // Y si el anfitrión cerró de verdad, las siguientes cortan: «no le dejan» (bloque V), no «otra versión».
            for (int i = 1; i < ModeloLan.FallosSeguidosParaNoResponde; i++)
            {
                b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
                b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            }
            Afirmar.Igual(EstadoInvitado.NoLeDejan, b.V.Invitado, "cerró: su PC corta, no «otra versión»");
            // Eligiendo, lo mismo.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40), Banco.Sala("0_Ana-R2", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Eligiendo, b.V.Invitado, "eligiendo (preparación)");
            b.Paso(ModeloLan.SegundosEntreConsultasEligiendo + 0.1);
            b.Responder(Banco.Fallo(ResultadoConsulta.NoEsPartidaLan, true));
            Afirmar.Igual(EstadoInvitado.Eligiendo, b.V.Invitado, "eligiendo: un corte suelto tampoco");
            // La PRIMERA respuesta sigue siendo un veredicto: un servidor sin la consulta LAN es otra versión.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Fallo(ResultadoConsulta.NoEsPartidaLan, true));
            Afirmar.Igual(EstadoInvitado.OtraVersion, b.V.Invitado, "al conectar: otra versión, como antes");
        }

        private static void InvitadoRecienteSinGuardar()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Almacen.FallarEn = ConfiguracionLan.ClaveRecientes;
            try
            {
                b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            }
            catch (System.IO.IOException)
            {
                throw new FalloPrueba("el fallo al guardar el reciente salió del modelo (cortaba el fotograma del plugin)");
            }
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entra aunque no se guarde el reciente");
            Afirmar.Igual(1, b.Juego.Cuenta("Unirse 0_Ana-R1"), "el juego entra una vez");
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(2, "Yo", true, true), new JugadorJuego(1, "Ana", false, true));
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Dentro, b.V.Invitado, "y la entrada se sigue: dentro");
            b.Juego.AlMenu();
            b.Juego.Foto.Modo = "END_LEVEL";
            b.Paso(0.3);
            b.Paso(ModeloLan.SegundosParaDecidirSalida + 0.2);
            b.Juego.AlMenu();
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "al salir, el modo LAN se apaga");
        }

        private static void InvitadoAvisoSinLeer()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
            // El juego da un aviso (el intento de nube del menú) y, antes de la lectura siguiente, la sala ya está lista.
            b.Juego.ErrorPendiente = "OnFailedToConnectToPhoton";
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entra");
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "el aviso de antes de entrar no la corta");
            // Uno que llega después de entrar sí corta (como P14).
            b.Juego.ErrorPendiente = "InviteJoinFailed";
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "uno de después, sí");
            Afirmar.Igual(Textos.CausaCorteNoEntro, b.V.Causa, "con su causa");
        }

        private static void InvitadoLlenaConElMaximo()
        {
            const string Titulo = "LA PARTIDA ESTÁ LLENA · 4 DE 4";
            // Sala cerrada con 3 en Photon (un segundo jugador local del anfitrión la cierra al llegar a 4 Gamers,
            // T17NetRoomManager.cs:108-111).
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            SalaConsultada cerrada = Banco.Sala("0_Ana-R1", 3, 40);
            cerrada.Abierta = false;
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", cerrada));
            Afirmar.Igual(EstadoInvitado.Llena, b.V.Invitado, "cerrada: llena");
            Afirmar.Igual(Titulo, b.V.Titulo, "sala cerrada");
            // El juego dice «llena» al entrar (otro amigo entró entre la consulta y la entrada).
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 3, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entrando (preparación)");
            b.Juego.ErrorPendiente = "InviteRoomFull";
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Llena, b.V.Invitado, "el juego: llena");
            Afirmar.Igual(Titulo, b.V.Titulo, "llena según el juego");
        }

        private static void AnfitrionCerrarAbriendo()
        {
            // «ABRIENDO LA PARTIDA…»: GoOnline o la sala en curso, aún sin sala.
            Banco b = AnfitrionJugandoEnLocal(ModeloLan.TipoCooperativa);
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "subiendo (preparación)");
            b.Juego.Foto.Conectado = true;
            b.Paso(0.3);
            Afirmar.Igual(Textos.SubiendoTitulo, b.V.PasoTitulo, "abriendo (preparación)");
            b.M.CerrarPartida(false);
            Afirmar.Igual(1, b.Juego.Cuenta("CancelarSubida"), "anula la subida");
            int i = b.Juego.Ordenes.IndexOf("CancelarSubida");
            Afirmar.Cierto(i >= 0 && b.Servidor.Llamadas.Contains("Detener"), "y para el servidor");
            Afirmar.Igual(0, b.Juego.Cuenta("VolverALocal"), "sin sala no hay nada que pasar a local");
            // Con la sala ya creada no hay subida que anular: vuelve a LOCAL como siempre.
            b = AnfitrionJugandoEnLocal(ModeloLan.TipoCooperativa);
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true));
            b.Paso(0.3);
            b.M.CerrarPartida(false);
            Afirmar.Igual(0, b.Juego.Cuenta("CancelarSubida"), "con sala: nada que anular");
            Afirmar.Igual(1, b.Juego.Cuenta("VolverALocal"), "con sala: a LOCAL");
            // Pasado el tope del modelo el juego puede seguir intentándolo (su diálogo dura hasta 35 s): también se anula.
            b = AnfitrionJugandoEnLocal(ModeloLan.TipoCooperativa);
            b.Paso(ModeloLan.SegundosMaximoSubida + 1);
            Afirmar.Igual(Textos.SubidaFallidaTitulo, b.V.PasoTitulo, "tope del modelo (preparación)");
            b.M.CerrarPartida(false);
            Afirmar.Igual(1, b.Juego.Cuenta("CancelarSubida"), "tras el tope: se anula igual");
            // Sin subida pedida (la prisión aún eligiendo personaje), nada que anular.
            b = new Banco();
            b.M.Crear();
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Paso(0.3);
            b.M.CerrarPartida(false);
            Afirmar.Igual(0, b.Juego.Cuenta("CancelarSubida"), "sin subida: nada que anular");
        }

        private static Banco Cargando()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Juego.EnSala("0_Ana-R1", "LOADING_LEVEL", new JugadorJuego(2, "Yo", true, false), new JugadorJuego(1, "Ana", false, true));
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entrando, la prisión cargando (preparación)");
            return b;
        }

        private static void InvitadoCancelaCargando()
        {
            // MEDIDO por el coordinador (27-nov, 224711): cancelar con la carga empezada solo pedía OfflineMode; la carga
            // seguía y el invitado acababa en una copia local de la prisión del anfitrión, con la vista «Inactivo».
            Banco b = Cargando();
            b.Juego.SalirDevuelve = false;
            b.M.Cancelar();
            Afirmar.Igual(EstadoInvitado.Saliendo, b.V.Invitado, "saliendo, no inactivo");
            Afirmar.Igual("SALIENDO DE LA PARTIDA", b.V.Titulo, "título");
            Afirmar.Igual("La prisión ya se estaba cargando. Vuelves al menú en cuanto termine.", b.V.Texto, "texto");
            Afirmar.Igual(0, b.V.Acciones.Count, "saliendo no ofrece botones");
            Afirmar.Igual(RolLan.Invitado, b.V.Rol, "sigue siendo invitado hasta salir");
            Afirmar.Cierto(b.V.ModoLanActivo, "el modo LAN sigue: apagarlo a media carga la dejaría conectada sin parches");
            int pedidos = b.Consultor.Pedidos.Count;
            b.Paso(0.3);
            b.Paso(0.3);
            Afirmar.Cierto(b.Juego.Cuenta("Salir") >= 3, "lo vuelve a pedir en cada lectura (" + b.Juego.Cuenta("Salir") + ")");
            Afirmar.Igual(0, b.Juego.Cuenta("DesactivarLan"), "sin apagar el modo LAN");
            Afirmar.Igual(pedidos, b.Consultor.Pedidos.Count, "saliendo no pregunta al anfitrión");
            // La carga acaba DENTRO de la prisión: no pasa a «Dentro»; el juego ya acepta salir.
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(2, "Yo", true, true), new JugadorJuego(1, "Ana", false, true));
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Saliendo, b.V.Invitado, "en la prisión pero aún sin poder salir: ni «Dentro»");
            b.Juego.SalirDevuelve = true;
            int salir = b.Juego.Cuenta("Salir");
            b.Paso(0.3);
            Afirmar.Igual(salir + 1, b.Juego.Cuenta("Salir"), "ya en la prisión sale");
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "y vuelve al inicio");
            Afirmar.Igual(RolLan.Ninguno, b.V.Rol, "sin rol");
            b.Paso(0.3);
            Afirmar.Igual(salir + 1, b.Juego.Cuenta("Salir"), "no lo pide más");
            b.Juego.AlMenu();
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "en el menú, modo LAN apagado");
            Afirmar.Cierto(!b.V.ModoLanActivo, "apagado");

            // Otra rama: la carga acaba sola en el menú (p. ej. el juego la abandona): saliendo termina sin sacar a nadie.
            b = Cargando();
            b.Juego.SalirDevuelve = false;
            b.M.Cancelar();
            b.Juego.AlMenu();
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "de vuelta en el menú: inactivo");
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "modo LAN apagado");
            int sal = b.Juego.Cuenta("Salir");
            b.Paso(1);
            Afirmar.Igual(sal, b.Juego.Cuenta("Salir"), "ya no pide salir");

            // Y si nunca acaba: con el mismo tope que la entrada, se dice y se deja de insistir.
            b = Cargando();
            b.Juego.SalirDevuelve = false;
            b.M.Cancelar();
            b.Paso(ModeloLan.SegundosMaximoEntrando + 1);
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "tope: se dice");
            Afirmar.Igual(Textos.CausaCorteTardo, b.V.Causa, "la prisión tardó demasiado");
            sal = b.Juego.Cuenta("Salir");
            b.Paso(1);
            Afirmar.Igual(sal, b.Juego.Cuenta("Salir"), "sin insistir más");
            // Pulsar otra vez Cancelar mientras sale no hace nada nuevo; unirse a otra tampoco.
            b = Cargando();
            b.Juego.SalirDevuelve = false;
            b.M.Cancelar();
            b.M.Cancelar();
            Afirmar.Igual(EstadoInvitado.Saliendo, b.V.Invitado, "sigue saliendo");
            b.M.Unirse("100.64.9.9");
            Afirmar.Igual(Textos.SalAntesDeLaPartida, b.V.Mensaje, "no se une a otra mientras sale");
            Afirmar.Igual(EstadoInvitado.Saliendo, b.V.Invitado, "sigue saliendo");
        }

        private static void AnfitrionCerrarSinSacar()
        {
            // En la prisión ya en LOCAL (sin sala): cerrar no toca la partida.
            Banco b = new Banco();
            b.M.Crear();
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Paso(0.3);
            b.M.CerrarPartida(false);
            Afirmar.Igual(0, b.Juego.Cuenta("Salir"), "en local no se sale de la prisión");
            Afirmar.Igual(0, b.Juego.Cuenta("VolverALocal"), "ya está en local");
            Afirmar.Cierto(!b.Servidor.EnMarcha && !b.V.ModoLanActivo, "servidor parado y LAN apagado al momento");
            // Sala creada desde el menú (versus, o la cooperativa antes de cargar): se sale de la sala.
            b = new Banco();
            b.M.Crear();
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoMenu, new JugadorJuego(1, "Ana", true, false));
            b.Paso(0.3);
            b.M.CerrarPartida(false);
            Afirmar.Igual(1, b.Juego.Cuenta("Salir"), "en el menú con sala: sale de la sala");
            Afirmar.Igual(0, b.Juego.Cuenta("VolverALocal"), "no hay prisión que pasar a local");
        }

        private static void InvitadoVersusYCargaLenta()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            SalaConsultada vs = Banco.Sala("0_Ana-R1", 1, 13);
            vs.TipoPartida = ModeloLan.TipoVersus;
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", vs));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "versus: se entra al lobby sin esperar a la prisión");
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoMenu, new JugadorJuego(2, "Yo", true, false), new JugadorJuego(1, "Ana", false, false));
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Dentro, b.V.Invitado, "en el lobby de versus ya está dentro");
            b.Paso(ModeloLan.SegundosMaximoEntrando + 10);
            Afirmar.Igual(EstadoInvitado.Dentro, b.V.Invitado, "esperar en el lobby no es «tardó demasiado»");
            Afirmar.Igual(0, b.Juego.Cuenta("Salir"), "no se le saca del lobby");
            // Cooperativa: ya en la sala y la prisión tarda en cargar → no se corta por tiempo.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Juego.EnSala("0_Ana-R1", "START_LEVEL_LOAD", new JugadorJuego(2, "Yo", true, false), new JugadorJuego(1, "Ana", false, true));
            b.Paso(ModeloLan.SegundosMaximoEntrando + 10);
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "dentro de la sala cargando: sigue entrando");
            Afirmar.Igual(0, b.Juego.Cuenta("Salir"), "sin cortar una carga lenta");
        }

        private static void InvitadoEsperandoAguanta()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "esperando");
            for (int i = 1; i < ModeloLan.FallosSeguidosParaNoResponde; i++)
            {
                b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
                b.Responder(Banco.Fallo(ResultadoConsulta.SinRespuesta, false));
                Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "un fallo suelto esperando no echa (" + i + ")");
            }
            // Una consulta buena pone la cuenta a cero.
            b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            for (int i = 1; i < ModeloLan.FallosSeguidosParaNoResponde; i++)
            {
                b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
                if (i == 1)
                {
                    // La que no vuelve en el plazo del modelo también es un fallo (y no se pide otra mientras).
                    b.Paso(ModeloLan.SegundosMaximoConsulta + 0.5);
                }
                else
                {
                    b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
                }
                Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "la cuenta empezó de nuevo (" + i + ")");
            }
            b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            // Bloque V: el último fue «rechazada» (su PC contesta y corta): «no le dejan» en vez de «no responde».
            Afirmar.Igual(EstadoInvitado.NoLeDejan, b.V.Invitado, ModeloLan.FallosSeguidosParaNoResponde + " fallos seguidos, el último un corte: no le dejan");
            Afirmar.Igual(Textos.CausaRechazada, b.V.Causa, "con la causa del último");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "el juego no se tocó");
        }

        private static void AnfitrionLocalTrasSala()
        {
            Banco b = new Banco();
            b.M.Crear();
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Juego.Foto.Jugando = true;
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "sube sola");
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true));
            b.Paso(0.3);
            Afirmar.Cierto(b.V.PartidaCreada, "sala");
            b.Juego.SinRed(); // PAUSA → MODO → LOCAL
            b.Paso(0.3);
            b.Paso(ModeloLan.SegundosMaximoSubida + 5);
            Afirmar.Cierto(b.V.PasoTitulo != Textos.SubidaFallidaTitulo, "no es un fallo: lo eligió él (" + b.V.PasoTitulo + ")");
            Afirmar.Igual(Textos.EnLocalTitulo, b.V.PasoTitulo, "dice que la prisión está en local");
            Afirmar.Igual(Textos.EnLocalTexto, b.V.PasoTexto, "y cómo abrirla otra vez");
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "no se insiste");
            Afirmar.Cierto(b.Servidor.EnMarcha && b.V.ModoLanActivo, "la partida LAN sigue encendida");
            // Vuelve a PRIVADA a mano: la partida está otra vez abierta.
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true));
            b.Paso(0.3);
            Afirmar.Igual("EN LA PARTIDA · 1 DE 4", b.V.PasoTitulo, "abierta otra vez");
        }

        private static void InvitadoAvisoViejo()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            b.Juego.ErrorPendiente = "PhotonDisconnected"; // un aviso que quedó de antes de entrar
            b.Paso(1.9);
            b.Paso(0.2); // toca consultar otra vez
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entra");
            b.Juego.EnSala("0_Ana-R1", "IN_LEVEL", new JugadorJuego(2, "Yo", true, true), new JugadorJuego(1, "Ana", false, true));
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Dentro, b.V.Invitado, "dentro");
            b.Juego.AlMenu();
            b.Juego.Foto.Modo = "END_LEVEL";
            b.Paso(0.3);
            b.Paso(ModeloLan.SegundosParaDecidirSalida + 0.2);
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "salió él: el aviso de antes de entrar no cuenta");
            Afirmar.Igual(Textos.SalisteDeLaPartida, b.V.Mensaje, "saliste");
        }

        private static void AnfitrionRedEnLaPrision()
        {
            Banco b = new Banco();
            b.M.Crear();
            int lecturas = b.Red.Lecturas;
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Paso(ModeloLan.SegundosEntreBusquedasDeRed + 1);
            b.Paso(ModeloLan.SegundosEntreBusquedasDeRed + 1);
            Afirmar.Igual(lecturas, b.Red.Lecturas, "en la prisión no se recorre la red sola (se hace en el hilo del juego)");
            b.Juego.AlMenu();
            b.Paso(0.3);
            Afirmar.Igual(lecturas + 1, b.Red.Lecturas, "de vuelta en el menú, se pone al día");
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.M.Ejecutar(TipoAccion.BuscarOtraVez);
            Afirmar.Igual(lecturas + 2, b.Red.Lecturas, "a petición del jugador, sí");
        }

        private static void AnfitrionCrear()
        {
            Banco b = new Banco();
            Afirmar.Igual(EstadoAnfitrion.Apagada, b.V.Anfitrion, "apagada al empezar");
            Afirmar.Igual(Textos.ApagadaTitulo, b.V.Titulo, "título apagada");
            Afirmar.Igual(TipoAccion.Crear, b.V.Acciones[0].Accion, "el botón es Crear");
            Afirmar.Cierto(!b.V.ModoLanActivo && b.Juego.Ordenes.Count == 0, "apagado: el juego no se toca");
            b.M.Ejecutar(TipoAccion.Crear);
            Afirmar.Igual("Arrancar 5055", b.Servidor.Llamadas[0], "servidor en el puerto de siempre");
            Afirmar.Igual(Banco.Version, b.Servidor.VersionJuego, "versión del juego al servidor");
            Afirmar.Igual(Banco.Mod, b.Servidor.VersionMod, "versión del mod al servidor");
            Afirmar.Igual("ActivarLan 127.0.0.1:5055", b.Juego.Ordenes[0], "modo LAN hacia el propio PC, nunca localhost");
            Afirmar.Igual(EstadoAnfitrion.Encendida, b.V.Anfitrion, "encendida");
            Afirmar.Igual(RolLan.Anfitrion, b.V.Rol, "rol");
            Afirmar.Cierto(b.V.ModoLanActivo, "modo LAN");
            Afirmar.Igual(Textos.EncendidaTitulo, b.V.Titulo, "título encendida");
            Afirmar.Igual("100.101.102.103", b.V.Direcciones[0].Texto, "la de la VPN primero, sin puerto");
            // Textos de la 2.ª versión de DISENO-PANEL.md («Estados y sus textos», fila Encendida y fila Nadie aún).
            Afirmar.Igual("DICTA ESTA DIRECCIÓN A TUS AMIGOS · ENCENDIDA", b.V.Titulo, "título del diseño");
            Afirmar.Igual("Por tu VPN (Tailscale) · sirve desde cualquier casa. Ahora entra en JUGAR, elige prisión y empieza la partida. Tus amigos entran solos mientras juegas.",
                          b.V.Texto, "texto: la red de la dirección y qué hacer ahora");
            Afirmar.Cierto(b.V.PuertoEsElDeSiempre, "puerto de siempre: no se enseña");
            Afirmar.Igual("EN LA PARTIDA · 1 DE 4", b.V.PasoTitulo, "nadie aún: 1 de 4");
            Afirmar.Igual("Aún no ha entrado nadie. Dicta tu dirección y espera, o elige ya la prisión: entran igual.", b.V.PasoTexto, "nadie aún");
            Afirmar.Igual(TipoAccion.ElegirPrision, b.V.Acciones[0].Accion, "foco en Elegir prisión");
            Afirmar.Igual("Elegir prisión", b.V.Acciones[0].Texto, "botón 1 del diseño");
            Afirmar.Igual("Copiar dirección", b.V.Acciones[1].Texto, "botón 2 del diseño");
            Afirmar.Igual(TipoAccion.CopiarDireccion, b.V.Acciones[1].Accion, "copiar");
            Afirmar.Igual("Cerrar partida LAN", b.V.Acciones[b.V.Acciones.Count - 1].Texto, "botón 3 del diseño");
            b.M.Ejecutar(TipoAccion.CopiarDireccion);
            Afirmar.Igual("100.101.102.103", b.Portapapeles.Texto, "el botón copia la dirección principal");
            b.M.Ejecutar(TipoAccion.Crear);
            Afirmar.Igual(1, b.Servidor.Llamadas.Count, "crear dos veces no abre otro servidor");
            // El jugador crea la partida en el menú del juego: hay sala.
            b.Juego.EnSala("0_Ana-R1", "START_LEVEL_LOAD", new JugadorJuego(1, "Ana", true, false));
            b.Paso(0.3);
            Afirmar.Cierto(b.V.PartidaCreada, "partida creada");
            Afirmar.Igual("EN LA PARTIDA · 1 DE 4", b.V.PasoTitulo, "1 de 4");
            Afirmar.Cierto(b.V.PasoTexto == null, "con la prisión elegida ya no se dice «elige ya la prisión»");
            Afirmar.Igual("Por tu VPN (Tailscale) · sirve desde cualquier casa", b.V.Texto, "con sala: solo la red de la dirección");
        }

        private static void AnfitrionPuertoOcupado()
        {
            Banco b = new Banco();
            b.Servidor.Fallo = SocketError.AddressAlreadyInUse;
            b.M.Crear();
            Afirmar.Igual(EstadoAnfitrion.NoSePudo, b.V.Anfitrion, "no se pudo");
            Afirmar.Igual(5055, b.V.PuertoQueFallo, "el puerto");
            Afirmar.Igual(Textos.NoSePudoTitulo, b.V.Titulo, "título");
            // CAMBIO DE REQUISITO (misma decisión C3): el texto ya no dice «prueba otra vez», que dejó de ser un botón aquí.
            Afirmar.Igual("Otro programa está usando el puerto 5055. Usa otro puerto, o cancela y cierra ese programa.", b.V.Texto, "texto del diseño");
            Afirmar.Contiene("5056", b.V.Causa, "la causa dice que son dos puertos");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "el juego no se toca si no hay servidor");
            // CAMBIO DE REQUISITO (C3 de la revisión de las fases 2 y 3, 28-nov, decisión del coordinador): antes «Probar
            // otra vez · Usar otro puerto», que vuelven a arrancar los dos y dejaban el diálogo modal sin salida. Con el
            // puerto ocupado, «Usar otro puerto · Cancelar» (el diálogo del juego no reparte tres botones). Lo detalla P50.
            Afirmar.Igual(TipoAccion.UsarOtroPuerto, b.V.Acciones[0].Accion, "usar otro puerto");
            Afirmar.Igual(TipoAccion.Cancelar, b.V.Acciones[1].Accion, "cancelar");
            b.Servidor.Fallo = SocketError.AccessDenied;
            b.M.Ejecutar(TipoAccion.ProbarOtraVez);
            Afirmar.Contiene("reservado", b.V.Texto, "puerto reservado por Windows (Hyper-V)");
            b.Servidor.Fallo = null;
            b.M.Ejecutar(TipoAccion.UsarOtroPuerto);
            Afirmar.Igual("Arrancar 5057", b.Servidor.Llamadas[b.Servidor.Llamadas.Count - 1], "otro puerto: +2 (el servidor usa dos)");
            Afirmar.Igual(EstadoAnfitrion.Encendida, b.V.Anfitrion, "encendida en 5057");
            Afirmar.Cierto(!b.V.PuertoEsElDeSiempre, "puerto distinto: se enseña");
            Afirmar.Igual("100.101.102.103:5057", b.V.Direcciones[0].Texto, "la dirección lleva el puerto");
            Afirmar.Igual("ActivarLan 127.0.0.1:5057", b.Juego.Ordenes[0], "modo LAN al puerto nuevo");
            Afirmar.Igual(5057, b.Config.Puerto, "el puerto nuevo se guarda");
            b.M.CambiarPuerto(80);
            Afirmar.Igual(Textos.PuertoDelAnfitrionNoValido, b.V.Mensaje, "puerto bajo no vale");
        }

        private static void AnfitrionJugadores()
        {
            Banco b = new Banco();
            b.M.Crear();
            b.Juego.EnSala("0_Ana-R1", "IN_LEVEL", new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, null, false, false));
            b.Paso(0.3);
            Afirmar.Igual(2, b.V.Jugadores.Count, "dos");
            Afirmar.Cierto(b.V.Jugadores[0].EsTu, "tú primero");
            Afirmar.Igual(EstadoJugador.Entrando, b.V.Jugadores[1].Estado, "el invitado aún entrando");
            Afirmar.Igual(Textos.UnJugador, b.V.Jugadores[1].Nombre, "sin nombre aún");
            Afirmar.Igual(0, b.V.Avisos.Count, "sin aviso hasta que entra");
            Afirmar.Igual("EN LA PARTIDA · 2 DE 4", b.V.PasoTitulo, "2 de 4");
            b.Juego.EnSala("0_Ana-R1", "IN_LEVEL", new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, "Bea", false, true));
            b.Paso(0.3);
            Afirmar.Igual(EstadoJugador.Dentro, b.V.Jugadores[1].Estado, "dentro");
            Afirmar.Igual("Dentro", b.V.Jugadores[1].EstadoTexto, "en palabras");
            Afirmar.Igual("Bea ha entrado en la partida", b.V.Avisos[0].Texto, "aviso de entrada");
            b.Paso(0.3);
            Afirmar.Igual(1, b.V.Avisos.Count, "el aviso no se repite");
            b.Juego.EnSala("0_Ana-R1", "IN_LEVEL", new JugadorJuego(1, "Ana", true, true));
            b.Paso(0.3);
            Afirmar.Igual("Bea ha salido de la partida", b.V.Avisos[1].Texto, "aviso de salida");
            Afirmar.Igual(0, b.V.InvitadosDentro, "nadie");
        }

        private static void AnfitrionCerrar()
        {
            Banco b = new Banco();
            b.M.Crear();
            b.Juego.EnSala("0_Ana-R1", "IN_LEVEL", new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, "Bea", false, true), new JugadorJuego(3, "Caro", false, false));
            b.Paso(0.3);
            b.M.Ejecutar(TipoAccion.CerrarPartida);
            Afirmar.Cierto(b.V.PidiendoConfirmarCierre, "pide confirmación");
            Afirmar.Igual(Textos.CerrarTitulo, b.V.Titulo, "título");
            Afirmar.Igual("Bea y 1 amigo más saldrán de la partida.", b.V.Texto, "texto del diseño");
            Afirmar.Igual(TipoAccion.SeguirJugando, b.V.Acciones[0].Accion, "el foco nace en Seguir jugando");
            Afirmar.Cierto(b.Servidor.EnMarcha, "aún no cierra");
            b.M.Ejecutar(TipoAccion.SeguirJugando);
            Afirmar.Cierto(!b.V.PidiendoConfirmarCierre && b.Servidor.EnMarcha, "sigue jugando");
            b.M.Ejecutar(TipoAccion.CerrarPartida);
            b.M.Ejecutar(TipoAccion.ConfirmarCerrar);
            // «Cerrar la partida LAN es volver a LOCAL» (DISENO-PANEL.md): el anfitrión sigue en su prisión.
            Afirmar.Igual(1, b.Juego.Cuenta("VolverALocal"), "la prisión vuelve a LOCAL, como PAUSA → MODO → LOCAL");
            Afirmar.Igual(0, b.Juego.Cuenta("Salir"), "el anfitrión no sale de su prisión");
            Afirmar.Cierto(!b.Servidor.EnMarcha, "servidor parado");
            Afirmar.Igual(EstadoAnfitrion.Apagada, b.V.Anfitrion, "apagada");
            Afirmar.Igual(0, b.Juego.Cuenta("DesactivarLan"), "con la sala aún en pie, el LAN no se apaga a mitad del cambio");
            b.Juego.SinRed();
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "ya en local y quieto en la prisión, se apaga");
            Afirmar.Cierto(!b.V.ModoLanActivo, "modo LAN apagado");
            // Sin invitados: cierra a la primera y apaga ya (está en su prisión, ya en local).
            b.M.Crear();
            b.M.Ejecutar(TipoAccion.CerrarPartida);
            Afirmar.Cierto(!b.Servidor.EnMarcha && !b.V.ModoLanActivo, "cerrar sin gente: directo");
            Afirmar.Igual(2, b.Juego.Cuenta("DesactivarLan"), "apagado al momento");
            // Al cerrar el juego, se para todo.
            b.M.Crear();
            b.M.AlSalirDelJuego();
            Afirmar.Cierto(!b.Servidor.EnMarcha && !b.Juego.LanActivo, "al salir del juego no queda nada");
        }

        private static void AnfitrionSinVpnYCopiar()
        {
            Banco b = new Banco();
            b.Red.Lista.RemoveAt(1); // sin Tailscale
            b.M.Crear();
            Afirmar.Cierto(b.V.SinVpn, "sin VPN");
            Afirmar.Igual(Textos.SinVpnTexto, b.V.Texto, "texto del diseño");
            bool hayBuscar = false;
            foreach (AccionVista a in b.V.Acciones) if (a.Accion == TipoAccion.BuscarOtraVez) hayBuscar = true;
            Afirmar.Cierto(hayBuscar, "botón Buscar otra vez");
            int lecturas = b.Red.Lecturas;
            b.Red.Lista.Add(new InterfazLocal("Tailscale", "Tailscale Tunnel", "Unknown", "100.101.102.103"));
            b.Paso(1);
            Afirmar.Igual(lecturas, b.Red.Lecturas, "no se vuelve a mirar la red en cada fotograma");
            b.M.Ejecutar(TipoAccion.BuscarOtraVez);
            Afirmar.Cierto(!b.V.SinVpn, "la VPN aparece al buscar otra vez");
            b.Paso(ModeloLan.SegundosEntreBusquedasDeRed + 0.1);
            Afirmar.Cierto(b.Red.Lecturas > lecturas + 1, "y sola cada 15 s");
            Afirmar.Cierto(b.M.CopiarDireccion(null), "copiar la principal");
            Afirmar.Igual("100.101.102.103", b.Portapapeles.Texto, "copia la de la VPN");
            Afirmar.Igual("Dirección copiada: 100.101.102.103", b.V.Mensaje, "mensaje");
            b.Paso(ModeloLan.SegundosMensaje + 0.5);
            Afirmar.Cierto(b.V.Mensaje == null, "el mensaje se va solo");
            b.M.CopiarDireccion("192.168.1.20");
            Afirmar.Igual("192.168.1.20", b.Portapapeles.Texto, "copiar otra");
        }

        private static void InvitadoNoResponde()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            Afirmar.Igual(EstadoInvitado.Conectando, b.V.Invitado, "conectando");
            Afirmar.Igual("LLAMANDO A 100.64.1.2", b.V.Titulo, "título");
            Afirmar.Igual(1, b.Consultor.Pedidos.Count, "una consulta");
            Afirmar.Igual("100.64.1.2", b.Consultor.Ultimo.Ip, "a esa ip");
            Afirmar.Igual(5055, b.Consultor.Ultimo.Puerto, "puerto de siempre");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "preguntar no toca el juego");
            Afirmar.Igual("100.64.1.2", b.Config.UltimaDireccion, "se recuerda la dirección");
            // Requisito cambiado por el dueño (bloque V, 27-nov): «rechazada» es «no le dejan»; «sin respuesta», tras 3 intentos.
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            Afirmar.Igual(EstadoInvitado.NoLeDejan, b.V.Invitado, "su PC corta: no le dejan");
            Afirmar.Igual("100.64.1.2 NO TE DEJA ENTRAR", b.V.Titulo, "título del diseño");
            Afirmar.Igual(Textos.NoLeDejanTexto, b.V.Texto, "texto del diseño");
            Afirmar.Igual(Textos.CausaRechazada, b.V.Causa, "causa: el PC está, la partida no");
            Afirmar.Igual(TipoAccion.ProbarOtraVez, b.V.Acciones[0].Accion, "probar otra vez");
            b.M.Ejecutar(TipoAccion.ProbarOtraVez);
            Afirmar.Igual(2, b.Consultor.Pedidos.Count, "otra consulta");
            for (int i = 0; i < ModeloLan.IntentosAlConectar; i++) b.Responder(Banco.Fallo(ResultadoConsulta.SinRespuesta, false));
            Afirmar.Igual(EstadoInvitado.NoResponde, b.V.Invitado, "no responde");
            Afirmar.Igual("NO RESPONDE NADIE EN 100.64.1.2", b.V.Titulo, "título del diseño");
            Afirmar.Igual(Textos.SinRespuestaTexto, b.V.Texto, "texto del diseño");
            Afirmar.Igual(Textos.CausaSinRespuesta, b.V.Causa, "causa: no contesta nada");
            int pedidos = b.Consultor.Pedidos.Count;
            b.Paso(30);
            Afirmar.Igual(pedidos, b.Consultor.Pedidos.Count, "un «no responde» no reintenta solo");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "el juego sigue sin tocar");
            b.M.UnirseUltima();
            Afirmar.Igual("100.64.1.2", b.Consultor.Ultimo.Ip, "F8: unirse a la última");
        }

        private static void InvitadoOtraVersion()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, "9.9.0", "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.OtraVersion, b.V.Invitado, "otra versión");
            Afirmar.Cierto(b.V.DifiereMod && !b.V.DifiereJuego, "difiere el mod");
            Afirmar.Igual(Textos.VersionesModTitulo, b.V.Titulo, "título");
            Afirmar.Igual("Tú tienes el mod " + Banco.Mod + " y Ana el 9.9.0. Instala el 9.9.0 y vuelve a entrar.", b.V.Texto, "texto del diseño (2.ª versión)");
            Afirmar.Igual("9.9.0", b.V.VersionModAnfitrion, "versión del anfitrión");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "no entra");

            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info("Escapists2_Desktop_Crossplay_Final_1.0.999999", Banco.Mod, "Ana"));
            Afirmar.Cierto(b.V.DifiereJuego, "difiere el juego");
            Afirmar.Igual(Textos.VersionesJuegoTitulo, b.V.Titulo, "título juego");
            Afirmar.Contiene("1.0.666175", b.V.Texto, "mi versión");
            Afirmar.Contiene("1.0.999999", b.V.Texto, "la suya");

            // Servidor sin versión propia (consola) pero la sala es de otra versión: se ve por su 220.
            b.M.Unirse("100.64.1.2");
            SalaConsultada vieja = Banco.Sala("0_Ana-R1", 1, 40);
            vieja.VersionApp = "Escapists2_Desktop_Crossplay_Final_1.0.555555_1.81b1";
            b.Responder(Banco.Info(null, null, null, vieja));
            Afirmar.Cierto(b.V.DifiereJuego, "difiere por la sala");
            Afirmar.Igual("Escapists2_Desktop_Crossplay_Final_1.0.555555", b.V.VersionJuegoAnfitrion, "sin el sufijo de PUN");

            // Un ServidorLan que no entiende la consulta (otra versión del mod) frente a otro programa.
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Fallo(ResultadoConsulta.NoEsPartidaLan, true));
            Afirmar.Igual(EstadoInvitado.OtraVersion, b.V.Invitado, "Photon sin consulta: otra versión del mod");
            Afirmar.Contiene(Textos.VersionDesconocida, b.V.Texto, "versión desconocida");
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Fallo(ResultadoConsulta.NoEsPartidaLan, false));
            Afirmar.Igual(EstadoInvitado.NoEsPartidaLan, b.V.Invitado, "otro programa");
            Afirmar.Igual("EN 100.64.1.2 NO HAY UNA PARTIDA LAN", b.V.Titulo, "título");
        }

        private static void InvitadoEsperaYEntra()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2:5057");
            Afirmar.Igual(5057, b.Consultor.Ultimo.Puerto, "puerto escrito");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "aún no hay partida");
            Afirmar.Igual("CONECTADO CON ANA", b.V.Titulo, "título del diseño (2.ª versión)");
            Afirmar.Igual("Aún no ha empezado la partida. Entrarás solo en cuanto empiece.", b.V.Texto, "texto del diseño (2.ª versión)");
            Afirmar.Igual(TipoAccion.DejarDeEsperar, b.V.Acciones[0].Accion, "dejar de esperar");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "esperando no toca el juego");
            b.Paso(1.0);
            Afirmar.Igual(1, b.Consultor.Pedidos.Count, "no vuelve a preguntar antes de 2 s");
            b.Paso(1.1);
            Afirmar.Igual(2, b.Consultor.Pedidos.Count, "pregunta otra vez a los 2 s");
            b.Paso(5);
            Afirmar.Igual(2, b.Consultor.Pedidos.Count, "una sola consulta en vuelo");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 14)));
            Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "la sala existe pero el anfitrión carga");
            Afirmar.Igual("Está cargando Centre Perks. Entrarás solo en cuanto empiece.", b.V.Texto, "cargando la prisión, traducida");
            Afirmar.Igual(0, b.Juego.Cuenta("Unirse"), "no entra mientras carga");
            b.Paso(2.1);
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entrando");
            Afirmar.Igual("ActivarLan 100.64.1.2:5057", b.Juego.Ordenes[0], "el modo LAN se enciende al entrar, hacia el anfitrión");
            Afirmar.Igual("Unirse 0_Ana-R1", b.Juego.Ordenes[1], "y entra por el flujo de invitación");
            Afirmar.Igual("ENTRANDO EN CENTRE PERKS", b.V.Titulo, "título");
            Afirmar.Igual("Partida de Ana · serás el jugador 2 de 4. Cargando la prisión. Tarda unos segundos.", b.V.Texto, "texto del diseño");
            Afirmar.Igual(0, b.V.Acciones.Count, "entrando no tiene botones");
            List<Reciente> r = b.Config.Recientes();
            Afirmar.Igual("100.64.1.2:5057", r[0].Direccion, "reciente");
            Afirmar.Igual("Ana", r[0].NombreAnfitrion, "con el anfitrión");
            Afirmar.Igual("Centre Perks", r[0].Prision, "y la prisión");
            b.Juego.Foto.Modo = "START_LEVEL_LOAD";
            b.Paso(5);
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "cargando");
            b.Paso(5);
            Afirmar.Igual(3, b.Consultor.Pedidos.Count, "entrando no pregunta");
            b.Juego.EnSala("0_Ana-R1", "IN_LEVEL", new JugadorJuego(2, "Yo", true, true), new JugadorJuego(1, "Ana", false, true));
            b.Juego.Foto.Prision = "Centre Perks";
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Dentro, b.V.Invitado, "dentro");
            Afirmar.Igual("PARTIDA LAN · 2 DE 4", b.V.Titulo, "marca de partida");
            Afirmar.Igual("Partida de Ana en Centre Perks.", b.V.Texto, "texto");
            Afirmar.Cierto(b.V.ModoLanActivo, "modo LAN encendido mientras juega");
            Afirmar.Igual("Ana ha entrado en la partida", b.V.Avisos[0].Texto, "el invitado también ve los avisos");
        }

        private static void InvitadoLlena()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 4, 40)));
            Afirmar.Igual(EstadoInvitado.Llena, b.V.Invitado, "llena");
            Afirmar.Igual("LA PARTIDA ESTÁ LLENA · 4 DE 4", b.V.Titulo, "título del diseño");
            Afirmar.Igual("Podrás entrar cuando salga alguien de la partida de Ana.", b.V.Texto, "texto del diseño");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "no entra");
            b.M.Ejecutar(TipoAccion.ProbarOtraVez);
            SalaConsultada cerrada = Banco.Sala("0_Ana-R1", 3, 40);
            cerrada.Abierta = false;
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", cerrada));
            Afirmar.Igual(EstadoInvitado.Llena, b.V.Invitado, "cerrada cuenta como llena");
            b.M.Ejecutar(TipoAccion.VolverAlMenu);
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "volver al menú");
            Afirmar.Igual(RolLan.Ninguno, b.V.Rol, "sin rol");
        }

        private static Banco Dentro()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Juego.EnSala("0_Ana-R1", "IN_LEVEL", new JugadorJuego(2, "Yo", true, true), new JugadorJuego(1, "Ana", false, true));
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Dentro, b.V.Invitado, "dentro (preparación)");
            return b;
        }

        private static void InvitadoSeCorta()
        {
            Banco b = Dentro();
            int pedidos = b.Consultor.Pedidos.Count;
            b.Juego.Foto.Conectado = false;
            b.Juego.Foto.EnSala = false;
            b.Juego.ErrorPendiente = "PhotonDisconnected";
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "se cortó");
            Afirmar.Igual(Textos.CortadaTitulo, b.V.Titulo, "título del diseño");
            Afirmar.Igual("Puede que Ana haya cerrado la partida o que se haya caído la VPN.", b.V.Texto, "texto del diseño");
            Afirmar.Igual(Textos.CausaCorteConexion, b.V.Causa, "causa en palabras");
            Afirmar.Igual(pedidos + 1, b.Consultor.Pedidos.Count, "consulta de diagnóstico");
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            Afirmar.Contiene(Textos.CausaCorteAnfitrionCerro, b.V.Causa, "el diagnóstico afina la causa");
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "sigue en «se cortó»");
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "sin red y quieto en la prisión («Seguir sin conexión»): LAN apagado ya");
            b.Juego.AlMenu();
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "y no se apaga dos veces");
            Afirmar.Igual(TipoAccion.VolverAEntrar, b.V.Acciones[0].Accion, "volver a entrar");
            b.M.Ejecutar(TipoAccion.VolverAEntrar);
            Afirmar.Igual(EstadoInvitado.Conectando, b.V.Invitado, "vuelve a llamar");
            Afirmar.Igual("100.64.1.2", b.Consultor.Ultimo.Ip, "a la misma dirección");

            // Echado por el anfitrión y corte durante la carga: causas distintas.
            b = Dentro();
            b.Juego.Foto.EnSala = false;
            b.Juego.ErrorPendiente = "Kicked";
            b.Paso(0.3);
            Afirmar.Igual(Textos.CausaCorteEchado, b.V.Causa, "echado");
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Juego.Foto.Modo = "START_LEVEL_LOAD";
            b.Paso(3);
            b.Juego.ErrorPendiente = "DisconnectedDuringLoad";
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "corte cargando");
            Afirmar.Igual(Textos.CausaCorteCargando, b.V.Causa, "causa: cargando");
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 3, 40)));
            b.Juego.ErrorPendiente = "InviteRoomFull";
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Llena, b.V.Invitado, "se llenó justo antes de entrar");
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Juego.Foto.Modo = "START_LEVEL_LOAD";
            b.Paso(ModeloLan.SegundosMaximoEntrando + 1);
            Afirmar.Igual(Textos.CausaCorteTardo, b.V.Causa, "tardó demasiado");
            Afirmar.Igual(1, b.Juego.Cuenta("Salir"), "y sale de la carga");
        }

        private static void InvitadoSaleSolo()
        {
            Banco b = Dentro();
            b.Juego.AlMenu();
            b.Juego.Foto.Modo = "END_LEVEL";
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Dentro, b.V.Invitado, "espera un poco por si llega un aviso");
            b.Paso(1.0);
            Afirmar.Igual(EstadoInvitado.Dentro, b.V.Invitado, "a 1,0 s de salir aún espera el aviso");
            b.Paso(0.7);
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "sin aviso: salió él");
            Afirmar.Igual(Textos.SalisteDeLaPartida, b.V.Mensaje, "mensaje");
            Afirmar.Igual(0, b.Juego.Cuenta("DesactivarLan"), "aún no en el menú");
            b.Juego.Foto.Modo = ModeloLan.ModoMenu;
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "LAN apagado en el menú");
            Afirmar.Igual(0, b.Juego.Cuenta("Salir"), "no hizo falta sacarlo");
        }

        private static void InvitadoCancelar()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            b.Paso(2.1);
            Pedido viejo = b.Consultor.Ultimo;
            b.M.Ejecutar(TipoAccion.DejarDeEsperar);
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "deja de esperar");
            b.M.RecibirConsulta(viejo.Id, Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "una respuesta tardía no le hace entrar");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "el juego no se tocó");
            b.Paso(10);
            Afirmar.Igual(2, b.Consultor.Pedidos.Count, "no sigue preguntando");

            // Cambia de dirección con una consulta en vuelo: la respuesta de la primera no vale para la segunda.
            b.M.Unirse("100.64.1.2");
            Pedido deA = b.Consultor.Ultimo;
            b.M.Unirse("100.64.9.9");
            b.M.RecibirConsulta(deA.Id, Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Conectando, b.V.Invitado, "la respuesta de 100.64.1.2 se ignora");
            Afirmar.Igual(0, b.Juego.Cuenta("Unirse"), "no entra en la partida de otra dirección");
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            Afirmar.Igual("100.64.9.9 NO TE DEJA ENTRAR", b.V.Titulo, "vale la de la segunda"); // bloque V: antes «NO RESPONDE NADIE EN …»
            int pedidos = b.Consultor.Pedidos.Count;

            // Bloque V: una de internet ya se admite (P37); la que no vale es la mal escrita.
            b.M.Unirse("0.0.0.0");
            Afirmar.Igual(EstadoInvitado.DireccionNoValida, b.V.Invitado, "dirección no válida");
            Afirmar.Igual(Textos.DireccionMalEscrita, b.V.Causa, "motivo");
            Afirmar.Igual(pedidos, b.Consultor.Pedidos.Count, "ni se pregunta");
            Afirmar.Igual("100.64.9.9", b.Config.UltimaDireccion, "una dirección mala no se recuerda");
            b.M.Unirse("");
            Afirmar.Igual(Textos.DireccionVacia, b.V.Causa, "vacía");
            // Cancelar estando dentro saca de la partida.
            b = Dentro();
            b.M.Cancelar();
            Afirmar.Igual(1, b.Juego.Cuenta("Salir"), "cancelar dentro sale de la partida");
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "inactivo");
        }

        private static void InvitadoEligeYFalla()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40), Banco.Sala("1_Ana-R2", 2, 13)));
            Afirmar.Igual(EstadoInvitado.Eligiendo, b.V.Invitado, "dos partidas: elegir");
            Afirmar.Igual(2, b.V.SalasParaElegir.Count, "las dos");
            Afirmar.Igual("Centre Perks", b.V.SalasParaElegir[0].Prision, "con su prisión");
            b.M.Elegir("0_Ana-R1");
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "elegida y lista: entra");
            Afirmar.Igual("Unirse 0_Ana-R1", b.Juego.Ordenes[1], "a la elegida");

            b = new Banco();
            b.Juego.UnirseDevuelve = false;
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "el juego no aceptó la invitación");
            Afirmar.Igual(Textos.CausaCorteNoEntro, b.V.Causa, "causa");
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "en el menú: LAN apagado al momento");

            // El flujo del juego se rinde sin aviso y vuelve al menú.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Paso(11);
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "vuelta al menú sin entrar");
        }

        private static void Identidad()
        {
            Banco b = new Banco();
            Afirmar.Igual("Nombre De Steam", b.V.Nombre, "el de Steam por defecto");
            Afirmar.Cierto(b.V.NombreDeSteam, "marcado como de Steam");
            b.M.Crear();
            Afirmar.Igual("Nombre De Steam", b.Juego.LanNombre, "al modo LAN va el nombre");
            Afirmar.Igual("LAN-a1b2c3d401020304", b.Juego.LanId, "y el id propio estable, no el SteamID");
            Afirmar.Igual("Nombre De Steam", b.Servidor.Nombre, "y al servidor (consulta)");
            Afirmar.Cierto(b.M.CambiarNombre("Ana, la, jefa de la prisión") == null, "nombre válido");
            Afirmar.Igual("Ana la jefa de l", b.V.Nombre, "limpio y a 16");
            Afirmar.Igual("CambiarIdentidad Ana la jefa de l", b.Juego.Ordenes[b.Juego.Ordenes.Count - 1], "en marcha, al juego");
            Afirmar.Igual("Ana la jefa de l", b.Servidor.Nombre, "y al servidor");
            Afirmar.Igual(Textos.NombreGuardado, b.V.Mensaje, "mensaje");
            Afirmar.Igual(Textos.NombreVacio, b.M.CambiarNombre("  "), "vacío no vale");
            Afirmar.Igual("Ana la jefa de l", b.V.Nombre, "se queda el anterior");
            Banco otro = new Banco();
            Afirmar.Igual("LAN-a1b2c3d401020304", otro.Config.Id, "mismo azar → mismo id (en el juego, azar de verdad por instalación)");
        }

        private static void AnfitrionSubeALinea()
        {
            Banco b = new Banco();
            b.M.Crear();
            b.Juego.Foto.Modo = "START_LEVEL_LOAD";
            b.Paso(0.3);
            Afirmar.Igual(0, b.Juego.Cuenta("PasarAEnLinea"), "no a mitad de la carga");
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;   // prisión en LOCAL (sin sala), eligiendo personaje
            b.Paso(0.3);
            Afirmar.Igual(0, b.Juego.Cuenta("PasarAEnLinea"), "con «Elige tu personaje» abierto, no");
            Afirmar.Igual(Textos.EligePersonajeTitulo, b.V.PasoTitulo, "elige tu personaje");
            b.Juego.Foto.Jugando = true;
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "jugando en la prisión local: pasa a en línea");
            Afirmar.Igual(Textos.SubiendoTitulo, b.V.PasoTitulo, "abriendo la partida");
            b.Paso(0.3);
            b.Paso(5);
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "una sola vez");
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true));
            b.Paso(0.3);
            Afirmar.Cierto(b.V.PartidaCreada, "hay sala");
            Afirmar.Igual("EN LA PARTIDA · 1 DE 4", b.V.PasoTitulo, "en la partida");
            // El jugador vuelve a LOCAL en la pausa: no se insiste.
            b.Juego.Foto.EnSala = false;
            b.Juego.Foto.Sala = null;
            b.Paso(0.3);
            b.Paso(40);
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "si elige LOCAL, se respeta");
            // Otra prisión: otra vez.
            b.Juego.AlMenu();
            b.Paso(0.3);
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Paso(0.3);
            Afirmar.Igual(2, b.Juego.Cuenta("PasarAEnLinea"), "nueva prisión, nuevo intento (Jugando sigue en verdadero)");

            // No se pudo pedir, o no llega sala en 30 s: lo dice y deja probar otra vez.
            b = new Banco();
            b.Juego.PasarAEnLineaDevuelve = false;
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;   // ya estaba jugando en local al crear (F7 en partida)
            b.Juego.Foto.Jugando = true;
            b.M.Crear();
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "crear con la prisión en marcha la abre enseguida");
            Afirmar.Igual(Textos.SubidaFallidaTitulo, b.V.PasoTitulo, "no se pudo");
            Afirmar.Igual(TipoAccion.ProbarOtraVez, b.V.Acciones[0].Accion, "probar otra vez");
            b.Juego.PasarAEnLineaDevuelve = true;
            b.M.Ejecutar(TipoAccion.ProbarOtraVez);
            b.Paso(0.3);
            Afirmar.Igual(2, b.Juego.Cuenta("PasarAEnLinea"), "reintento");
            Afirmar.Igual(Textos.SubiendoTitulo, b.V.PasoTitulo, "abriendo otra vez");
            b.Paso(ModeloLan.SegundosMaximoSubida + 1);
            Afirmar.Igual(Textos.SubidaFallidaTitulo, b.V.PasoTitulo, "sin sala en 30 s: no se pudo");
            Afirmar.Igual(2, b.Juego.Cuenta("PasarAEnLinea"), "sin reintentos solos");
            // Con la subida automática apagada (camino manual de la pausa), no se pide.
            b = new Banco();
            b.M.SubidaAutomatica = false;
            b.M.Crear();
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Juego.Foto.Jugando = true;
            b.Paso(1);
            Afirmar.Igual(0, b.Juego.Cuenta("PasarAEnLinea"), "subida automática apagada");
            // Apagada, nunca toca la partida local.
            b = new Banco();
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Juego.Foto.Jugando = true;
            b.Paso(1);
            Afirmar.Igual(0, b.Juego.Cuenta("PasarAEnLinea"), "sin partida LAN no se toca nada");
        }

        private static void Roles()
        {
            Banco b = new Banco();
            b.M.Crear();
            b.M.Unirse("100.64.1.2");
            Afirmar.Igual(Textos.CierraAntesTuPartida, b.V.Mensaje, "el anfitrión no se une");
            Afirmar.Igual(0, b.Consultor.Pedidos.Count, "ni pregunta");
            Afirmar.Igual(EstadoAnfitrion.Encendida, b.V.Anfitrion, "sigue encendida");

            b = new Banco();
            b.M.Unirse("100.64.1.2");
            // Bloque V: al llamar, una consulta perdida se repite; tres seguidas, «no responde».
            for (int i = 0; i < ModeloLan.IntentosAlConectar; i++) b.Paso(ModeloLan.SegundosMaximoConsulta + 0.5);
            Afirmar.Igual(EstadoInvitado.NoResponde, b.V.Invitado, "consultas perdidas = no responde");
            Afirmar.Igual(Textos.CausaSinRespuesta, b.V.Causa, "causa");
            // Un invitado que no pudo entrar puede pasar a anfitrión.
            b.M.Crear();
            Afirmar.Igual(RolLan.Anfitrion, b.V.Rol, "ahora anfitrión");
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "el invitado se olvida");
            b = Dentro();
            b.M.Crear();
            Afirmar.Igual(Textos.SalAntesDeLaPartida, b.V.Mensaje, "dentro de otra partida no se crea");
            Afirmar.Igual(0, b.Servidor.Llamadas.Count, "sin servidor");
        }
    }
}
