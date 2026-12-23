// Barrido de botones del 16-dic (docs\revision\20261216-botones-barrido.md): la regla del doble clic, sin juego. Lo que
// necesita Unity (el amarillo bajo el puntero, la selección suave con el ratón) lo comprueba el barrido en el juego real:
// pruebas\Interfaz\g_barrido_botones.py.
using System;
using EscapistsLAN.Logica;
using ServidorLan;

namespace PruebasPlugin
{
    internal static class PruebasBotones
    {
        public static void Registrar()
        {
            Programa.Registrar("P64 doble clic: el segundo clic tras cambiar la pantalla, quieto y a tiempo, no hace nada (B3)", SegundoClicIgnorado);
            Programa.Registrar("P65 doble clic: sin cambio de pantalla, moviéndose o pasado el tiempo, el segundo clic cuenta (B3)", SegundoClicQueCuenta);
            Programa.Registrar("P66 doble pulsación con el teclado: la segunda tras cambiar la pantalla no hace nada (auditoría 16-dic)", SegundaTeclaIgnorada);
            Programa.Registrar("P67 «SE CORTÓ LA CONEXIÓN» dice la causa que se sabe, no siempre «el anfitrión o la VPN» (auditoría 16-dic)", CorteConSuCausa);
            Programa.Registrar("P68 CANCELAR del juego al entrar: vuelve sin aviso, no acaba en «SE CORTÓ» (auditoría 16-dic)", CancelarDelJuegoAlEntrar);
            Programa.Registrar("P69 foco de un diálogo LAN con el teclado: el botón del diseño, no el Decline que pone el juego (barrido 17-dic)", FocoDelDialogo);
            Programa.Registrar("P70 diálogo LAN cuyo texto cambia: la misma caja, no se cierra ni se vuelve a abrir (revisión 17-dic)", MismaCajaOtroTexto);
            Programa.Registrar("P71 Esc en el hueco entre dos diálogos LAN: no hace nada (revisión 17-dic)", EscEnElHueco);
            Programa.Registrar("P72 Esc/B en un diálogo LAN: su botón de salida, una sola vez (decisión 17-dic)", EscEnLosDialogos);
            Programa.Registrar("P73 doble pulsación en una fila de RECIENTES: la segunda no llama (revisión 17-dic)", RecienteDobleIntro);
            Programa.Registrar("P74 primer clic tras el teclado en una caja LAN fuera de la pantalla LAN: cuenta (revisión 17-dic)", PrimerClicEnCajaLan);
        }

        private static void PrimerClicEnCajaLan()
        {
            Afirmar.Igual(true, PrimerClic.SeAdelanta(false, true, false, false, false, true), "botón de una caja LAN en la prisión: se adelanta");
            Afirmar.Igual(false, PrimerClic.SeAdelanta(false, true, false, false, false, false), "un botón del juego (o de una caja del juego): se queda como es");
            Afirmar.Igual(false, PrimerClic.SeAdelanta(false, false, false, false, false, false), "clic en nada: nada");
            Afirmar.Igual(true, PrimerClic.SeAdelanta(true, false, false, false, false, false), "con la pantalla LAN abierta, siempre");
            Afirmar.Igual(true, PrimerClic.SeAdelanta(false, true, true, false, false, false), "la ficha del menú");
            Afirmar.Igual(true, PrimerClic.SeAdelanta(false, true, false, true, false, false), "la opción LAN del selector de MODO");
            Afirmar.Igual(true, PrimerClic.SeAdelanta(false, true, false, false, true, false), "un botón propio de la pausa");
        }

        private static void RecienteDobleIntro()
        {
            // Intro en una fila de RECIENTES: pone la dirección y el foco salta a UNIRSE en la misma vista.
            Afirmar.Igual(true, DobleClic.CambiaLoDeDebajo(false, true, "LanReciente0", "LanUnirseYa"), "el foco saltó a otro botón: cambia lo de debajo");
            Afirmar.Igual(true, DobleClic.CambiaLoDeDebajo(true, false, "LanCrear", "LanCrear"), "otra pantalla: cambia");
            Afirmar.Igual(false, DobleClic.CambiaLoDeDebajo(false, false, "LanReciente0", "LanUnirseYa"), "la vista se rehízo sola (llega una partida): no es la pulsación");
            Afirmar.Igual(false, DobleClic.CambiaLoDeDebajo(false, true, "LanUnirseYa", "LanUnirseYa"), "escribir con el foco ya en UNIRSE: Intro sigue contando");
            Afirmar.Igual(false, DobleClic.CambiaLoDeDebajo(false, true, null, null), "con el ratón no hay selección: nada");

            // Con la regla de la tecla: la segunda pulsación, 120 ms después, cae en UNIRSE y no llama.
            DobleClic d = new DobleClic();
            Afirmar.Igual(false, d.ReboteDeTecla(30.0), "Intro en la fila");
            if (DobleClic.CambiaLoDeDebajo(false, true, "LanReciente0", "LanUnirseYa")) d.Cambio();
            Afirmar.Igual(true, d.ReboteDeTecla(30.12), "el segundo Intro no pulsa UNIRSE");
        }

        private static TipoAccion SalidaDe(DialogoLan d, string que)
        {
            Afirmar.Cierto(d != null, que + ": hay diálogo");
            Afirmar.Cierto(d.Salida >= 0 && d.Salida < d.Botones.Count, que + ": tiene salida (" + d.Salida + ")");
            return d.Botones[d.Salida].Accion;
        }

        private static void EscEnLosDialogos()
        {
            // La tabla del diseño (DISENO-PANEL.md, «Estados y sus textos»): Esc = el de cancelar o salir de cada diálogo.
            VistaLan cerrar = new VistaLan { Rol = RolLan.Anfitrion, Anfitrion = EstadoAnfitrion.Encendida, PidiendoConfirmarCierre = true, Titulo = "¿CERRAR?", Texto = "t" };
            Afirmar.Igual(TipoAccion.SeguirJugando, SalidaDe(PantallasLan.DialogoAnfitrion(cerrar), "¿CERRAR?"), "¿CERRAR LA PARTIDA LAN?: SEGUIR JUGANDO, nunca CERRAR PARTIDA");
            VistaLan dejar = new VistaLan { Rol = RolLan.Anfitrion, Anfitrion = EstadoAnfitrion.Encendida, PidiendoPermitir = "203.0.113.9" };
            DialogoLan dd = PantallasLan.DialogoPermitir(dejar);
            Afirmar.Igual(TipoAccion.NoDejarEntrar, SalidaDe(dd, "¿DEJAR ENTRAR?"), "¿DEJAR ENTRAR?: NO DEJARLE");
            Afirmar.Igual(0, dd.Salida, "que va a la izquierda");
            foreach (TipoAccion primero in new[] { TipoAccion.UsarOtroPuerto, TipoAccion.ProbarOtraVez })
            {
                VistaLan no = new VistaLan { Rol = RolLan.Anfitrion, Anfitrion = EstadoAnfitrion.NoSePudo, Titulo = "NO SE PUDO", Texto = "t" };
                no.Acciones.Add(new AccionVista("x", primero));
                no.Acciones.Add(new AccionVista("Cancelar", TipoAccion.Cancelar));
                Afirmar.Igual(TipoAccion.Cancelar, SalidaDe(PantallasLan.DialogoAnfitrion(no), "NO SE PUDO"), "NO SE PUDO con " + primero + ": CANCELAR");
            }
            // Los del invitado, con los botones que pone el modelo de verdad.
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            Afirmar.Igual(TipoAccion.Cancelar, SalidaDe(PantallasLan.DialogoInvitado(b.V), "LLAMANDO A"), "LLAMANDO A…: CANCELAR");
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            Afirmar.Igual(EstadoInvitado.NoLeDejan, b.V.Invitado, "no le dejan (preparación)");
            Afirmar.Igual(TipoAccion.CambiarDireccion, SalidaDe(PantallasLan.DialogoInvitado(b.V), "NO TE DEJA ENTRAR"), "NO TE DEJA ENTRAR: CAMBIAR DIRECCIÓN, nunca PROBAR OTRA VEZ");
            b = Dentro();
            b.Juego.Foto.EnSala = false;
            b.Juego.ErrorPendiente = "Kicked";
            b.Paso(0.3);
            b.Juego.AlMenu();
            b.Paso(0.3);
            Afirmar.Igual(TipoAccion.SalirAlMenu, SalidaDe(PantallasLan.DialogoInvitado(b.V), "SE CORTÓ"), "SE CORTÓ: SALIR AL MENÚ, nunca VOLVER A ENTRAR");
            // Cualquier otro diálogo con estos botones: ninguno que siga adelante es salida.
            foreach (TipoAccion a in new[] { TipoAccion.ProbarOtraVez, TipoAccion.UsarOtroPuerto, TipoAccion.VolverAEntrar, TipoAccion.DejarEntrar, TipoAccion.ConfirmarCerrar, TipoAccion.Crear })
                Afirmar.Igual(false, PantallasLan.EsSalida(a), a + " no es una salida");
            foreach (TipoAccion a in new[] { TipoAccion.Cancelar, TipoAccion.SeguirJugando, TipoAccion.NoDejarEntrar, TipoAccion.CambiarDireccion, TipoAccion.VolverAlMenu, TipoAccion.DejarDeEsperar, TipoAccion.SalirAlMenu })
                Afirmar.Igual(true, PantallasLan.EsSalida(a), a + " es una salida");

            // Solo con una caja LAN propia a la vista, fuera del hueco y con salida.
            Afirmar.Igual(true, TeclaAtras.PulsaLaSalida(true, false, 1), "caja propia a la vista: pulsa la salida");
            Afirmar.Igual(false, TeclaAtras.PulsaLaSalida(false, false, 1), "un diálogo del juego (o ninguno): se queda como es");
            Afirmar.Igual(false, TeclaAtras.PulsaLaSalida(true, true, 1), "en el hueco: nada");
            Afirmar.Igual(false, TeclaAtras.PulsaLaSalida(true, false, -1), "sin salida: nada");
            // Y solo si es la caja de arriba (segunda revisión del 17-dic, nuevo-esc-actua-bajo-dialogo-del-juego).
            Afirmar.Igual(true, TeclaAtras.CajaArriba(true, 0), "sola y con el foco: es la de arriba");
            Afirmar.Igual(true, TeclaAtras.CajaArriba(false, 0), "sola, sin selección (el ratón fuera): es la de arriba");
            Afirmar.Igual(false, TeclaAtras.CajaArriba(false, 1), "un aviso del juego encima, con el foco: el Esc es para él");
            Afirmar.Igual(true, TeclaAtras.CajaArriba(true, 1), "la caja LAN salió después del aviso: el juego la enfocó, es la de arriba");

            // Un Esc es una acción: el segundo de una doble pulsación no saca además de la pantalla de detrás.
            TeclaAtras t = new TeclaAtras();
            t.SalioDeUnDialogo(20.0);
            Afirmar.Igual(false, t.AtrasPermitido(false, 20.12), "el segundo Esc, 120 ms después: nada");
            Afirmar.Igual(true, t.AtrasPermitido(false, 20.0 + DobleClic.Ventana), "pasado medio segundo, Esc vuelve atrás");
            t.SalioDeUnDialogo(100.0);
            Afirmar.Igual(true, t.AtrasPermitido(false, 4.0), "con el reloj hacia atrás Esc no se queda muerto");
            // Lo mismo para la pausa de la prisión (Parches: el segundo Esc no la cierra ni la abre).
            TeclaAtras p = new TeclaAtras();
            Afirmar.Igual(false, p.RecienSalido(3.0), "sin Esc en un diálogo, la pausa responde");
            p.SalioDeUnDialogo(50.0);
            Afirmar.Igual(true, p.RecienSalido(50.0), "en el mismo instante");
            Afirmar.Igual(true, p.RecienSalido(50.12), "el segundo Esc, 120 ms después: la pausa no lo ve");
            Afirmar.Igual(false, p.RecienSalido(50.0 + DobleClic.Ventana), "pasado medio segundo, Esc vuelve a cerrar la pausa");
            Afirmar.Igual(false, p.RecienSalido(49.0), "con el reloj hacia atrás no se traga nada");
        }

        private static void EscEnElHueco()
        {
            // El hueco: un diálogo pedido, sin caja a la vista y dentro del tope (respiro de 0,6 s + 1 s).
            Afirmar.Igual(true, TeclaAtras.EnCamino(true, false, 10.0, 11.6), "pedido y sin caja: en camino");
            Afirmar.Igual(false, TeclaAtras.EnCamino(true, true, 10.0, 11.6), "con la caja a la vista ya no");
            Afirmar.Igual(false, TeclaAtras.EnCamino(false, false, 10.0, 11.6), "sin diálogo pedido, nada en camino");
            Afirmar.Igual(false, TeclaAtras.EnCamino(true, false, 11.6, 11.6), "pasado el tope la pantalla vuelve a responder");

            TeclaAtras t = new TeclaAtras();
            Afirmar.Igual(false, t.AtrasPermitido(true, 10.0), "Esc en el hueco: nada (no corta al invitado)");
            Afirmar.Igual(true, t.AtrasPermitido(false, 10.0), "sin hueco, Esc vuelve atrás como siempre");
        }

        private static void MismaCajaOtroTexto()
        {
            // Nada puesto y nada pedido, o lo mismo: no se toca.
            Afirmar.Igual(CambioDialogo.Igual, PantallasLan.Comparar(null, null, null), "sin diálogo");

            // «SE CORTÓ» sin anfitrión que conteste: la consulta de diagnóstico se rinde y su texto se suma a la causa.
            Banco b = Dentro();
            b.Juego.Foto.Conectado = false;
            b.Juego.Foto.EnSala = false;
            b.Juego.ErrorPendiente = "PhotonDisconnected";
            b.Paso(0.3);
            b.Juego.AlMenu();
            b.Paso(0.3);
            DialogoLan antes = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "se cortó (preparación)");
            Afirmar.Igual(CambioDialogo.Igual, PantallasLan.Comparar(antes.Clave, antes.Texto, PantallasLan.DialogoInvitado(b.V)), "sin novedad: nada");
            b.Responder(Banco.Fallo(ResultadoConsulta.SinRespuesta, false));
            DialogoLan despues = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Contiene(Textos.CausaCorteAnfitrionCerro, despues.Texto, "llegó el diagnóstico");
            Afirmar.Igual(CambioDialogo.Texto, PantallasLan.Comparar(antes.Clave, antes.Texto, despues), "SE CORTÓ con el diagnóstico: solo el texto");
            // Salir al menú: el diálogo se va (otra cosa, no un texto).
            b.M.Ejecutar(TipoAccion.SalirAlMenu);
            Afirmar.Igual(CambioDialogo.Otro, PantallasLan.Comparar(despues.Clave, despues.Texto, PantallasLan.DialogoInvitado(b.V)), "sin diálogo: se cierra");

            // Otro estado con el mismo texto sí es otra caja: los botones o el título cambian.
            DialogoLan x = new DialogoLan { Titulo = "T", Texto = "igual" };
            DialogoLan y = new DialogoLan { Titulo = "T", Texto = "igual" };
            x.Clave = "NoResponde|T|ProbarOtraVez|CambiarDireccion";
            y.Clave = "NoLeDejan|T|ProbarOtraVez|CambiarDireccion";
            Afirmar.Igual(CambioDialogo.Otro, PantallasLan.Comparar(x.Clave, x.Texto, y), "otro estado: otra caja");

            // «¿CERRAR LA PARTIDA LAN?»: si sale uno de los invitados con la pregunta abierta, cambia la cuenta del texto, no
            // la pregunta (el mismo fallo que «SE CORTÓ»: cerraba la caja y el foco volvía a SEGUIR JUGANDO).
            VistaLan v1 = new VistaLan { Rol = RolLan.Anfitrion, Anfitrion = EstadoAnfitrion.Encendida, PidiendoConfirmarCierre = true, Titulo = "¿CERRAR?", Texto = "Ana y 2 amigos más saldrán." };
            VistaLan v2 = new VistaLan { Rol = RolLan.Anfitrion, Anfitrion = EstadoAnfitrion.Encendida, PidiendoConfirmarCierre = true, Titulo = "¿CERRAR?", Texto = "Ana y 1 amigo más saldrán." };
            DialogoLan c1 = PantallasLan.DialogoAnfitrion(v1), c2 = PantallasLan.DialogoAnfitrion(v2);
            Afirmar.Igual(CambioDialogo.Texto, PantallasLan.Comparar(c1.Clave, c1.Texto, c2), "¿CERRAR? con otra cuenta: solo el texto");
        }

        private static void FocoDelDialogo()
        {
            object probar = "Confirm", cambiar = "Decline";

            // Sale con el teclado mandando: el juego ya puso el foco en Decline (T17DialogBox.Focus). Va el del diseño.
            FocoDialogo f = new FocoDialogo();
            f.Mostrado();
            Afirmar.Igual(true, f.Pendiente, "el diálogo espera su foco");
            Afirmar.Igual(true, f.PonerElDelDiseno(cambiar), "el Decline del juego no cuenta como elegido: PROBAR OTRA VEZ");
            Afirmar.Igual(false, f.Pendiente, "puesto una vez");

            // Sale con el ratón y el puntero pasa por CAMBIAR DIRECCIÓN: al tocar una tecla, el juego deja ahí la selección y
            // se respeta (B2).
            f.Mostrado();
            f.ConRaton(null);
            f.ConRaton(cambiar);
            f.ConRaton(null); // el puntero sale del botón: sigue siendo el último que tocó
            Afirmar.Igual(false, f.PonerElDelDiseno(cambiar), "la selección que dejó el puntero se respeta");

            // Sale con el ratón y el puntero no toca ningún botón: al tocar una tecla, el juego pone la última selección
            // pedida (el Decline de su Focus). Va el del diseño.
            f.Mostrado();
            f.ConRaton(null);
            Afirmar.Igual(true, f.PonerElDelDiseno(cambiar), "sin tocar nada con el puntero: PROBAR OTRA VEZ");

            // El puntero tocó PROBAR OTRA VEZ pero la selección quedó en otro: no se respeta.
            f.Mostrado();
            f.ConRaton(probar);
            Afirmar.Igual(true, f.PonerElDelDiseno(cambiar), "la selección no es la del puntero: el del diseño");

            // Lo tocado en un diálogo no pasa al siguiente (uno sustituye a otro sin llegar a poner el foco).
            f.Mostrado();
            f.ConRaton(cambiar);
            f.Mostrado();
            Afirmar.Igual(true, f.PonerElDelDiseno(cambiar), "un diálogo nuevo empieza sin nada tocado");

            // El diálogo se va sin poner el foco: ya no espera, y lo tocado se olvida.
            f.Mostrado();
            f.ConRaton(cambiar);
            f.Olvidar();
            Afirmar.Igual(false, f.Pendiente, "olvidado: no espera foco");
            f.ConRaton(cambiar); // sin diálogo pendiente no se apunta
            f.Mostrado();
            Afirmar.Igual(true, f.PonerElDelDiseno(cambiar), "lo tocado sin diálogo no cuenta");
        }

        private static void SegundaTeclaIgnorada()
        {
            DobleClic d = new DobleClic();
            Afirmar.Igual(false, d.ReboteDeTecla(10.0), "Espacio en CERRAR PARTIDA LAN");
            d.Cambio(); // vuelve el inicio: el foco cae en CREAR PARTIDA
            Afirmar.Igual(true, d.ReboteDeTecla(10.15), "el segundo Espacio, 150 ms después, no crea otra partida");
            Afirmar.Igual(true, d.ReboteDeTecla(10.3), "ni un tercero dentro del mismo medio segundo");
            Afirmar.Igual(false, d.ReboteDeTecla(10.0 + DobleClic.Ventana), "pasado el medio segundo ya es una pulsación pensada");

            // En la misma vista cada pulsación cuenta: dos cifras seguidas en el teclado de la dirección.
            DobleClic e = new DobleClic();
            Afirmar.Igual(false, e.ReboteDeTecla(1.0), "tecla 1");
            Afirmar.Igual(false, e.ReboteDeTecla(1.1), "tecla 1 otra vez");

            // Ratón y teclado llevan registros separados: un clic que cambió la pantalla no se come la tecla siguiente.
            DobleClic f = new DobleClic();
            Afirmar.Igual(false, f.Rebote(5.0, 100, 100), "clic en UNIRSE");
            f.Cambio();
            Afirmar.Igual(false, f.ReboteDeTecla(5.1), "la primera tecla tras un clic cuenta");

            // Un reloj que va hacia atrás no deja el teclado muerto.
            DobleClic g = new DobleClic();
            g.ReboteDeTecla(100.0);
            g.Cambio();
            Afirmar.Igual(false, g.ReboteDeTecla(4.0), "con el reloj hacia atrás no hay rebote");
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

        private static void CorteConSuCausa()
        {
            // Echado por el anfitrión: lo dice, no que «puede que Ana haya cerrado la partida».
            Banco b = Dentro();
            b.Juego.Foto.EnSala = false;
            b.Juego.ErrorPendiente = "Kicked";
            b.Paso(0.3);
            b.Juego.AlMenu();
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "se cortó");
            DialogoLan d = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Cierto(d != null, "en el menú, con su diálogo");
            Afirmar.Igual(Textos.CortadaTitulo, d.Titulo, "el título del diseño");
            Afirmar.Contiene(Textos.CausaCorteEchado, d.Texto, "el texto dice que le echaron");
            string clave = d.Clave, texto = d.Texto;
            // El diagnóstico (la partida sigue o ya no contesta) se suma a la causa. Hasta la revisión del 17-dic esto pedía
            // otra clave, y la interfaz cerraba y volvía a abrir la caja (teclado-se-corto-renovado-pierde-foco): ahora es la
            // misma caja con otro texto.
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            d = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Contiene(Textos.CausaCorteSigue, d.Texto, "con el diagnóstico: la partida sigue");
            Afirmar.Igual(clave, d.Clave, "la misma clave: no se rehace la caja");
            Afirmar.Igual(CambioDialogo.Texto, PantallasLan.Comparar(clave, texto, d), "la interfaz cambia solo el texto");

            // Se perdió la conexión y el anfitrión ya no contesta: las dos cosas, sin «puede que».
            b = Dentro();
            b.Juego.Foto.Conectado = false;
            b.Juego.Foto.EnSala = false;
            b.Juego.ErrorPendiente = "PhotonDisconnected";
            b.Paso(0.3);
            b.Responder(Banco.Fallo(ResultadoConsulta.SinRespuesta, false));
            b.Juego.AlMenu();
            b.Paso(0.3);
            d = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Contiene(Textos.CausaCorteConexion, d.Texto, "qué pasó");
            Afirmar.Contiene(Textos.CausaCorteAnfitrionCerro, d.Texto, "y lo que dice el diagnóstico");
            Afirmar.Igual(TipoAccion.VolverAEntrar, d.Botones[0].Accion, "los botones del diseño no cambian");
        }

        private static void CancelarDelJuegoAlEntrar()
        {
            // El juego enseña su «CONECTANDO» con CANCELAR al entrar (T17NetInvites.JoinInvitedRoom). Si el jugador lo
            // cancela, el juego vuelve al menú sin aviso (GlobalStart: JoinCancelled → SHOW_FRONTEND). El modelo esperaba
            // 10 s y decía «SE CORTÓ… el juego no consiguió entrar», culpando al anfitrión.
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entrando (preparación)");
            b.Paso(1);
            b.Juego.ErrorPendiente = ModeloLan.InvitacionCancelada;
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "cancelado por el jugador: inactivo");
            Afirmar.Igual(RolLan.Ninguno, b.V.Rol, "sin rol");
            Afirmar.Cierto(PantallasLan.DialogoInvitado(b.V) == null, "sin diálogo de error");
            b.Paso(11);
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "y 10 s después tampoco «SE CORTÓ»");
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "en el menú: LAN apagado");

            // Revisión del 17-dic: el CANCELAR del juego no lo desconecta del servidor del anfitrión. El modelo le pide salir
            // de la red y apaga el modo LAN cuando ya no está conectado. Antes se quedaba encendido y conectado.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Paso(1);
            b.Juego.Foto.Conectado = true; // Photon ya conectado al anfitrión (MEDIDO: sigue así 15 s después del CANCELAR)
            b.Juego.ErrorPendiente = ModeloLan.InvitacionCancelada;
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Inactivo, b.V.Invitado, "cancelado y conectado: inactivo");
            Afirmar.Igual(1, b.Juego.Cuenta("Salir"), "se le pide al juego salir de la red");
            Afirmar.Igual(0, b.Juego.Cuenta("DesactivarLan"), "mientras siga conectado no se apaga (lo hace al quedar quieto)");
            b.Juego.Foto.Conectado = false; // el juego pasa a «sin conexión»
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("DesactivarLan"), "sin conexión: el modo LAN se apaga");

            // Un cancelar que quedó de antes de pedir entrar (otra invitación) no corta la entrada nueva.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Juego.ErrorPendiente = ModeloLan.InvitacionCancelada;
            b.Paso(0.3);
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "el aviso viejo no cuenta");
        }

        private static void SegundoClicIgnorado()
        {
            DobleClic d = new DobleClic();
            Afirmar.Igual(false, d.Rebote(10.0, 700, 300), "primer clic (JUGAR POR LAN)");
            d.Cambio(); // se abre la pantalla LAN: debajo queda UNIRSE
            Afirmar.Igual(true, d.Rebote(10.1, 700, 300), "segundo clic del doble clic, en el mismo sitio");
            Afirmar.Igual(true, d.Rebote(10.2, 703, 296), "un tercero, con el temblor de la mano (5 px)");
            // El rebote no cuenta como clic: el tiempo sigue contando desde el primero.
            Afirmar.Igual(false, d.Rebote(10.55, 700, 300), "pasado medio segundo desde el primero ya es un clic de verdad");

            // Lo mismo con un diálogo que se cierra (el diálogo cuenta como cambio al irse).
            DobleClic e = new DobleClic();
            Afirmar.Igual(false, e.Rebote(5.0, 400, 200), "clic en «Cambiar dirección»");
            e.Cambio();
            Afirmar.Igual(true, e.Rebote(5.2, 400, 200), "el segundo cae en la tecla de debajo");
        }

        private static void SegundoClicQueCuenta()
        {
            DobleClic d = new DobleClic();
            Afirmar.Igual(false, d.Rebote(1.0, 500, 500), "tecla 1");
            Afirmar.Igual(false, d.Rebote(1.1, 500, 500), "tecla 1 otra vez, sin cambio de pantalla: dos cifras");

            d.Rebote(2.0, 500, 500);
            d.Cambio();
            Afirmar.Igual(false, d.Rebote(2.2, 520, 500), "tras moverse 20 px el clic es pensado");

            d.Rebote(3.0, 500, 500);
            d.Cambio();
            Afirmar.Igual(false, d.Rebote(3.0 + DobleClic.Ventana, 500, 500), "justo en el límite del tiempo ya cuenta");

            // Un reloj que va hacia atrás (otra partida, Time reiniciado) no deja el ratón muerto.
            d.Rebote(100.0, 500, 500);
            d.Cambio();
            Afirmar.Igual(false, d.Rebote(4.0, 500, 500), "con el reloj hacia atrás no hay rebote");
        }
    }
}
