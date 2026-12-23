// Textos que ve el jugador: una sola fuente (la interfaz final y el panel provisional los leen del modelo).
// Los títulos, textos y botones de cada estado son los de la tabla «Estados y sus textos» de docs\DISENO-PANEL.md
// (2.ª versión, 27-nov), copiados tal cual; los estados que la tabla no tiene siguen su mismo tono, y las plantillas
// («n amigos más») concuerdan en número. Sin jerga: nunca «Photon», «TCP», «servidor».
using System.Globalization;

namespace EscapistsLAN.Logica
{
    public static class Textos
    {
        // ------------------------------------------------------------------ dirección y nombre (bajo el campo)
        public const string DireccionVacia = "Escribe la dirección que te ha dado el anfitrión, por ejemplo 100.101.102.103.";
        public const string DireccionMalEscrita = "Esa dirección no está bien escrita: son cuatro números del 0 al 255 separados por puntos.";
        public const string DireccionConNombre = "Escribe la dirección en números (por ejemplo 100.101.102.103), no un nombre.";
        public const string DireccionIpv6 = "Usa la dirección de cuatro números separados por puntos; las de otro tipo no sirven.";
        public const string DireccionDeInternet = "Esa dirección es de internet. El modo LAN solo conecta por tu red de casa o por una VPN (Tailscale, ZeroTier, Radmin).";
        public const string PuertoNoValido = "El puerto tiene que ser un número entre 1 y 65535.";
        public const string PuertoDelAnfitrionNoValido = "El puerto tiene que ser un número entre 1024 y 65534.";
        public const string NombreVacio = "Escribe un nombre para la partida.";
        public const string NombreGuardado = "Nombre guardado";
        public const string RecientesVacio = "Aún no has entrado en ninguna partida";
        public const string CierraAntesTuPartida = "Cierra antes tu partida LAN para unirte a la de otro.";
        public const string SalAntesDeLaPartida = "Sal antes de la partida en la que estás.";
        public const string DireccionCopiada = "Dirección copiada: ";
        public const string NoSePudoCopiar = "No se pudo copiar la dirección";
        public const string SinDireccionQueCopiar = "No hay ninguna dirección que copiar";

        // ------------------------------------------------------------------ redes del anfitrión
        public static string ExplicarRed(RedLocal red, string nombreAdaptador)
        {
            switch (red)
            {
                case RedLocal.Tailscale: return "Por tu VPN (Tailscale) · sirve desde cualquier casa";
                case RedLocal.ZeroTier: return "Por tu VPN (ZeroTier) · sirve desde cualquier casa";
                case RedLocal.Radmin: return "Por tu VPN (Radmin) · sirve desde cualquier casa";
                case RedLocal.Hamachi: return "Por tu VPN (Hamachi) · sirve desde cualquier casa";
                case RedLocal.OtraVpn: return "Por tu VPN (" + (nombreAdaptador ?? "sin nombre") + ") · sirve si tu amigo está en la misma VPN";
                case RedLocal.WiFi: return "Wi-Fi · solo en tu misma casa";
                case RedLocal.Cable: return "Cable · solo en tu misma casa";
                case RedLocal.CableDirecto: return "Cable directo · solo entre dos PC unidos por un cable";
                case RedLocal.Virtual: return "Red virtual (" + (nombreAdaptador ?? "sin nombre") + ") · no sirve para tus amigos";
                default: return "Otra red (" + (nombreAdaptador ?? "sin nombre") + ")";
            }
        }

        // ------------------------------------------------------------------ anfitrión (DISENO-PANEL.md, 2.ª versión)
        /// <summary>«—» en la tabla: apagada no lleva título de estado, se ve el panel de inicio.</summary>
        public const string ApagadaTitulo = "";
        public const string EncendidaTitulo = "DICTA ESTA DIRECCIÓN A TUS AMIGOS · ENCENDIDA";
        /// <summary>Lo que sigue a la red de la dirección en el texto de «Encendida», hasta que empieza la prisión.</summary>
        public const string EncendidaQueHacer = "Ahora entra en JUGAR, elige prisión y empieza la partida. Tus amigos entran solos mientras juegas.";

        /// <summary>Texto de «Encendida»: la red de la dirección principal («Por tu VPN (Tailscale) · …») y qué hacer.</summary>
        public static string EncendidaTexto(string explicacionRed)
        {
            return string.IsNullOrEmpty(explicacionRed) ? EncendidaQueHacer : explicacionRed + ". " + EncendidaQueHacer;
        }

        public const string EligePersonajeTitulo = "ELIGE TU PERSONAJE";
        public const string EligePersonajeTexto = "En cuanto lo elijas, la partida se abre a tus amigos.";
        public const string SubiendoTitulo = "ABRIENDO LA PARTIDA A TUS AMIGOS";
        public const string SubiendoTexto = "Un momento: la prisión pasa a partida LAN.";
        public const string SubidaFallidaTitulo = "NO SE PUDO ABRIR LA PARTIDA";
        public const string SubidaFallidaTexto = "Prueba otra vez, o en la pausa: MODO → PRIVADA.";
        public const string EnLocalTitulo = "TU PRISIÓN ESTÁ EN LOCAL";
        public const string EnLocalTexto = "Tus amigos no pueden entrar. Para abrirla otra vez: PAUSA → MODO → PRIVADA.";
        public const string SoloEstePcTitulo = "ESTA PARTIDA ES SOLO PARA ESTE PC";
        public const string SoloEstePcTexto = "El tutorial, las pruebas del editor y las versus en local no se abren a tus amigos. Para jugar con ellos, empieza una prisión desde JUGAR.";
        public const string NadieAunTexto = "Aún no ha entrado nadie. Dicta tu dirección y espera, o elige ya la prisión: entran igual.";
        public const string SinVpnTexto = "Wi-Fi · solo sirve en tu misma casa. Para jugar desde lejos, abre Tailscale, ZeroTier o Radmin.";
        public const string SinDireccionesTexto = "No veo ninguna red: conecta el Wi-Fi o el cable, o abre Tailscale, ZeroTier o Radmin.";
        public const string NoSePudoTitulo = "NO SE PUDO ENCENDER LA PARTIDA";
        // Bloque V (cualquier VPN): quién encuentra la partida y a quién dejar entrar (DISENO-PANEL.md, filas nuevas).
        public static string YaLeVenTitulo(string nombre)
        {
            return (string.IsNullOrEmpty(nombre) ? "ALGUIEN" : nombre.ToUpperInvariant()) + " TE ESTÁ ESPERANDO";
        }

        public const string YaLeVenTexto = "Ya ve tu partida. Entrará solo cuando empieces.";
        public const string NadieLeVeTitulo = "AÚN NO TE VE NADIE";
        public const string NadieLeVeTexto = "¿A tu amigo no le responde? Comprobad que los dos tenéis la VPN abierta. Si sigue igual, abre el instalador del mod: dice si Windows está bloqueando el juego.";
        public static string RechazadoTitulo(string ip) { return "NO SE DEJÓ ENTRAR A " + ip; }
        public const string RechazadoTexto = "Llega por una red que no parece tu casa ni tu VPN. Pulsa si es tu amigo.";
        public static string DejarEntrarTitulo(string ip) { return "¿DEJAR ENTRAR A " + ip + "?"; }
        public const string DejarEntrarTexto = "Hazlo solo si es tu amigo: desde ahora podrá entrar en tus partidas.";
        public const string BotonNoDejarle = "No dejarle";
        public const string BotonDejarleEntrar = "Dejarle entrar";
        public static string AlguienIntentaEntrar(string ip) { return "Alguien intenta entrar desde " + ip + ". Abre la pausa para dejarle."; }
        /// <summary>Cabecera del panel de la dirección con un puerto que no es el de siempre (EstadosAnfitrion.dc.html, 92).</summary>
        public const string DictaConPuerto = "DICTA ESTA DIRECCIÓN Y EL PUERTO";

        /// <summary>«Por tu VPN (Tailscale) · tus amigos escriben también el 5057» (EstadosAnfitrion.dc.html, 110).</summary>
        public static string ConPuerto(string explicacionRed, int puerto)
        {
            string e = explicacionRed ?? string.Empty;
            int i = e.IndexOf(" · ", System.StringComparison.Ordinal);
            string red = i > 0 ? e.Substring(0, i) : e;
            return (red.Length > 0 ? red + " · " : string.Empty) + "tus amigos escriben también el " + Num(puerto);
        }
        public const string CerrarTitulo = "¿CERRAR LA PARTIDA LAN?";

        public static string EnLaPartidaTitulo(int jugadores, int maximo)
        {
            return "EN LA PARTIDA · " + Num(jugadores) + " DE " + Num(maximo);
        }

        public static string PuertoOcupado(int puerto)
        {
            // Cada texto nombra solo lo que ofrecen sus botones (C3, 28-nov): aquí «Usar otro puerto · Cancelar».
            return "Otro programa está usando el puerto " + Num(puerto) + ". Usa otro puerto, o cancela y cierra ese programa.";
        }

        public static string PuertoReservado(int puerto)
        {
            return "Windows tiene reservado el puerto " + Num(puerto) + " para otro uso. Usa otro puerto.";
        }

        public static string NoSePudoAbrir(int puerto, string detalle)
        {
            // Botones: «Probar otra vez · Cancelar».
            return "No se pudo abrir el puerto " + Num(puerto) + " (" + detalle + "). Prueba otra vez.";
        }

        public static string CerrarTexto(string primero, int cuantos)
        {
            if (cuantos <= 1) return primero + " saldrá de la partida.";
            return primero + " y " + Num(cuantos - 1) + (cuantos == 2 ? " amigo más" : " amigos más") + " saldrán de la partida.";
        }

        // ------------------------------------------------------------------ invitado (DISENO-PANEL.md)
        public static string ConectandoTitulo(string direccion) { return "LLAMANDO A " + direccion; }
        public const string ConectandoTexto = "Buscando la partida de tu amigo.";
        public static string SinRespuestaTitulo(string direccion) { return "NO RESPONDE NADIE EN " + direccion; }
        public const string SinRespuestaTexto = "Pregunta al anfitrión si tiene la partida encendida y comprobad que los dos tenéis la VPN abierta.";
        public static string NoLeDejanTitulo(string direccion) { return direccion + " NO TE DEJA ENTRAR"; }
        public const string NoLeDejanTexto = "Su PC contesta, pero no tiene la partida encendida o no te reconoce. Dile que mire su pantalla: puede dejarte entrar desde ahí.";
        public const string DireccionRara = "Esa dirección no parece de tu casa ni de una VPN. Si es la que te dictó tu amigo, entra.";
        public const string CausaRechazada = "Su PC contesta, pero no tiene la partida LAN encendida (o usa otro puerto).";
        public const string CausaSinRespuesta = "No contesta nada en esa dirección: puede que la VPN esté cerrada, que la dirección no sea esa o que el cortafuegos de Windows la bloquee.";
        public static string NoEsPartidaTitulo(string direccion) { return "EN " + direccion + " NO HAY UNA PARTIDA LAN"; }
        public const string NoEsPartidaTexto = "Ahí contesta otro programa, no The Escapists 2 con el mod. Comprueba la dirección y el puerto.";
        public const string VersionesModTitulo = "TENÉIS VERSIONES DISTINTAS DEL MOD";
        public const string VersionesJuegoTitulo = "TENÉIS VERSIONES DISTINTAS DEL JUEGO";

        /// <summary>
        /// «Tú tienes el mod a y anfitrión el b. Instala el b y vuelve a entrar.» (tabla). Para el juego, y para un mod
        /// anterior a la consulta LAN (sin número que dar), el mismo tono con lo que hay que hacer en ese caso.
        /// </summary>
        public static string VersionesTexto(bool mod, string mia, string anfitrion, string suya)
        {
            string a = string.IsNullOrEmpty(anfitrion) ? "el anfitrión" : anfitrion;
            if (!mod) return "Tú tienes el juego " + mia + " y " + a + " el " + suya + ". Actualizad los dos el juego en Steam y volved a entrar.";
            if (suya == VersionDesconocida) return "Tú tienes el mod " + mia + " y " + a + " " + suya + ". Instalad los dos el mismo y volved a entrar.";
            return "Tú tienes el mod " + mia + " y " + a + " el " + suya + ". Instala el " + suya + " y vuelve a entrar.";
        }

        public const string VersionDesconocida = "uno anterior, sin la consulta LAN";

        public static string LlenaTitulo(int jugadores, int maximo) { return "LA PARTIDA ESTÁ LLENA · " + Num(jugadores) + " DE " + Num(maximo); }

        public static string LlenaTexto(string anfitrion)
        {
            return "Podrás entrar cuando salga alguien de la partida de " + (string.IsNullOrEmpty(anfitrion) ? "tu amigo" : anfitrion) + ".";
        }

        public static string EsperandoTitulo(string anfitrion)
        {
            return "CONECTADO CON " + (string.IsNullOrEmpty(anfitrion) ? "EL ANFITRIÓN" : anfitrion.ToUpperInvariant());
        }

        public const string EsperandoTexto = "Aún no ha empezado la partida. Entrarás solo en cuanto empiece.";

        public static string EsperandoCargandoTexto(string prision)
        {
            return "Está cargando " + (string.IsNullOrEmpty(prision) ? "la prisión" : prision) + ". Entrarás solo en cuanto empiece.";
        }

        public static string EligiendoTitulo(string direccion) { return "HAY VARIAS PARTIDAS EN " + direccion; }
        public const string EligiendoTexto = "Elige a cuál quieres entrar.";

        public static string EntrandoTitulo(string prision)
        {
            return "ENTRANDO EN " + (string.IsNullOrEmpty(prision) ? "LA PRISIÓN" : prision.ToUpperInvariant());
        }

        public static string EntrandoTexto(string anfitrion, int numero, int maximo)
        {
            return "Partida de " + (string.IsNullOrEmpty(anfitrion) ? "tu amigo" : anfitrion) + " · serás el jugador " + Num(numero) + " de " + Num(maximo)
                + ". Cargando la prisión. Tarda unos segundos.";
        }

        public static string DentroTitulo(int jugadores, int maximo) { return "PARTIDA LAN · " + Num(jugadores) + " DE " + Num(maximo); }

        public static string DentroTexto(string anfitrion, string prision)
        {
            return "Partida de " + (string.IsNullOrEmpty(anfitrion) ? "tu amigo" : anfitrion) + (string.IsNullOrEmpty(prision) ? "." : " en " + prision + ".");
        }

        public const string CortadaTitulo = "SE CORTÓ LA CONEXIÓN";

        public static string CortadaTexto(string anfitrion)
        {
            return "Puede que " + (string.IsNullOrEmpty(anfitrion) ? "el anfitrión" : anfitrion) + " haya cerrado la partida o que se haya caído la VPN.";
        }

        public const string CausaCorteConexion = "Se perdió la conexión con el anfitrión.";
        public const string CausaCorteCargando = "Se cortó mientras cargaba la prisión.";
        public const string CausaCorteNoEntro = "El juego no consiguió entrar en la partida.";
        public const string CausaCorteEchado = "El anfitrión te ha echado de la partida.";
        public const string CausaCorteTardo = "La prisión tardó demasiado en cargar.";
        public const string CausaCorteAnfitrionCerro = "La partida ya no contesta: el anfitrión la cerró o se cayó su VPN.";
        public const string CausaCorteSigue = "La partida del anfitrión sigue encendida: puedes volver a entrar.";
        public const string SalisteDeLaPartida = "Saliste de la partida";
        // Textos del coordinador para DISENO-PANEL.md (27-nov): cancelar con la prisión ya cargando.
        public const string SaliendoTitulo = "SALIENDO DE LA PARTIDA";
        public const string SaliendoTexto = "La prisión ya se estaba cargando. Vuelves al menú en cuanto termine.";

        // ------------------------------------------------------------------ jugadores y avisos
        public const string Libre = "Libre";
        public const string EstadoDentro = "Dentro";
        public const string EstadoEntrando = "Entrando";
        public const string UnJugador = "Un jugador";
        public static string HaEntrado(string nombre) { return nombre + " ha entrado en la partida"; }
        public static string HaSalido(string nombre) { return nombre + " ha salido de la partida"; }

        // ------------------------------------------------------------------ botones (DISENO-PANEL.md; el primero lleva el foco)
        public const string BotonCrear = "Crear partida";
        public const string BotonElegirPrision = "Elegir prisión";
        public const string BotonCopiarDireccion = "Copiar dirección";
        public const string BotonCerrarLan = "Cerrar partida LAN";
        public const string BotonBuscarOtraVez = "Buscar otra vez";
        public const string BotonProbarOtraVez = "Probar otra vez";
        public const string BotonOtroPuerto = "Usar otro puerto";
        public const string BotonSeguirJugando = "Seguir jugando";
        public const string BotonCerrarPartida = "Cerrar partida";
        public const string BotonCancelar = "Cancelar";
        public const string BotonCambiarDireccion = "Cambiar dirección";
        public const string BotonVolverAlMenu = "Volver al menú";
        public const string BotonDejarDeEsperar = "Dejar de esperar";
        public const string BotonVolverAEntrar = "Volver a entrar";
        public const string BotonSalirAlMenu = "Salir al menú";
        public const string BotonUnirse = "Unirse a una partida";

        // ------------------------------------------------------------------ interfaz dentro del juego (DISENO-PANEL.md, láminas)
        public const string FichaMenu = "JUGAR POR LAN";
        public const string TituloPantalla = "JUGAR POR LAN";
        public const string InicioCrearTitulo = "CREAR PARTIDA";
        public const string InicioCrearTexto = "Tus amigos entran con tu dirección";
        public const string InicioUnirseTitulo = "UNIRSE A UNA PARTIDA";
        public const string InicioUnirseTexto = "Escribe la dirección que te dicte el anfitrión";
        public const string InicioVolverTitulo = "VOLVER A ENTRAR";
        public const string InicioNombreTitulo = "TU NOMBRE";
        public const string InicioNombreCambiar = "CAMBIAR";
        public const string Encendida = "ENCENDIDA";
        public const string EnLaPartida = "EN LA PARTIDA";
        public const string Llena = "LLENA";
        public const string AnfitrionTu = "Anfitrión · tú";
        public const string OtrasDireccionesTitulo = "OTRAS DIRECCIONES";
        public const string OtrasDireccionesTexto = "Por si la de la VPN no les funciona";
        public const string OtrasDireccionesVisibles = "A la vista. Pulsa para ocultarlas";
        public const string BotonElegirPrisionTexto = "Ve a JUGAR y empieza la partida";
        public const string BotonCopiarTexto = "Para pegarla en el chat de voz";
        public const string BotonCerrarTexto = "Tus amigos saldrán de la partida";
        public const string BotonBuscarTexto = "Mira otra vez las redes de este PC";
        public const string Puerto = "PUERTO";
        /// <summary>Leyendas de la barra de abajo: [IN=acción] lo pinta el juego como icono de mando o [TECLA].</summary>
        public const string AyudasInicio = "[IN=UI_Submit] ELEGIR   [IN=UI_Cancel] VOLVER AL MENÚ";
        public const string AyudasAnfitrion = "[IN=UI_Submit] ELEGIR   [IN=UI_Cancel] VOLVER";
        public const string AyudasTeclado = "[IN=UI_Submit] PULSAR   [IN=UI_Cancel] VOLVER";
        /// <summary>Respaldo de la barra del juego («[ESC] ATRÁS [BIR] SELECCIONAR»): se usa la clave del propio juego si existe.</summary>
        public const string AyudasAtrasSeleccionar = "[IN=UI_Cancel] ATRÁS   [IN=UI_Submit] SELECCIONAR";

        // ------------------------------------------------------------------ unirse (lámina Unirse.dc.html)
        public const string UnirseEncabezado = "ESCRIBE LA DIRECCIÓN DEL ANFITRIÓN";
        public const string UnirseAyudaCampo = "Cuatro grupos de números separados por puntos";
        public const string UnirseFaltan = "Faltan números: son cuatro grupos separados por puntos";
        public const string UnirseBoton = "UNIRSE";
        public const string UnirsePuertoPoner = "ME HAN DADO TAMBIÉN UN PUERTO";
        public const string UnirsePuertoQuitar = "QUITAR EL PUERTO";
        public const string UnirseExplicacion = "El punto se pone solo al completar cada grupo de tres números. Es la misma dirección que ve el anfitrión en su pantalla.";
        public const string TeclaBorrar = "BORRAR";
        public const string Recientes = "RECIENTES";
        public const string RecientesExplicacion = "Aquí salen las últimas partidas a las que entraste, con el anfitrión y la prisión.";
        public const string RecientesVacioTexto = "Cuando entres en una, saldrá aquí para la próxima vez.";
        public const string EligeLaPartida = "ELIGE LA PARTIDA";
        public const string EligeLaPartidaTexto = "Tu amigo tiene más de una partida abierta: elige en cuál entrar.";

        // ------------------------------------------------------------------ tu nombre (lámina Nombre.dc.html)
        public const string NombreEncabezado = "¿CÓMO TE LLAMAS EN LA PARTIDA?";
        public const string NombreEtiqueta = "Así te verán tus amigos";
        public const string NombrePuedesCambiar = "Puedes cambiarlo cuando quieras";
        public const string NombreEscribeUna = "Escribe al menos una letra";
        public const string NombreExplicacion = "Solo se usa en las partidas LAN. Tu nombre de Steam y tus partidas guardadas no cambian.";
        public const string NombreGuardar = "GUARDAR NOMBRE";
        public const string NombreGuardarTexto = "Y volver al panel";
        public const string NombreUsarSteam = "USAR EL DE STEAM";
        public const string NombreSinSteam = "No se pudo leer tu nombre de Steam";
        public const string Teclado = "TECLADO";
        public const string TeclaMinusculas = "MINÚSCULAS";
        public const string TeclaMayusculas = "MAYÚSCULAS";
        public const string TeclaEspacio = "ESPACIO";

        public static string NombreCuenta(int n, int maximo) { return Num(n) + " de " + Num(maximo); }

        // ------------------------------------------------------------------ pausa y chat (láminas Pausa, ModoLan y EnPartida)
        public const string ModoLan = "LAN";
        public const string ModoLanTexto = "Tus amigos entran con tu dirección por la VPN. No hace falta Steam conectado.";
        public const string ChatPartidaLan = "La partida es LAN.";
        public const string PausaTitulo = "PARTIDA LAN";
        public const string PausaEtiqueta = "Tu dirección, por si entra alguien más";
        public const string PausaCerrar = "Para cerrarla, cambia el modo a LOCAL.";
        public const string PausaCopiar = "COPIAR DIRECCIÓN";
        public static string PausaDentro(int n, int maximo) { return Num(n) + " de " + Num(maximo) + " dentro"; }

        /// <summary>«Partida de Ana · 100.64.1.2 · Center Perks 2.0» (lo que se sepa).</summary>
        public static string VolverDetalle(string anfitrion, string direccion, string prision)
        {
            string s = string.IsNullOrEmpty(anfitrion) ? direccion : "Partida de " + anfitrion + " · " + direccion;
            return string.IsNullOrEmpty(prision) ? s : s + " · " + prision;
        }

        public static string Cuenta(int jugadores, int maximo)
        {
            string s = Num(jugadores) + " DE " + Num(maximo);
            return jugadores >= maximo ? s + " · " + Llena : s;
        }

        private static string Num(int n)
        {
            return n.ToString(CultureInfo.InvariantCulture);
        }
    }
}
