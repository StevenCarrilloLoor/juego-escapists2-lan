// Lógica de la interfaz dentro del juego, sin Unity: navegación por geometría (Rejilla) y qué enseña cada pantalla
// (PantallasLan) a partir de la vista real del modelo.
using System.Collections.Generic;
using EscapistsLAN.Logica;
using ServidorLan;

namespace PruebasPlugin
{
    internal static class PruebasInterfaz
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void FallaUno(string s) { int n = s.Length; Afirmar.Cierto(n >= 0, ""); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void FallaOtro(string s) { int n = s.Length + 1; Afirmar.Cierto(n >= 0, ""); }

        private static System.Exception Capturar(System.Action a)
        {
            try { a(); }
            catch (System.Exception e) { return e; }
            throw new System.InvalidOperationException("no falló");
        }

        private static void FirmaDeFallos()
        {
            System.Exception uno = Capturar(delegate { FallaUno(null); });
            System.Exception otraVez = Capturar(delegate { FallaUno(null); });
            System.Exception otro = Capturar(delegate { FallaOtro(null); });
            Afirmar.Cierto(uno is System.NullReferenceException && otro is System.NullReferenceException, "las dos son NullReference");
            Afirmar.Igual(Fallos.Firma(uno), Fallos.Firma(otraVez), "el mismo fallo en el mismo sitio se apunta una vez");
            Afirmar.Cierto(Fallos.Firma(uno) != Fallos.Firma(otro), "en dos métodos distintos salen iguales: «" + Fallos.Firma(uno) + "»; el segundo no se apuntaría");
        }

        private static void Columna()
        {
            // (jugadores, libres, caja, rechazado)
            int[,] casos = { { 4, 0, 0, 1 }, { 1, 0, 1, 0 }, { 1, 0, 1, 1 }, { 4, 0, 0, 0 }, { 2, 2, 0, 1 }, { 3, 1, 0, 1 }, { 1, 3, 0, 0 } };
            for (int k = 0; k < casos.GetLength(0); k++)
            {
                int j = casos[k, 0], li = casos[k, 1];
                bool caja = casos[k, 2] == 1, rech = casos[k, 3] == 1;
                string caso = j + " jugadores, " + li + " libres" + (caja ? ", caja" : "") + (rech ? ", rechazado" : "");
                List<ColumnaAnfitrion.Pieza> l = ColumnaAnfitrion.Repartir(j, li, caja, rech);
                float antes = -1;
                int jugadores = 0;
                foreach (ColumnaAnfitrion.Pieza p in l)
                {
                    Afirmar.Cierto(p.Y >= antes - 0.01f, caso + ": " + p.Tipo + " se monta encima de lo anterior (y " + p.Y + " < " + antes + ")");
                    Afirmar.Cierto(p.Abajo <= ColumnaAnfitrion.Final + 0.01f, caso + ": " + p.Tipo + " se sale por abajo (" + p.Abajo + " > " + ColumnaAnfitrion.Final + ")");
                    antes = p.Abajo;
                    if (p.Tipo == ColumnaAnfitrion.Tipo.Jugador)
                    {
                        jugadores++;
                        Afirmar.Cierto(p.Alto >= ColumnaAnfitrion.FilaJusta - 0.01f, caso + ": fila de jugador de " + p.Alto);
                    }
                }
                Afirmar.Igual(j, jugadores, caso + ": filas de jugador");
                ColumnaAnfitrion.Pieza? ultima = null, cajaP = null, rechP = null;
                foreach (ColumnaAnfitrion.Pieza p in l)
                {
                    ultima = p;
                    if (p.Tipo == ColumnaAnfitrion.Tipo.Caja) cajaP = p;
                    if (p.Tipo == ColumnaAnfitrion.Tipo.Rechazado) rechP = p;
                }
                Afirmar.Cierto(rech == rechP.HasValue, caso + ": la fila del rechazado " + (rech ? "no cabe" : "sobra"));
                Afirmar.Cierto(caja == cajaP.HasValue, caso + ": la caja " + (caja ? "falta" : "sobra"));
                // Lo último que se pinta, si es la caja o el rechazado, acaba justo abajo del panel grande.
                if (caja || rech)
                    Afirmar.Cierto(System.Math.Abs(ultima.Value.Abajo - ColumnaAnfitrion.Final) < 0.01f,
                                   caso + ": " + ultima.Value.Tipo + " acaba en " + ultima.Value.Abajo + ", no en " + ColumnaAnfitrion.Final);
                if (caja) Afirmar.Cierto(cajaP.Value.Alto >= ColumnaAnfitrion.CajaMinima - 0.01f, caso + ": caja de " + cajaP.Value.Alto);
            }
        }

        public static void Registrar()
        {
            Programa.Registrar("P28 rejilla: vecinos por geometría, sin callejones; las celdas inactivas se saltan", Navegacion);
            Programa.Registrar("P29 pantallas: inicio y anfitrión salen de la vista del modelo con los textos del diseño", Contenido);
            Programa.Registrar("P39 unirse: casillas con punto solo, tope 255, borrar retrocede, puerto y pegar", CampoDeLaDireccion);
            Programa.Registrar("P40 nombre: teclado en pantalla, 16 como mucho, vacío no vale, volver al de Steam", CampoDelNombre);
            Programa.Registrar("P41 invitado: pantalla de unirse, mensajes bajo el campo y diálogo de cada estado", PantallaDelInvitado);
            Programa.Registrar("P47 pausa: ficha «PARTIDA LAN» (anfitrión con dirección, invitado sin ella) y LAN como modo", Pausa);
            Programa.Registrar("P54 columna del anfitrión: la caja llega abajo del panel; cuatro jugadores y el rechazado caben (r f2-3 V7)", Columna);
            Programa.Registrar("P61 fallos: dos NullReference en métodos distintos no tienen la misma firma; en el mismo, sí (v f2-3 F10)", FirmaDeFallos);
        }

        private static void Pausa()
        {
            Banco b = new Banco();
            Afirmar.Cierto(PantallasLan.Pausa(b.V) == null, "sin partida LAN, sin ficha");
            // Anfitrión jugando en local: «LAN» en el selector de modo la enciende y la prisión se abre sola.
            b.Juego.Foto.Modo = ModeloLan.ModoEnPrision;
            b.Juego.Foto.Jugando = true;
            b.Paso(0.3);
            b.M.ElegirLanEnLaPausa();
            Afirmar.Igual(EstadoAnfitrion.Encendida, b.V.Anfitrion, "encendida desde la pausa");
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "la prisión se abre a los amigos");
            Afirmar.Cierto(PantallasLan.Pausa(b.V) == null, "sin sala aún, sin ficha");
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, "Luis", false, true));
            b.Paso(0.3);
            ContenidoPausa p = PantallasLan.Pausa(b.V);
            Afirmar.Igual("PARTIDA LAN", p.Titulo, "título");
            Afirmar.Igual("ENCENDIDA", p.Estado, "encendida");
            Afirmar.Igual("100.101.102.103", p.Direccion, "con la dirección");
            Afirmar.Igual("Por tu VPN (Tailscale)", p.Red, "y su red en corto");
            Afirmar.Igual(Textos.PausaCerrar, p.Texto, "cómo cerrarla");
            Afirmar.Igual("2 de 4 dentro", p.ModoDetalle, "MODO dice cuántos");
            // Vuelve a LOCAL en la pausa y luego elige LAN otra vez: se abre de nuevo.
            b.Juego.SinRed();
            b.Paso(0.3);
            b.Paso(0.3);
            Afirmar.Igual(1, b.Juego.Cuenta("PasarAEnLinea"), "en local no se insiste");
            b.M.ElegirLanEnLaPausa();
            b.Paso(0.3);
            Afirmar.Igual(2, b.Juego.Cuenta("PasarAEnLinea"), "LAN otra vez: se abre de nuevo");
            // El invitado la ve sin dirección.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(2, "Yo", true, true), new JugadorJuego(1, "Ana", false, true));
            b.Juego.Foto.Prision = "Centre Perks";
            b.Paso(0.3);
            p = PantallasLan.Pausa(b.V);
            Afirmar.Cierto(p != null && p.Direccion == null && p.Copiar == null, "invitado: sin dirección");
            Afirmar.Igual("Partida de Ana en Centre Perks.", p.Texto, "de quién es");
            b.M.ElegirLanEnLaPausa();
            Afirmar.Igual(RolLan.Invitado, b.V.Rol, "el invitado no enciende nada");
        }

        private static string Escribir(CampoDireccion c, string teclas)
        {
            foreach (char t in teclas)
            {
                if (t == '.') c.Punto();
                else if (t == '<') c.Borrar();
                else c.Digito(t);
            }
            return string.Join("|", c.Octetos);
        }

        private static void CampoDeLaDireccion()
        {
            CampoDireccion c = new CampoDireccion();
            Afirmar.Igual("100|101|202|38", Escribir(c, "10010120238"), "el punto se pone solo tras tres números");
            Afirmar.Cierto(c.Completa, "completa");
            Afirmar.Igual("100.101.202.38", c.Texto, "texto");
            c = new CampoDireccion();
            Afirmar.Igual("10|8|1|7", Escribir(c, "10.8.1.7"), "con puntos a mano");
            c = new CampoDireccion();
            Afirmar.Igual("25|||", Escribir(c, "256"), "no pasa de 255: el 6 no entra");
            Afirmar.Igual(0, c.Foco, "sigue en la primera");
            c = new CampoDireccion();
            Escribir(c, "1.");
            Afirmar.Igual("1|||", Escribir(c, "."), "un punto con la casilla vacía no hace nada");
            c = new CampoDireccion();
            Escribir(c, "192.168.");
            Afirmar.Igual(2, c.Foco, "en la tercera");
            Afirmar.Igual("192|16||", Escribir(c, "<"), "borrar con la casilla vacía retrocede y borra");
            Afirmar.Igual(1, c.Foco, "vuelve a la segunda");
            Afirmar.Cierto(!c.Completa, "a medias");
            // Puerto: al completar la dirección, el foco pasa a la casilla del puerto.
            c = new CampoDireccion();
            c.AlternarPuerto();
            Escribir(c, "100.64.1.2");
            Afirmar.Cierto(!c.EnPuerto, "con el último grupo de un número, aún en la dirección");
            c.Punto();
            Afirmar.Cierto(c.EnPuerto, "el punto tras el cuarto grupo pasa al puerto");
            foreach (char d in "505712") c.Digito(d);
            Afirmar.Igual("50571", c.Puerto, "cinco cifras como mucho");
            Afirmar.Igual("100.64.1.2:50571", c.Texto, "texto con puerto");
            c.Borrar();
            c.Borrar();
            c.Borrar();
            c.Borrar();
            c.Borrar();
            c.Borrar();
            Afirmar.Cierto(!c.EnPuerto, "borrar el puerto vacío vuelve a la dirección");
            c.AlternarPuerto();
            Afirmar.Igual("100.64.1.2", c.Texto, "quitar el puerto");
            // Pegar o un reciente: la dirección entera, con las mismas reglas.
            c.Poner(" 100.101.202.38:5057 ");
            Afirmar.Igual("100.101.202.38:5057", c.Texto, "pegada con puerto");
            Afirmar.Cierto(c.ConPuerto, "con la casilla del puerto");
            c.Poner("pc-de-ana");
            Afirmar.Igual("|||", string.Join("|", c.Octetos), "lo que no son números no entra");
            c.Poner("1.2.3.999");
            Afirmar.Igual("1|2|3|99", string.Join("|", c.Octetos), "lo que pasa de 255 se corta como al teclear");
        }

        private static void CampoDelNombre()
        {
            CampoNombre n = new CampoNombre();
            Afirmar.Cierto(n.Vacio, "vacío al empezar");
            n.Letra('a', false);
            n.Letra('N', false);
            Afirmar.Igual("AN", n.Texto, "el teclado en pantalla empieza en mayúsculas");
            n.AlternarMayusculas();
            n.Letra('A', false);
            Afirmar.Igual("ANa", n.Texto, "minúsculas");
            n.Letra('Z', true);
            Afirmar.Igual("ANaZ", n.Texto, "el teclado de verdad, tal cual");
            n.Letra(',', true);
            Afirmar.Igual("ANaZ", n.Texto, "sin comas (rompen la lista de nombres de la sala)");
            n.Poner("UnNombreMuyLargoDeVerdad");
            Afirmar.Igual(Nombres.Maximo, n.Texto.Length, "16 como mucho, como el juego");
            n.Poner("   ");
            Afirmar.Cierto(n.Vacio, "solo espacios = vacío");
            ContenidoNombre c = PantallasLan.Nombre(new Banco().V, n);
            Afirmar.Igual(Textos.NombreEscribeUna, c.Mensaje, "lo dice");
            Afirmar.Cierto(c.MensajeError, "en rojo");
            Afirmar.Igual(40, c.Teclas.Count, "40 teclas");
            Afirmar.Igual("3 de 16", c.Cuenta, "cuenta");
            // Volver al nombre de Steam.
            Banco b = new Banco();
            b.M.CambiarNombre("Anita");
            Afirmar.Igual("Anita", b.V.Nombre, "nombre propio");
            Afirmar.Cierto(!b.V.NombreDeSteam, "no es el de Steam");
            c = PantallasLan.Nombre(b.V, n);
            Afirmar.Igual("Nombre De Steam", c.Steam.Detalle, "el botón dice cuál es el de Steam");
            b.M.UsarNombreDeSteam();
            Afirmar.Igual("Nombre De Steam", b.V.Nombre, "vuelve al de Steam");
            Afirmar.Cierto(b.V.NombreDeSteam, "marcado como el de Steam");
        }

        private static void PantallaDelInvitado()
        {
            Banco b = new Banco();
            Afirmar.Igual(PantallaLan.Unirse, PantallasLan.Elegir(b.V, PantallaLan.Unirse), "pedida");
            ContenidoInicio i = PantallasLan.Inicio(b.V, true);
            Afirmar.Cierto(i.Unirse.Habilitado && i.Nombre.Habilitado, "fase 2: unirse y nombre habilitados");
            Afirmar.Cierto(!i.Volver.Habilitado, "volver a entrar, solo con un reciente");

            CampoDireccion campo = new CampoDireccion();
            ContenidoUnirse u = PantallasLan.Unirse(b.V, campo);
            Afirmar.Igual(12, u.Teclas.Count, "12 teclas");
            Afirmar.Igual(Textos.UnirseAyudaCampo, u.Mensaje, "ayuda");
            Afirmar.Igual(Textos.RecientesVacio, u.VacioTitulo, "recientes vacío");
            campo.Poner("100.64.1");
            campo.Intento = true;
            u = PantallasLan.Unirse(b.V, campo);
            Afirmar.Igual(Textos.UnirseFaltan, u.Mensaje, "faltan números");
            Afirmar.Igual(TonoMensaje.Error, u.Tono, "en rojo");
            campo.Poner("28.14.6.7");
            u = PantallasLan.Unirse(b.V, campo);
            Afirmar.Igual(Textos.DireccionRara, u.Mensaje, "rara: aviso antes de pulsar");
            Afirmar.Igual(TonoMensaje.Aviso, u.Tono, "en ámbar");

            // En el menú: llamando, esperando y los errores son diálogos del juego; entrando no (GlobalStart.cs:670).
            b.M.Unirse("100.64.1.2");
            Afirmar.Igual(PantallaLan.Unirse, PantallasLan.Elegir(b.V, PantallaLan.Inicio), "con algo en marcha, la de unirse");
            DialogoLan d = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Cierto(d != null && d.Simbolo == SimboloDialogo.Espera, "llamando: espera");
            Afirmar.Igual("LLAMANDO A 100.64.1.2", d.Titulo, "título");
            Afirmar.Igual(TipoAccion.Cancelar, d.Botones[0].Accion, "cancelar");
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            d = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Cierto(d.Simbolo == SimboloDialogo.Error && d.Botones.Count == 2, "no le dejan: error con dos botones");
            Afirmar.Igual(TipoAccion.ProbarOtraVez, d.Botones[0].Accion, "el primero, probar otra vez");
            b.M.Ejecutar(TipoAccion.ProbarOtraVez);
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            d = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Igual("CONECTADO CON ANA", d.Titulo, "esperando");
            Afirmar.Igual(TipoAccion.DejarDeEsperar, d.Botones[0].Accion, "dejar de esperar");
            b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entrando (preparación)");
            Afirmar.Cierto(PantallasLan.DialogoInvitado(b.V) == null, "entrando: sin diálogo propio");
            u = PantallasLan.Unirse(b.V, campo);
            Afirmar.Igual(b.V.Titulo, u.Mensaje, "entrando: lo dice bajo el campo");
            b.Juego.EnSala("0_Ana-R1", "START_LEVEL_LOAD", new JugadorJuego(2, "Yo", true, false), new JugadorJuego(1, "Ana", false, true));
            b.Paso(0.3);
            Afirmar.Cierto(!b.V.EnMenu && PantallasLan.DialogoInvitado(b.V) == null, "fuera del menú: nada");
            // Varias partidas: se eligen en la columna de la derecha.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40), Banco.Sala("0_Ana-R2", 2, 40)));
            u = PantallasLan.Unirse(b.V, campo);
            Afirmar.Igual(Textos.EligeLaPartida, u.ListaTitulo, "elige la partida");
            Afirmar.Igual(2, u.Filas.Count, "dos filas");
            Afirmar.Igual("2 DE 4", u.Filas[1].Lateral, "con sus jugadores");
            Afirmar.Cierto(PantallasLan.DialogoInvitado(b.V) == null, "eligiendo: sin diálogo, en la pantalla");
        }

        private static void Navegacion()
        {
            // El inicio de la lámina Inicio.dc.html en unidades de referencia (×1,5 del lienzo).
            List<Celda> c = new List<Celda>
            {
                new Celda("Crear", 0, 0, 846, 490.5f),
                new Celda("Unirse", 882, 0, 846, 490.5f),
                new Celda("Volver", 0, 526.5f, 1260, 160.5f),
                new Celda("Nombre", 1296, 526.5f, 432, 160.5f),
            };
            Dictionary<string, Vecinos> v = Rejilla.Calcular(c);
            Afirmar.Igual("Unirse", v["Crear"].Derecha, "crear → unirse");
            Afirmar.Igual("Volver", v["Crear"].Abajo, "crear ↓ volver");
            Afirmar.Cierto(v["Crear"].Izquierda == null && v["Crear"].Arriba == null, "crear: nada a la izquierda ni arriba");
            Afirmar.Igual("Nombre", v["Unirse"].Abajo, "unirse ↓ nombre (más solape que volver)");
            Afirmar.Igual("Crear", v["Volver"].Arriba, "volver ↑ crear");
            Afirmar.Igual("Nombre", v["Volver"].Derecha, "volver → nombre");
            Afirmar.Igual("Unirse", v["Nombre"].Arriba, "nombre ↑ unirse");
            Afirmar.Igual("Volver", v["Nombre"].Izquierda, "nombre ← volver");
            // Volver deshabilitado: se salta, y desde crear hacia abajo se llega a nombre aunque no se solapen.
            c[2].Activa = false;
            v = Rejilla.Calcular(c);
            Afirmar.Cierto(!v.ContainsKey("Volver"), "la inactiva no tiene vecinos");
            Afirmar.Igual("Nombre", v["Crear"].Abajo, "crear ↓ nombre (sin solape, pero mejor que nada)");
            Afirmar.Igual("Unirse", v["Nombre"].Arriba, "nombre ↑ unirse");
            // Todas las activas son alcanzables desde la primera (sin controles inalcanzables).
            c[2].Activa = true;
            v = Rejilla.Calcular(c);
            HashSet<string> vistos = new HashSet<string>();
            Queue<string> cola = new Queue<string>();
            cola.Enqueue("Crear");
            while (cola.Count > 0)
            {
                string x = cola.Dequeue();
                if (x == null || !vistos.Add(x)) continue;
                cola.Enqueue(v[x].Arriba);
                cola.Enqueue(v[x].Abajo);
                cola.Enqueue(v[x].Izquierda);
                cola.Enqueue(v[x].Derecha);
            }
            Afirmar.Igual(4, vistos.Count, "las cuatro alcanzables");
        }

        private static void Contenido()
        {
            Banco b = new Banco();
            ContenidoInicio i = PantallasLan.Inicio(b.V, false);
            Afirmar.Igual("CREAR PARTIDA", i.Crear.Titulo, "crear");
            Afirmar.Cierto(i.Crear.Habilitado, "crear habilitado");
            Afirmar.Cierto(!i.Unirse.Habilitado && !i.Volver.Habilitado && !i.Nombre.Habilitado, "sin la parte del invitado: deshabilitadas");
            Afirmar.Igual(Textos.RecientesVacio, i.Volver.Detalle, "sin recientes: lo dice");
            Afirmar.Igual("Nombre De Steam", i.Nombre.Detalle, "tu nombre");
            Afirmar.Igual(PantallaLan.Inicio, PantallasLan.Elegir(b.V, PantallaLan.Inicio), "apagada: inicio");

            b.M.Crear();
            Afirmar.Igual(PantallaLan.Anfitrion, PantallasLan.Elegir(b.V, PantallaLan.Inicio), "encendida: anfitrión");
            ContenidoAnfitrion a = PantallasLan.Anfitrion(b.V, 0, false);
            Afirmar.Igual("DICTA ESTA DIRECCIÓN A TUS AMIGOS", a.Encabezado, "cabecera");
            Afirmar.Igual("ENCENDIDA", a.Estado, "marca");
            Afirmar.Igual("100|101|102|103", string.Join("|", a.Octetos), "la de la VPN en grande");
            Afirmar.Cierto(a.Puerto == null, "puerto de siempre: no sale");
            Afirmar.Igual("Por tu VPN (Tailscale) · sirve desde cualquier casa", a.Explicacion, "bajo los números");
            Afirmar.Igual(Textos.EncendidaQueHacer, a.Franja, "qué hacer, en la franja");
            Afirmar.Cierto(!a.Aviso, "con VPN no es aviso");
            Afirmar.Igual("EN LA PARTIDA", a.ListaTitulo, "lista");
            Afirmar.Igual("1 DE 4", a.ListaCuenta, "cuenta");
            Afirmar.Igual(1, a.Filas.Count, "solo tú, y el recuadro de nadie aún");
            Afirmar.Igual("Anfitrión · tú", a.Filas[0].Estado, "tú");
            Afirmar.Igual("AÚN NO HA ENTRADO NADIE", a.NadieTitulo, "nadie aún: título"); // en mayúsculas (revisión f2-3, V7: cambio de requisito)
            Afirmar.Igual("ELEGIR PRISIÓN|COPIAR DIRECCIÓN|CERRAR PARTIDA LAN", string.Join("|", a.Botones.ConvertAll(x => x.Titulo).ToArray()), "botones del diseño");
            Afirmar.Igual(Textos.BotonCopiarTexto, a.Botones[1].Detalle, "con su explicación");
            Afirmar.Igual("1", a.Otras.Lateral, "una dirección más (la Wi-Fi)");
            Afirmar.Cierto(a.Otras.Habilitado, "otras direcciones habilitado");
            Afirmar.Igual(0, a.OtrasDirecciones.Count, "sin enseñarlas aún");
            a = PantallasLan.Anfitrion(b.V, 0, true);
            Afirmar.Igual("192.168.1.20", a.OtrasDirecciones[0].Titulo, "a la vista: la Wi-Fi");
            Afirmar.Igual("Wi-Fi · solo en tu misma casa", a.OtrasDirecciones[0].Detalle, "la Wi-Fi con su aviso entero");
            Afirmar.Igual(Textos.OtrasDireccionesVisibles, a.Otras.Detalle, "dice cómo ocultarlas");
            a = PantallasLan.Anfitrion(b.V, 1, true);
            Afirmar.Igual("192|168|1|20", string.Join("|", a.Octetos), "la Wi-Fi puesta en grande");
            Afirmar.Igual("Wi-Fi · solo en tu misma casa", a.Explicacion, "con su red");
            Afirmar.Cierto(a.Aviso, "la Wi-Fi en grande va en ámbar");
            Afirmar.Igual("100.101.102.103", a.OtrasDirecciones[0].Titulo, "y la de la VPN pasa a las otras");
            Afirmar.Igual("Por tu VPN (Tailscale)", a.OtrasDirecciones[0].Detalle, "en corto, como la lámina AnfitrionDenso");

            // Con un amigo dentro: filas con «Dentro» y huecos «Libre»; ya no se dice «elige ya la prisión».
            b.Juego.EnSala("0_Ana-R1", "IN_LEVEL", new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, "Bea", false, true));
            b.Paso(0.3);
            a = PantallasLan.Anfitrion(b.V, 0, false);
            Afirmar.Igual("2 DE 4", a.ListaCuenta, "dos de cuatro");
            Afirmar.Igual(4, a.Filas.Count, "cuatro filas");
            Afirmar.Igual("Bea|Dentro", a.Filas[1].Nombre + "|" + a.Filas[1].Estado, "el amigo dentro");
            Afirmar.Cierto(a.Filas[3].Libre && a.Filas[3].Nombre == "Libre", "hueco libre");
            Afirmar.Cierto(a.NadieTitulo == null, "ya no es «nadie aún»");
            Afirmar.Cierto(a.Franja == null, "con la prisión empezada no hay franja de qué hacer");

            // Sin VPN: aviso en ámbar y «Buscar otra vez» en la franja, no en la fila de botones.
            b = new Banco();
            b.Red.Lista.RemoveAt(1);
            b.M.Crear();
            a = PantallasLan.Anfitrion(b.V, 0, false);
            Afirmar.Cierto(a.Aviso, "sin VPN: aviso");
            Afirmar.Igual("Wi-Fi · solo sirve en tu misma casa", a.Explicacion, "bajo los números");
            Afirmar.Igual("Para jugar desde lejos, abre Tailscale, ZeroTier o Radmin.", a.Franja, "en la franja");
            Afirmar.Cierto(a.BuscarOtraVez, "buscar otra vez");
            Afirmar.Cierto(!a.Botones.Exists(x => x.Accion == TipoAccion.BuscarOtraVez), "no en la fila de abajo");
            Afirmar.Cierto(!a.Otras.Habilitado, "sin otras direcciones: deshabilitado");
            // Puerto distinto: sale.
            b = new Banco();
            b.Servidor.Fallo = System.Net.Sockets.SocketError.AddressAlreadyInUse;
            b.M.Crear();
            b.Servidor.Fallo = null;
            b.M.Ejecutar(TipoAccion.UsarOtroPuerto);
            a = PantallasLan.Anfitrion(b.V, 0, false);
            Afirmar.Igual("5057", a.Puerto, "el puerto, porque no es el de siempre");
            // Volver a entrar con un reciente.
            b.Config.Recordar("100.64.1.2", "Ana", "Centre Perks");
            b.M.CerrarPartida(true);
            i = PantallasLan.Inicio(b.V, true);
            Afirmar.Cierto(i.Volver.Habilitado, "con un reciente y la parte del invitado: habilitado");
            Afirmar.Igual("Partida de Ana · 100.64.1.2 · Centre Perks", i.Volver.Detalle, "con el anfitrión, la dirección y la prisión");
            Afirmar.Igual(PantallaLan.Inicio, PantallasLan.Elegir(b.V, PantallaLan.Anfitrion), "cerrada: vuelve al inicio");
        }
    }
}
