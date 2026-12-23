// La interfaz «JUGAR POR LAN» dentro del juego (dirección A de docs\DISENO-PANEL.md). Solo LEE ModeloLan.Vista y solo
// MANDA órdenes al modelo: no decide nada del modo LAN. Cada fotograma:
//  · si hay frontal, se asegura de que existan la ficha del menú y la pantalla propia (se vuelven a crear con cada frontal);
//  · con la pantalla abierta, elige qué vista toca (PantallasLan) y la rehace SOLO si su contenido cambió, devolviendo la
//    selección al mismo botón; navegación explícita calculada por geometría (Rejilla);
//  · los errores, las preguntas y los estados del invitado van en el diálogo del propio juego (T17DialogBox).
// Medidas: las del lienzo ×1,5 (unidades de referencia de 1920×1080). Los sprites del juego llevan su sombra FUERA del
// rectángulo (Piezas.Sombra); dentro de los paneles, margen claro de 15 por los cuatro lados (revisión visual F4/D1/D8).
using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Logging;
using EscapistsLAN.Logica;
using UnityEngine;
using UnityEngine.UI;

namespace EscapistsLAN.Interfaz
{
    public sealed class InterfazLan : MonoBehaviour
    {
        /// <summary>Fase 2 hecha: las fichas del invitado se pueden pulsar.</summary>
        public static bool InvitadoListo = true;

        // Medidas en unidades de referencia, relativas a la pantalla (= MenuBody, 1728×687). DISENO-PANEL.md, «Medidas».
        private const float Ancho = 1728, Alto = 687, Hueco = 36, AltoGrande = 490.5f, AltoFila = 160.5f, YFila = 526.5f;
        private const float AnchoAncha = 1260, XEstrecha = 1296, AnchoEstrecha = 432;
        /// <summary>Margen claro dentro de un panel: 10 del lienzo a cada lado, más el borde de 4 del sprite.</summary>
        private const float Margen = 15, Borde = 4;
        private const float DentroX = Borde + Margen, DentroArriba = Piezas.CabeceraAbajo + Margen;
        /// <summary>Hueco entre las piezas de la columna derecha (9 del lienzo).</summary>
        private const float HuecoColumna = 13.5f;
        /// <summary>Ilustración de las fichas grandes: 807×315 (269×105 ×3), con su marco de 4,5.</summary>
        private const float AnchoIlustracion = 807, AltoIlustracion = 315, MarcoIl = 4.5f;

        public ModeloLan Modelo;
        public ManualLogSource Registro;

        private MainFrontendMenu menu;
        private T17Button ficha;
        private PantallaMenuLan pantalla;
        private PantallaLan pedida = PantallaLan.Inicio;
        private PantallaLan actual;
        private int enGrande;
        private bool verOtras;
        private string firma;
        private GameObject vista;
        private readonly Dictionary<string, T17Button> botones = new Dictionary<string, T17Button>();
        private readonly List<Celda> celdas = new List<Celda>();
        private string leyenda;
        private T17DialogBox dialogo;
        private string dialogoClave;
        /// <summary>El texto que enseña la caja puesta: si solo cambia el texto, se cambia en ella (PantallasLan.Comparar).</summary>
        private string dialogoTexto;
        private T17DialogBox focoPendiente;
        private int focoIndice;
        private readonly Logica.FocoDialogo focoDialogo = new Logica.FocoDialogo();
        private readonly Logica.TeclaAtras teclaAtras = new Logica.TeclaAtras();
        private float reabrirDesde;
        private string seleccionarTras;
        /// <summary>La ficha del inicio por la que se entró en «Unirse» (LanUnirse o LanVolver): al volver, el foco va ahí.</summary>
        private string fichaDeEntrada;
        /// <summary>El último Dialogos() tenía un diálogo que enseñar (puesto o aún no).</summary>
        private bool dialogoPedido;
        /// <summary>Hasta cuándo se callan los botones mientras el diálogo pedido no se ve (ver DialogoEnCamino).</summary>
        private float callarHasta;
        private readonly CampoDireccion campoDir = new CampoDireccion();
        private readonly CampoNombre campoNombre = new CampoNombre();
        private bool nombrePuesto;

        public bool FichaCreada { get { return ficha != null; } }
        public bool PantallaAbierta { get { return pantalla != null && pantalla.gameObject.activeSelf; } }
        public PantallaLan Actual { get { return actual; } }
        public T17Button Ficha { get { return ficha; } }
        public PantallaMenuLan Pantalla { get { return pantalla; } }
        public IDictionary<string, T17Button> Botones { get { return botones; } }
        public CampoDireccion CampoDireccion { get { return campoDir; } }
        /// <summary>Para el laboratorio: la clave del diálogo propio que está puesto (null si ninguno) y si espera su respiro.</summary>
        public string DialogoClave { get { return dialogoClave; } }
        public bool DialogoEsperando { get { return Time.realtimeSinceStartup < reabrirDesde; } }
        public CampoNombre CampoNombre { get { return campoNombre; } }

        /// <summary>
        /// Cada parte en su propio try (revisión f2-3, C5): si una actualización del juego rompe la ficha o la pantalla, los
        /// diálogos LAN (también los de la prisión) siguen saliendo. Este método no nombra nada del juego: lo que lo toca va
        /// en métodos NoInlining, que fallan solos si un miembro desaparece (P53 lo comprueba leyendo la DLL).
        /// </summary>
        private void Update()
        {
            try { AsegurarConFreno(); }
            catch (Exception e) { Fallo("ficha y pantalla", e); }
            try { TecladoYVista(); }
            catch (Exception e) { Fallo("pantalla", e); }
            try { Dialogos(); }
            catch (Exception e) { Fallo("diálogos", e); }
            try { Velo(); }
            catch (Exception e) { Fallo("velo", e); }
        }

        /// <summary>La ficha y la pantalla; si falta algo o falla, se reintenta como mucho una vez por segundo.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void AsegurarConFreno()
        {
            if (Piezas.Callar == null) Piezas.Callar = BotonesCallados;
            if (Time.realtimeSinceStartup < proximoAsegurar) return;
            try { Asegurar(); }
            catch (Exception e)
            {
                proximoAsegurar = Time.realtimeSinceStartup + Piezas.EsperaEntreBusquedas;
                Fallo("ficha y pantalla", e);
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void TecladoYVista()
        {
            if (!PantallaAbierta) return;
            try { Teclado(); }
            catch (Exception e) { Fallo("teclado", e); }
            Refrescar();
        }

        private float proximoAsegurar;
        private readonly Dictionary<string, string> fallos = new Dictionary<string, string>();

        /// <summary>
        /// Cada fallo distinto se apunta una vez por parte, no en cada fotograma. «Distinto» incluye DÓNDE falló: todas las
        /// NullReferenceException traen el mismo mensaje (verificación f2-3, F10).
        /// </summary>
        private void Fallo(string parte, Exception e)
        {
            string s = Fallos.Firma(e), antes;
            if (fallos.TryGetValue(parte, out antes) && antes == s) return;
            fallos[parte] = s;
            if (Registro != null) Registro.LogError("Interfaz LAN (" + parte + "): " + e);
        }

        // ================================================================== ficha y pantalla, una vez por frontal

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void Asegurar()
        {
            FrontEndFlow f = FrontEndFlow.Instance;
            if (f == null || f.m_MainMenu == null || f.m_MainMenu.m_FrontEndTabableMenuTypes == null) return;
            RootMenu.MenuList_Container c;
            if (!f.m_MainMenu.m_FrontEndTabableMenuTypes.TryGetValue(FrontendRootMenu.FrontendMenuTypeToOpen.MainMenu, out c) || c == null
                || c.m_Menus == null || c.m_Menus.Count == 0)
                return;
            MainFrontendMenu m = c.m_Menus[0] as MainFrontendMenu;
            if (m == null) return;
            if (m != menu)
            {
                menu = m;
                ficha = null;
                pantalla = null;
                vista = null;
                firma = null;
            }
            if (ficha != null && pantalla != null) return;
            if (Piezas.Fuente() == null || Piezas.Original("FE_MediumButton_Normal_01") == null)
            {
                // Aún cargando (o una actualización quitó la pieza): se reintenta, pero como mucho una vez por segundo.
                proximoAsegurar = Time.realtimeSinceStartup + Piezas.EsperaEntreBusquedas;
                return;
            }
            Localizacion.PonerFijas();
            if (ficha == null) ficha = FichaMenu.Crear(menu, Abrir);
            if (pantalla == null) pantalla = PantallaMenuLan.Crear(menu, Atras);
            if (ficha != null && pantalla != null)
            {
                if (Registro != null) Registro.LogInfo("Interfaz LAN: ficha y pantalla puestas en el menú principal");
            }
            else
            {
                proximoAsegurar = Time.realtimeSinceStartup + Piezas.EsperaEntreBusquedas;
                Fallo("ficha y pantalla", new InvalidOperationException("no se pudo poner " + (ficha == null ? "la ficha del menú" : "la pantalla LAN")
                                                                         + " (¿cambió el menú principal del juego?)"));
            }
        }

        public void Abrir()
        {
            if (pantalla == null || menu == null || PantallaAbierta) return;
            pedida = PantallaLan.Inicio;
            verOtras = false;
            enGrande = 0;
            firma = null;
            Refrescar(); // construye la vista antes de Show: así Show selecciona su primer botón
            Gamer g = Gamer.GetPrimaryGamer();
            if (g != null) pantalla.Show(g, menu, menu.gameObject, true);
            Piezas.Clics.Cambio(); // debajo del puntero ya no está la ficha (B3)
        }

        /// <summary>B / Esc: oculta las otras direcciones, vuelve al inicio desde unirse o el nombre, o cierra la pantalla.</summary>
        private void Atras()
        {
            // En el hueco entre dos diálogos no hace nada, como Submit y el teclado del PC: cortaba al invitado y el diálogo
            // del resultado no salía (revisión del 17-dic, teclado-esc-en-el-hueco; MEDIDO en el barrido).
            if (!teclaAtras.AtrasPermitido(DialogoEnCamino(), Time.realtimeSinceStartup)) return;
            if (verOtras)
            {
                verOtras = false;
                seleccionarTras = "LanOtras"; // la lista se cierra: el foco vuelve a quien la abrió (auditoría teclado-otras-direcciones-pierde-foco)
                return;
            }
            if (actual == PantallaLan.Unirse || actual == PantallaLan.Nombre)
            {
                VistaLan v = Modelo.Vista;
                if (v.Rol == RolLan.Invitado)
                {
                    // Entrando o saliendo no se corta con Esc (DISENO-PANEL.md: «Entrando» no ofrece cancelar).
                    if (v.Invitado == EstadoInvitado.Entrando || v.Invitado == EstadoInvitado.Saliendo || v.Invitado == EstadoInvitado.Dentro) return;
                    Modelo.Cancelar();
                }
                pedida = PantallaLan.Inicio;
                seleccionarTras = actual == PantallaLan.Unirse ? (fichaDeEntrada ?? "LanUnirse") : "LanNombre";
                return;
            }
            if (pantalla == null) return;
            pantalla.Close();
            // Al volver, la selección en la ficha: el menú la habría perdido al ocultarse mientras la pantalla estaba
            // abierta y se iría a JUGAR (MEDIDO 27-nov).
            if (ficha != null) Piezas.Seleccionar(ficha.gameObject);
        }

        // ================================================================== teclado de verdad en unirse y nombre

        /// <summary>
        /// Los números (y el punto, Retroceso y Ctrl+V) van a las casillas; las letras, al nombre. Tras escribir, la
        /// selección pasa a UNIRSE / GUARDAR NOMBRE: así Intro hace eso (DISENO-PANEL.md, «Navegación», teclado).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void Teclado()
        {
            if (T17DialogBoxManager.HasAnyOpenDialogs() || DialogoEnCamino()) return;
            string s = Input.inputString ?? string.Empty;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool algo = false;
            if (actual == PantallaLan.Unirse)
            {
                if (ctrl && Input.GetKeyDown(KeyCode.V))
                {
                    campoDir.Poner(GUIUtility.systemCopyBuffer);
                    algo = true;
                }
                else
                {
                    foreach (char c in s)
                    {
                        if (c >= '0' && c <= '9') campoDir.Digito(c);
                        else if (c == '.' || c == ',') campoDir.Punto();
                        else if (c == '\b') campoDir.Borrar();
                        else continue;
                        algo = true;
                    }
                }
                if (algo) seleccionarTras = "LanUnirseYa";
            }
            else if (actual == PantallaLan.Nombre && !ctrl)
            {
                foreach (char c in s)
                {
                    if (c == '\b') campoNombre.Borrar();
                    else if (c == '\n' || c == '\r' || char.IsControl(c)) continue;
                    else campoNombre.Letra(c, true);
                    algo = true;
                }
                if (algo) seleccionarTras = "LanGuardarNombre";
            }
        }

        // ================================================================== vista de la pantalla

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void Refrescar()
        {
            VistaLan v = Modelo.Vista;
            PantallaLan p = PantallasLan.Elegir(v, pedida);
            if (p == PantallaLan.Nombre && !nombrePuesto)
            {
                campoNombre.Poner(v.Nombre);
                nombrePuesto = true;
            }
            if (p != PantallaLan.Nombre) nombrePuesto = false;
            string f;
            object contenido;
            switch (p)
            {
                case PantallaLan.Anfitrion:
                    ContenidoAnfitrion a = PantallasLan.Anfitrion(v, enGrande, verOtras);
                    contenido = a;
                    f = "A|" + Firma(a);
                    break;
                case PantallaLan.Unirse:
                    ContenidoUnirse u = PantallasLan.Unirse(v, campoDir);
                    contenido = u;
                    f = "U|" + Firma(u);
                    break;
                case PantallaLan.Nombre:
                    ContenidoNombre n = PantallasLan.Nombre(v, campoNombre);
                    contenido = n;
                    f = "N|" + Firma(n);
                    break;
                default:
                    ContenidoInicio i = PantallasLan.Inicio(v, InvitadoListo);
                    contenido = i;
                    f = "I|" + Firma(i);
                    break;
            }
            // Rewired entrega el clic al mismo objeto que recibió la pulsación. Conserva ese objeto hasta que termine
            // el clic, aunque cambie el texto de la dirección o se refresque la lista mientras se sujeta el botón.
            bool pulsando = PantallaAbierta && p == actual && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0));
            if (vista == null || (f != firma && !pulsando))
            {
                GameObject antes = Piezas.Seleccionado();
                string sel = antes != null && botones.ContainsValue(antes.GetComponent<T17Button>()) ? antes.name : null;
                bool otraPantalla = vista == null || p != actual, salto = seleccionarTras != null;
                Reconstruir(p, contenido);
                firma = f;
                actual = p;
                T17Button b;
                if (seleccionarTras != null && botones.TryGetValue(seleccionarTras, out b) && b.IsInteractable()) Piezas.Seleccionar(b.gameObject);
                else if (sel != null && botones.TryGetValue(sel, out b) && b.IsInteractable()) Piezas.Seleccionar(b.gameObject);
                else if (sel != null || antes == null) Piezas.Seleccionar(Primero());
                seleccionarTras = null;
                // Otra pantalla debajo del puntero (B3), o el foco que la pulsación lleva a otro botón de la misma vista: la
                // segunda pulsación rápida caería ahí (Logica\DobleClic.CambiaLoDeDebajo).
                GameObject ahora = Piezas.Seleccionado();
                if (DobleClic.CambiaLoDeDebajo(otraPantalla, salto, sel, ahora == null ? null : ahora.name)) Piezas.Clics.Cambio();
            }
            // La barra de ayudas del juego: primero volver y después seleccionar, con su clave (revisión visual F12).
            string ley = Localizacion.LeyendaAtrasSeleccionar();
            if (ley != leyenda && pantalla != null)
            {
                leyenda = ley;
                if (PantallaAbierta) pantalla.SetNewLegendTag(ley);
                else pantalla.m_LegendLocalisationTag = ley;
            }
            if (pantalla != null) pantalla.m_TopSelectable = Primero() == null ? null : Primero().GetComponent<T17Button>();
            // Que la selección no se quede fuera de la pantalla (ni encima de un diálogo del juego).
            if (PantallaAbierta && !T17DialogBoxManager.HasAnyOpenDialogs())
            {
                GameObject s = Piezas.Seleccionado();
                T17Button sb = s == null ? null : s.GetComponent<T17Button>();
                if (s == null || !s.activeInHierarchy || sb == null || !botones.ContainsValue(sb) || !sb.IsInteractable()) Piezas.Seleccionar(Primero());
            }
        }

        private GameObject Primero()
        {
            foreach (Celda c in celdas)
            {
                T17Button b;
                if (c.Activa && botones.TryGetValue(c.Id, out b)) return b.gameObject;
            }
            return null;
        }

        private void Reconstruir(PantallaLan p, object contenido)
        {
            if (vista != null)
            {
                vista.SetActive(false);
                Destroy(vista);
            }
            botones.Clear();
            celdas.Clear();
            RectTransform raiz = Piezas.Nodo(pantalla.transform, "Vista" + p, 0, 0, Ancho, Alto);
            vista = raiz.gameObject;
            switch (p)
            {
                case PantallaLan.Anfitrion: VistaAnfitrion(raiz, (ContenidoAnfitrion)contenido); break;
                case PantallaLan.Unirse: VistaUnirse(raiz, (ContenidoUnirse)contenido); break;
                case PantallaLan.Nombre: VistaNombre(raiz, (ContenidoNombre)contenido); break;
                default: VistaInicio(raiz, (ContenidoInicio)contenido); break;
            }
            Dictionary<string, Vecinos> nav = Rejilla.Calcular(celdas);
            foreach (KeyValuePair<string, T17Button> kv in botones)
            {
                Navigation n = new Navigation();
                n.mode = Navigation.Mode.Explicit;
                Vecinos v;
                if (nav.TryGetValue(kv.Key, out v))
                {
                    n.selectOnUp = Boton(v.Arriba);
                    n.selectOnDown = Boton(v.Abajo);
                    n.selectOnLeft = Boton(v.Izquierda);
                    n.selectOnRight = Boton(v.Derecha);
                }
                kv.Value.navigation = n;
            }
        }

        private T17Button Boton(string id)
        {
            T17Button b;
            return id != null && botones.TryGetValue(id, out b) ? b : null;
        }

        /// <summary>El rectángulo de la celda es el de la pieza en la vista (para la navegación por geometría).</summary>
        private void Registrar(T17Button b, BotonLan d, float x, float y, float ancho, float alto)
        {
            b.interactable = d.Habilitado;
            botones[d.Id] = b;
            celdas.Add(new Celda(d.Id, x, y, ancho, alto) { Activa = d.Habilitado });
        }

        // ------------------------------------------------------------------ piezas compuestas

        // Cortes de 9 piezas (izquierda, abajo, derecha, arriba en píxeles del sprite, CON los 3 de sombra). Arriba 35: la
        // cabecera y su raya (filas 5-34) no se estiran. Abajo 34 y derecha 12 en el grande: su trama de luz (filas 7-13
        // desde abajo) y el sombreado de la esquina (hasta la fila 32) tampoco (MEDIDO en el sprite, 27-nov).
        private static Sprite GrandeNormal { get { return Piezas.Cortado("FE_LargeButton_Normal_01", 6, 34, 12, 35); } }
        private static Sprite GrandeSel { get { return Piezas.Cortado("FE_LargeButton_Highlight_01", 6, 34, 12, 35); } }
        private static Sprite MedioNormal { get { return Piezas.Cortado("FE_MediumButton_Normal_01", 6, 6, 6, 35); } }
        private static Sprite MedioSel { get { return Piezas.Cortado("FE_MediumButton_Highlight_01", 6, 6, 6, 35); } }

        /// <summary>Título en la banda de la cabecera de un sprite (filas 4-64), centrado en vertical (revisión visual F5).</summary>
        private static Text TituloDeCabecera(Transform t, string nombre, float x, float ancho, int tam, TextAnchor al)
        {
            return Piezas.Texto(t, nombre, x, Piezas.CabeceraArriba + 6, ancho, Piezas.CabeceraAbajo - Piezas.CabeceraArriba - 12, tam, Piezas.TextoCabecera, al);
        }

        /// <summary>Ficha grande del inicio: cabecera, ilustración propia de 807×315 en su marco y franja con qué hace.</summary>
        private T17Button FichaGrande(Transform padre, BotonLan d, float x, float y, float ancho, float alto, string ilustracion, Action alPulsar)
        {
            T17Button b = Piezas.Boton(padre, d.Id, x, y, ancho, alto, GrandeNormal, GrandeSel, alPulsar);
            Resalte r = b.GetComponent<Resalte>();
            Transform t = b.transform;
            Text tit = TituloDeCabecera(t, "Titulo", 18, ancho - 36, 33, TextAnchor.MiddleLeft);
            tit.text = d.Titulo;
            r.Texto(tit);
            // Marco y franja entre la cabecera y el borde de abajo. La esquina de la ilustración cae en múltiplos de 3 de
            // referencia (absoluta: x 114 o 996, y 336) para que cada píxel del dibujo sean 2, 3 o 4 píxeles enteros a
            // 720p, 1080p y 1440p; con 1,5 de más a 1080p empezaba en medio píxel y salían rachas de 2 y 4 (MEDIDO 27-nov,
            // 1,6 % de rachas desiguales; 0 % a 720p y 1440p). Por eso el marco va 1,5 a la izquierda del centro.
            float anchoMarco = AnchoIlustracion + 2 * MarcoIl, altoMarco = AltoIlustracion + 2 * MarcoIl, altoFranja = 69;
            float mx = (ancho - anchoMarco) / 2 - 1.5f, my = 82 - MarcoIl;
            Image marco = Piezas.Caja(t, "Marco", mx, my, anchoMarco, altoMarco, Piezas.MarcoIlustracion);
            r.Franja(marco);
            RawImage il = Piezas.Ilustracion(marco.transform, "Ilustracion", MarcoIl, MarcoIl, AnchoIlustracion, AltoIlustracion, Recursos.Textura(ilustracion));
            r.Ilustracion(il, Recursos.Gris(ilustracion));
            float yFranja = my + altoMarco + MarcoIl;
            Image franja = Piezas.Caja(t, "Franja", mx, yFranja, anchoMarco, altoFranja, Piezas.CajaInterior);
            r.Franja(franja);
            Text det = Piezas.Texto(t, "Detalle", mx + 18, yFranja, anchoMarco - 36, altoFranja, 26, Piezas.TextoCuerpo, TextAnchor.MiddleLeft);
            det.text = d.Detalle;
            r.Texto(det);
            Registrar(b, d, x, y, ancho, alto);
            return b;
        }

        /// <summary>Ficha mediana (los botones de abajo): cabecera con título (y algo a la derecha) y una línea que explica.</summary>
        private T17Button FichaMediana(Transform padre, BotonLan d, float x, float y, float ancho, float alto, Action alPulsar)
        {
            T17Button b = Piezas.Boton(padre, d.Id, x, y, ancho, alto, MedioNormal, MedioSel, alPulsar);
            Resalte r = b.GetComponent<Resalte>();
            Transform t = b.transform;
            float lat = string.IsNullOrEmpty(d.Lateral) ? 0 : 150;
            Text tit = TituloDeCabecera(t, "Titulo", 18, ancho - 36 - lat, 26, TextAnchor.MiddleLeft);
            tit.text = d.Titulo;
            r.Texto(tit);
            if (lat > 0)
            {
                Text l = TituloDeCabecera(t, "Lateral", ancho - 18 - lat, lat, 22, TextAnchor.MiddleRight);
                l.text = d.Lateral;
                r.Texto(l);
            }
            Text det = Piezas.Texto(t, "Detalle", 18, Piezas.CabeceraAbajo, ancho - 36, alto - Piezas.CabeceraAbajo - Borde, 22, Piezas.TextoCuerpo, TextAnchor.MiddleLeft);
            det.text = d.Detalle;
            r.Texto(det);
            Registrar(b, d, x, y, ancho, alto);
            return b;
        }

        /// <summary>Botón dibujado con un título (y una línea debajo, o algo a la derecha): filas, teclas, direcciones.</summary>
        private T17Button BotonFila(Transform padre, BotonLan d, float x, float y, float ancho, float alto, bool principal, int tamTitulo, Action alPulsar)
        {
            T17Button b = Piezas.BotonDibujado(padre, d.Id, x, y, ancho, alto, principal, alPulsar);
            Resalte r = b.GetComponent<Resalte>();
            Transform t = b.transform;
            bool dos = !string.IsNullOrEmpty(d.Detalle);
            Text tit = Piezas.Texto(t, "Titulo", 18, dos ? 9 : 0, ancho - 36, dos ? alto * 0.48f : alto, tamTitulo, Piezas.TextoCabecera,
                                    dos ? TextAnchor.UpperLeft : TextAnchor.MiddleCenter);
            tit.text = d.Titulo;
            r.Texto(tit);
            if (dos)
            {
                Text det = Piezas.Texto(t, "Detalle", 18, alto * 0.5f, ancho - 36, alto * 0.5f - 9, Math.Max(16, tamTitulo * 2 / 3), Piezas.TextoCuerpo, TextAnchor.LowerRight);
                det.text = d.Detalle;
                r.Texto(det);
            }
            Registrar(b, d, x, y, ancho, alto);
            return b;
        }

        /// <summary>
        /// Recuadro de «otras direcciones»: la dirección arriba y la red debajo, alineada a la izquierda con ella, en letra de
        /// 18 de referencia (sin encoger) y a 18 del marco: al lado de las cifras no cabe (revisión f2-3, V9).
        /// </summary>
        private T17Button OtraDireccion(Transform padre, BotonLan d, float x, float y, float ancho, float alto, Action alPulsar)
        {
            T17Button b = Piezas.BotonDibujado(padre, d.Id, x, y, ancho, alto, false, alPulsar);
            Resalte r = b.GetComponent<Resalte>();
            Text tit = Piezas.Texto(b.transform, "Titulo", 18, 9, ancho - 36, 39, 30, Piezas.TextoCabecera, TextAnchor.MiddleLeft);
            tit.text = d.Titulo;
            r.Texto(tit);
            Text red = Piezas.Texto(b.transform, "Detalle", 18, 48, ancho - 36, alto - 48 - 9, 18, Piezas.TextoCuerpo, TextAnchor.UpperLeft);
            red.resizeTextForBestFit = false;
            red.text = d.Detalle ?? string.Empty;
            r.Texto(red);
            Registrar(b, d, x, y, ancho, alto);
            return b;
        }

        /// <summary>Panel claro con sprite del juego y su título en la banda de la cabecera.</summary>
        private static RectTransform PanelConTitulo(Transform padre, string nombre, float x, float y, float ancho, float alto, string titulo)
        {
            RectTransform p = Piezas.Panel(padre, nombre, x, y, ancho, alto, GrandeNormal);
            TituloDeCabecera(p, "Encabezado", 18, ancho - 36, 33, TextAnchor.MiddleLeft).text = titulo;
            return p;
        }

        // ------------------------------------------------------------------ inicio (lámina Inicio.dc.html)

        private void VistaInicio(Transform raiz, ContenidoInicio c)
        {
            float w = (Ancho - Hueco) / 2;
            FichaGrande(raiz, c.Crear, 0, 0, w, AltoGrande, Recursos.CrearPartida, delegate { Modelo.Ejecutar(TipoAccion.Crear); });
            FichaGrande(raiz, c.Unirse, w + Hueco, 0, w, AltoGrande, Recursos.Unirse, delegate
            {
                fichaDeEntrada = "LanUnirse";
                pedida = PantallaLan.Unirse;
            });
            FichaMediana(raiz, c.Volver, 0, YFila, AnchoAncha, AltoFila, delegate
            {
                VistaLan v = Modelo.Vista;
                if (v.Recientes != null && v.Recientes.Count > 0) campoDir.Poner(v.Recientes[0].Direccion);
                fichaDeEntrada = "LanVolver";
                pedida = PantallaLan.Unirse;
                Modelo.UnirseUltima();
            });
            FichaMediana(raiz, c.Nombre, XEstrecha, YFila, AnchoEstrecha, AltoFila, delegate { pedida = PantallaLan.Nombre; });
        }

        // ------------------------------------------------------------------ anfitrión (láminas Main, AnfitrionDenso y EstadosAnfitrion)

        private void VistaAnfitrion(Transform raiz, ContenidoAnfitrion c)
        {
            // Panel izquierdo: «DICTA ESTA DIRECCIÓN…» con la dirección en grande.
            RectTransform t = PanelConTitulo(raiz, "Direccion", 0, 0, AnchoAncha, AltoGrande, c.Encabezado);
            if (!string.IsNullOrEmpty(c.Estado))
            {
                Text e = TituloDeCabecera(t, "Estado", AnchoAncha - 18 - 240, 240, 24, TextAnchor.MiddleRight);
                e.resizeTextForBestFit = false;
                e.text = c.Estado;
                float x = AnchoAncha - 18 - e.preferredWidth - 30;
                Image m = Piezas.Caja(t, "Marca", x, 25, 18, 18, Piezas.TextoCabecera);
                Piezas.Caja(m.transform, "Verde", 3, 3, 12, 12, Piezas.Verde);
            }
            float izq = DentroX, ancho = AnchoAncha - 2 * DentroX, abajo = AltoGrande - DentroX;
            // La franja de información (y el aviso de «Dirección copiada», que se va solo: revisión visual F8/D7).
            bool mensaje = !string.IsNullOrEmpty(c.Mensaje);
            if (c.Franja != null || c.BuscarOtraVez || mensaje)
            {
                float altoF = 66, yF = abajo - altoF;
                Piezas.Caja(t, "Franja", izq, yF, ancho, altoF, Piezas.CajaInterior);
                float anchoTexto = ancho - 42 - (c.BuscarOtraVez ? 300 : 0);
                Text ft = Piezas.Texto(t, "FranjaTexto", izq + 21, yF, anchoTexto, altoF, 24, mensaje ? Piezas.Verde : Piezas.TextoCuerpo, TextAnchor.MiddleLeft);
                ft.text = mensaje ? c.Mensaje : c.Franja ?? string.Empty;
                if (c.BuscarOtraVez)
                {
                    BotonLan d = new BotonLan { Id = "LanBuscarOtraVez", Titulo = Textos.BotonBuscarOtraVez.ToUpperInvariant() };
                    float bx = izq + ancho - 12 - 280, by = yF + 6;
                    BotonFila(t, d, bx, by, 280, altoF - 12, true, 22, delegate { Modelo.Ejecutar(TipoAccion.BuscarOtraVez); });
                }
                abajo = yF - Margen;
            }
            if (c.OtrasDirecciones.Count > 0)
            {
                // Las otras direcciones, dibujadas: sin el halo del sprite sobre el panel claro (revisión visual F11/D6).
                float altoO = 99, yO = abajo - altoO, w = (ancho - Margen * (c.OtrasDirecciones.Count - 1)) / c.OtrasDirecciones.Count;
                for (int i = 0; i < c.OtrasDirecciones.Count; i++)
                {
                    BotonLan d = c.OtrasDirecciones[i];
                    int indice = int.Parse(d.Id.Substring("LanDir".Length));
                    OtraDireccion(t, d, izq + i * (w + Margen), yO, w, altoO, delegate { enGrande = indice; verOtras = false; seleccionarTras = "LanOtras"; });
                }
                abajo = yO - Margen;
            }
            PantallaDeDireccion(t, c, izq, DentroArriba, ancho, abajo - DentroArriba);

            // Fila de abajo: Elegir prisión · Copiar dirección · Cerrar partida LAN (lo que diga el modelo).
            int n = Math.Max(1, c.Botones.Count);
            float wb = (AnchoAncha - Hueco * (n - 1)) / n;
            for (int i = 0; i < c.Botones.Count; i++)
            {
                BotonLan d = c.Botones[i];
                TipoAccion accion = d.Accion;
                FichaMediana(raiz, d, i * (wb + Hueco), YFila, wb, AltoFila, delegate { Pulsar(accion); });
            }

            ColumnaDerecha(raiz, c);
            FichaMediana(raiz, c.Otras, XEstrecha, YFila, AnchoEstrecha, AltoFila, delegate { verOtras = !verOtras; });
        }

        /// <summary>
        /// Columna derecha del anfitrión (Main.dc.html 65-79, EstadosAnfitrion.dc.html 22-31): cabecera de 60 con su tono,
        /// filas de 84, la caja de «nadie aún» de 210 con el contenido centrado, todas de 432 y separadas 13,5 (revisión
        /// visual F1/D4/D5), y la fila de quien no se dejó entrar (bloque V).
        /// </summary>
        private void ColumnaDerecha(Transform raiz, ContenidoAnfitrion c)
        {
            float x = XEstrecha, w = AnchoEstrecha;
            Piezas.PartesMarco cab = Piezas.Fila(raiz, "Lista", x, 0, w, ColumnaAnfitrion.Cabecera, Piezas.CabeceraLista, Piezas.FiloFila);
            Piezas.Texto(cab.Rt, "Titulo", 15, 0, w - 30 - 140, 60, 22, Piezas.TextoCabecera, TextAnchor.MiddleLeft).text = c.ListaTitulo;
            if (c.ListaCuenta != null)
                Piezas.Texto(cab.Rt, "Cuenta", w - 15 - 140, 0, 140, 60, 22, Piezas.TextoCabecera, TextAnchor.MiddleRight).text = c.ListaCuenta;
            // Reparto (y su prueba, P54): ColumnaAnfitrion. Acaba abajo del panel grande de la izquierda (revisión f2-3, V7).
            int jugadores = 0, libres = 0;
            foreach (FilaJugadorLan fj in c.Filas) if (fj.Libre) libres++; else jugadores++;
            List<FilaJugadorLan> deJugador = c.Filas.FindAll(f => !f.Libre), deLibre = c.Filas.FindAll(f => f.Libre);
            foreach (ColumnaAnfitrion.Pieza pz in ColumnaAnfitrion.Repartir(jugadores, libres, c.NadieTitulo != null, c.Rechazado != null))
            {
                float y = pz.Y, alto = pz.Alto;
                if (pz.Tipo == ColumnaAnfitrion.Tipo.Libre)
                {
                    Piezas.PartesMarco l = Piezas.Fila(raiz, "Libre" + pz.Indice, x, y, w, alto, Piezas.Libre, Piezas.FiloLibre);
                    Piezas.Texto(l.Rt, "Texto", 15, 0, w - 30, alto, 21, Piezas.TextoLibre, TextAnchor.MiddleLeft).text = deLibre[pz.Indice].Nombre;
                }
                else if (pz.Tipo == ColumnaAnfitrion.Tipo.Jugador)
                {
                    FilaJugadorLan fj = deJugador[pz.Indice];
                    Piezas.PartesMarco f = Piezas.Fila(raiz, "Jugador" + pz.Indice, x, y, w, alto, Piezas.FilaClara, Piezas.FiloFila);
                    Color ce = fj.Entrando ? Piezas.BordeSel : Piezas.TextoCuerpo;
                    if (alto >= ColumnaAnfitrion.Fila - 0.01f)
                    {
                        Piezas.Texto(f.Rt, "Nombre", 15, 9, w - 30, 33, 21, Piezas.TextoCabecera, TextAnchor.MiddleLeft).text = fj.Nombre;
                        Piezas.Texto(f.Rt, "Estado", 15, 42, w - 30, 33, 18, ce, TextAnchor.MiddleRight).text = fj.Estado;
                    }
                    else
                    {
                        // Apretada (cuatro jugadores y el rechazado): nombre y estado en la misma línea.
                        Piezas.Texto(f.Rt, "Nombre", 15, 0, w - 30 - 130, alto, 21, Piezas.TextoCabecera, TextAnchor.MiddleLeft).text = fj.Nombre;
                        Piezas.Texto(f.Rt, "Estado", w - 15 - 125, 0, 125, alto, 18, ce, TextAnchor.MiddleRight).text = fj.Estado;
                    }
                }
                else if (pz.Tipo == ColumnaAnfitrion.Tipo.Caja)
                {
                    // Mismo marco y filo que sus hermanas (Piezas.Fila), texto en la x de la cabecera y las filas (15).
                    Piezas.PartesMarco caja = Piezas.Fila(raiz, "Nadie", x, y, w, alto, Piezas.Cuerpo, Piezas.FiloFila);
                    Text ti = Piezas.Texto(caja.Rt, "Titulo", 15, 0, w - 30, 36, 22, Piezas.TextoCabecera, TextAnchor.MiddleLeft);
                    ti.text = c.NadieTitulo;
                    Text tx = Piezas.Texto(caja.Rt, "Texto", 15, 0, w - 30, 120, 21, Piezas.TextoCuerpo, TextAnchor.UpperLeft);
                    tx.resizeTextForBestFit = false;
                    tx.text = c.NadieTexto ?? string.Empty;
                    // Centrado en vertical: título, 9 de hueco y el texto con su alto real.
                    float altoTexto = Math.Min(alto - 36 - 9 - 2 * 15, tx.preferredHeight);
                    float y0 = (alto - (36 + 9 + altoTexto)) / 2;
                    Piezas.Colocar((RectTransform)ti.transform, 15, y0, w - 30, 36);
                    Piezas.Colocar((RectTransform)tx.transform, 15, y0 + 45, w - 30, altoTexto + 6);
                }
                else if (pz.Tipo == ColumnaAnfitrion.Tipo.Rechazado)
                {
                    FilaRechazado(raiz, c, x, y, w, alto);
                }
            }
        }

        private void FilaRechazado(Transform raiz, ContenidoAnfitrion c, float x, float y, float w, float altoRechazado)
        {
            {
                string ip = c.RechazadoIp;
                BotonLan d = c.Rechazado;
                T17Button b = Piezas.BotonDibujado(raiz, d.Id, x, y, w, altoRechazado, false, delegate { Modelo.PedirDejarEntrar(ip); });
                Resalte r = b.GetComponent<Resalte>();
                Text ti = Piezas.Texto(b.transform, "Titulo", 15, 9, w - 30, 36, 21, Piezas.TextoCabecera, TextAnchor.MiddleLeft);
                ti.text = d.Titulo;
                r.Texto(ti);
                Text tx = Piezas.Texto(b.transform, "Detalle", 15, 45, w - 30, altoRechazado - 54, 18, Piezas.TextoCuerpo, TextAnchor.UpperLeft);
                tx.text = d.Detalle;
                r.Texto(tx);
                Registrar(b, d, x, y, w, altoRechazado);
            }
        }

        /// <summary>La pantalla oscura con la dirección en grande (cifras blancas y puntos amarillos, como el reloj del juego).</summary>
        private void PantallaDeDireccion(Transform padre, ContenidoAnfitrion c, float x, float y, float ancho, float alto)
        {
            RectTransform p = Piezas.Recuadro(padre, "Pantalla", x, y, ancho, alto, Piezas.Borde, Piezas.PantallaMarco, Piezas.Pantalla);
            // Cifras (130) + 9 + línea de la red (36), centrado en vertical. La línea de la red se queda SIEMPRE (F8/D7).
            const float altoCifras = 130, altoLinea = 36;
            float yNum = Math.Max(9, (alto - (altoCifras + 9 + altoLinea)) / 2);
            if (c.Octetos != null)
            {
                List<Text> cifras = new List<Text>();
                float total = 0;
                const int tam = 126;
                foreach (string o in c.Octetos)
                {
                    Text tx = Piezas.Texto(p, "Cifras", 0, yNum, 400, altoCifras, tam, Color.white, TextAnchor.LowerLeft);
                    tx.resizeTextForBestFit = false;
                    tx.horizontalOverflow = HorizontalWrapMode.Overflow;
                    tx.verticalOverflow = VerticalWrapMode.Overflow; // la línea de esta fuente a 126 no cabe en 130 y Truncate no la pinta
                    tx.text = o;
                    cifras.Add(tx);
                    total += tx.preferredWidth;
                }
                float gap = 18, punto = 21;
                total += (cifras.Count - 1) * (punto + 2 * gap);
                Text puerto = null;
                float anchoPuerto = 0;
                if (c.Puerto != null)
                {
                    puerto = Piezas.Texto(p, "Puerto", 0, yNum + 30, 300, 90, 66, Piezas.Seleccion, TextAnchor.MiddleCenter);
                    puerto.resizeTextForBestFit = false;
                    puerto.horizontalOverflow = HorizontalWrapMode.Overflow;
                    puerto.verticalOverflow = VerticalWrapMode.Overflow;
                    puerto.text = c.Puerto;
                    anchoPuerto = puerto.preferredWidth + 36;
                    total += 27 + anchoPuerto;
                }
                float cx = Math.Max(9, (ancho - total) / 2);
                for (int i = 0; i < cifras.Count; i++)
                {
                    RectTransform rt = (RectTransform)cifras[i].transform;
                    float w = cifras[i].preferredWidth;
                    Piezas.Colocar(rt, cx, yNum, w + 2, altoCifras);
                    cx += w;
                    if (i < cifras.Count - 1)
                    {
                        Piezas.Caja(p, "Punto", cx + gap, yNum + altoCifras - 20 - punto, punto, punto, Piezas.Seleccion);
                        cx += punto + 2 * gap;
                    }
                }
                if (puerto != null)
                {
                    RectTransform caja = Piezas.Recuadro(p, "CajaPuerto", cx + 27, yNum + 6, anchoPuerto, 124, Piezas.Hex("f8e04d"), Piezas.Pantalla, Piezas.Pantalla, 4.5f);
                    Text etiqueta = Piezas.Texto(caja, "Etiqueta", 0, 10, anchoPuerto, 24, 18, Piezas.Seleccion, TextAnchor.MiddleCenter);
                    etiqueta.text = Textos.Puerto;
                    puerto.transform.SetParent(caja, false);
                    Piezas.Colocar((RectTransform)puerto.transform, 0, 34, anchoPuerto, 84);
                }
            }
            float yEx = c.Octetos == null ? (alto - altoLinea) / 2 : yNum + altoCifras + 9;
            Text ex = Piezas.Texto(p, "Explicacion", 18, yEx, ancho - 36, altoLinea, 24, c.Aviso ? Piezas.Ambar : Piezas.TextoPantalla, TextAnchor.MiddleCenter);
            ex.text = c.Explicacion ?? string.Empty;
        }

        private void Pulsar(TipoAccion a)
        {
            switch (a)
            {
                case TipoAccion.ElegirPrision:
                    // Lo que haría el jugador: cerrar esta pantalla y entrar en JUGAR (la primera ficha del menú).
                    T17Button jugar = menu == null ? null : menu.m_TopSelectable as T17Button;
                    if (pantalla != null) pantalla.Close();
                    if (jugar != null) jugar.onClick.Invoke();
                    break;
                case TipoAccion.CopiarDireccion:
                    VistaLan v = Modelo.Vista;
                    int i = Math.Max(0, Math.Min(enGrande, v.Direcciones.Count - 1));
                    Modelo.CopiarDireccion(v.Direcciones.Count > 0 ? v.Direcciones[i].Texto : null);
                    break;
                default:
                    Modelo.Ejecutar(a);
                    break;
            }
        }

        // ------------------------------------------------------------------ unirse (lámina Unirse.dc.html; aviso de CualquierVpn.dc.html)

        private void VistaUnirse(Transform raiz, ContenidoUnirse c)
        {
            RectTransform t = PanelConTitulo(raiz, "Campo", 0, 0, AnchoAncha, Alto, c.Encabezado);
            float izq = DentroX, ancho = AnchoAncha - 2 * DentroX, y = DentroArriba;

            // Las cuatro casillas (y la del puerto): pantallas de números como la de la dirección del anfitrión.
            const float altoCasilla = 120, punto = 18, hueco = 15, anchoPuerto = 201;
            float anchoCasilla = (ancho - 3 * (punto + 2 * hueco) - (c.ConPuerto ? anchoPuerto + 2 * hueco : 0)) / 4;
            float cx = izq;
            for (int i = 0; i < 4; i++)
            {
                Casilla(t, "Casilla" + i, cx, y, anchoCasilla, altoCasilla, c.Octetos[i], c.Foco == i, 78, Color.white, null);
                cx += anchoCasilla;
                if (i < 3)
                {
                    Piezas.Caja(t, "Punto" + i, cx + hueco, y + altoCasilla - 21 - punto, punto, punto, Piezas.TextoCabecera);
                    cx += punto + 2 * hueco;
                }
            }
            if (c.ConPuerto) Casilla(t, "CasillaPuerto", cx + 2 * hueco, y, anchoPuerto, altoCasilla, c.Puerto, c.Foco == 4, 57, Piezas.Seleccion, Textos.Puerto);
            y += altoCasilla + 9;

            // Lo que haya que decir bajo el campo (falta algo, dirección rara, entrando…).
            // Error y aviso con el mismo formato (franja, misma letra): error en rojo oscuro y aviso en ámbar oscuro, los dos
            // a 4,5:1 o más sobre la franja #bdd6df (#9b2c1f 4,9:1; #704a00 5,2:1). Revisión f2-3, V8.
            bool franja = c.Tono == TonoMensaje.Error || c.Tono == TonoMensaje.Aviso;
            Color color = c.Tono == TonoMensaje.Error ? Piezas.Hex("9b2c1f") : c.Tono == TonoMensaje.Aviso ? Piezas.Hex("704a00") : c.Tono == TonoMensaje.Bien ? Piezas.Hex("1f6b2c") : Piezas.TextoCuerpo;
            if (franja && !string.IsNullOrEmpty(c.Mensaje)) Piezas.Caja(t, "AvisoFondo", izq, y, ancho, 39, Piezas.CajaInterior);
            Piezas.Texto(t, "Mensaje", izq + (franja ? 15 : 0), y, ancho - 30, 39, 22, color, TextAnchor.MiddleLeft).text = c.Mensaje;
            y += 39 + 12;

            // Teclado numérico (3 × 4) a la izquierda; UNIRSE, el puerto y la explicación a la derecha.
            float abajo = Alto - DentroX, anchoTeclado = 495, altoTecla = (abajo - y - 3 * 12) / 4, anchoTecla = (anchoTeclado - 2 * 12) / 3;
            for (int i = 0; i < c.Teclas.Count; i++)
            {
                BotonLan d = c.Teclas[i];
                int fila = i / 3, col = i % 3;
                string id = d.Id;
                char letra = d.Titulo.Length == 1 ? d.Titulo[0] : '\b';
                BotonFila(t, d, izq + col * (anchoTecla + 12), y + fila * (altoTecla + 12), anchoTecla, altoTecla, false, letra == '\b' ? 22 : 39,
                          delegate { Tecla(letra); seleccionarTras = id; });
            }
            float xd = izq + anchoTeclado + 30, wd = ancho - anchoTeclado - 30;
            BotonFila(t, c.Unirse, xd, y, wd, 108, true, 45, UnirseYa);
            BotonFila(t, c.BotonPuerto, xd, y + 108 + 18, wd, 66, false, 22, delegate { campoDir.AlternarPuerto(); });
            Piezas.Caja(t, "Explicacion", xd, abajo - 108, wd, 108, Piezas.CajaInterior);
            Piezas.Texto(t, "ExplicacionTexto", xd + 21, abajo - 108, wd - 42, 108, 22, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.Explicacion;

            // Columna derecha: recientes (o las partidas entre las que elegir).
            float x = XEstrecha, w = AnchoEstrecha;
            Piezas.PartesMarco cab = Piezas.Fila(raiz, "Lista", x, 0, w, 60, Piezas.CabeceraLista, Piezas.FiloFila);
            Piezas.Texto(cab.Rt, "Titulo", 15, 0, w - 30, 60, 22, Piezas.TextoCabecera, TextAnchor.MiddleLeft).text = c.ListaTitulo;
            float yl = 60 + HuecoColumna;
            const float altoFila = 111;
            bool eligiendo = c.ListaTitulo == Textos.EligeLaPartida;
            for (int i = 0; i < c.Filas.Count; i++)
            {
                BotonLan d = c.Filas[i];
                T17Button b = Piezas.BotonDibujado(raiz, d.Id, x, yl, w, altoFila, false, eligiendo ? (Action)delegate { Modelo.Elegir(SalaDe(d.Id)); } : delegate
                {
                    campoDir.Poner(d.Detalle);
                    seleccionarTras = "LanUnirseYa";
                });
                Resalte r = b.GetComponent<Resalte>();
                Text n1 = Piezas.Texto(b.transform, "Nombre", 15, 6, w - 30, 30, 21, Piezas.TextoCabecera, TextAnchor.MiddleLeft);
                n1.text = d.Titulo;
                r.Texto(n1);
                Text n2 = Piezas.Texto(b.transform, "Direccion", 15, 36, w - 30, 36, 25, Piezas.TextoCabecera, TextAnchor.MiddleLeft);
                n2.text = d.Detalle;
                r.Texto(n2);
                Text n3 = Piezas.Texto(b.transform, "Prision", 15, 72, w - 30, 30, 18, Piezas.TextoCuerpo, TextAnchor.MiddleRight);
                n3.text = d.Lateral ?? string.Empty;
                r.Texto(n3);
                Registrar(b, d, x, yl, w, altoFila);
                yl += altoFila + HuecoColumna;
            }
            if (c.VacioTitulo != null)
            {
                Piezas.PartesMarco v = Piezas.Marco(raiz, "Vacio", x, yl, w, 270, Piezas.Borde, 4.5f, Piezas.MarcoClaro, 4.5f, Piezas.Cuerpo);
                Piezas.Texto(v.Rt, "Titulo", 24, 60, w - 48, 66, 24, Piezas.TextoCabecera, TextAnchor.LowerLeft).text = c.VacioTitulo;
                Piezas.Texto(v.Rt, "Texto", 24, 138, w - 48, 90, 21, Piezas.TextoCuerpo, TextAnchor.UpperLeft).text = c.VacioTexto;
            }
            if (c.ListaExplicacion != null)
            {
                const float altoEx = 120;
                Piezas.PartesMarco e = Piezas.Marco(raiz, "ListaExplicacion", x, Alto - altoEx, w, altoEx, Piezas.Borde, 4.5f, Piezas.MarcoClaro, 4.5f, Piezas.Cuerpo);
                Piezas.Texto(e.Rt, "Texto", 21, 9, w - 42, altoEx - 18, 21, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.ListaExplicacion;
            }
        }

        private string SalaDe(string id)
        {
            int i;
            VistaLan v = Modelo.Vista;
            if (!int.TryParse(id.Substring("LanSala".Length), out i) || i < 0 || i >= v.SalasParaElegir.Count) return null;
            return v.SalasParaElegir[i].Nombre;
        }

        /// <summary>
        /// Una casilla de números (pantalla oscura). La activa, con marco blanco y aro oscuro: en el juego el amarillo es solo
        /// lo seleccionado, y la casilla en la que se escribe no lo está (revisión f2-3, V1).
        /// </summary>
        private static void Casilla(Transform t, string nombre, float x, float y, float ancho, float alto, string texto, bool activa, int tam, Color color, string etiqueta)
        {
            if (activa) Piezas.Caja(t, nombre + "Aro", x - 4.5f, y - 4.5f, ancho + 9, alto + 9, Piezas.Borde);
            RectTransform r = Piezas.Recuadro(t, nombre, x, y, ancho, alto, activa ? Color.white : Piezas.Borde, Piezas.PantallaMarco, Piezas.Pantalla);
            if (etiqueta != null) Piezas.Texto(r, "Etiqueta", 0, 9, ancho, 21, 18, Piezas.Seleccion, TextAnchor.MiddleCenter).text = etiqueta;
            Text tx = Piezas.Texto(r, "Cifras", 0, etiqueta == null ? 0 : 24, ancho, alto - (etiqueta == null ? 0 : 30), tam, color, TextAnchor.MiddleCenter);
            tx.resizeTextForBestFit = false;
            tx.verticalOverflow = VerticalWrapMode.Overflow;
            tx.text = texto ?? string.Empty;
        }

        private void Tecla(char c)
        {
            if (c == '.') campoDir.Punto();
            else if (c == '\b') campoDir.Borrar();
            else campoDir.Digito(c);
        }

        /// <summary>UNIRSE: nunca deshabilitado; si falta algo, lo dice bajo el campo (DISENO-PANEL.md, «Campo del invitado»).</summary>
        private void UnirseYa()
        {
            if (!campoDir.Completa)
            {
                campoDir.Intento = true;
                return;
            }
            Modelo.Unirse(campoDir.Texto);
        }

        // ------------------------------------------------------------------ tu nombre (lámina Nombre.dc.html)

        private void VistaNombre(Transform raiz, ContenidoNombre c)
        {
            const float anchoIzq = 990;
            RectTransform t = PanelConTitulo(raiz, "Nombre", 0, 0, anchoIzq, AltoGrande, c.Encabezado);
            float izq = DentroX, ancho = anchoIzq - 2 * DentroX, y = DentroArriba;
            Piezas.Texto(t, "Etiqueta", izq, y, ancho, 33, 24, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.Etiqueta;
            y += 33 + 9;
            // El campo: blanco con marco normal; es el único de la pantalla y no es un control (el amarillo es solo lo
            // seleccionado: revisión f2-3, V1). El nombre se escribe con el teclado de verdad o el de la derecha.
            RectTransform campo = Piezas.Recuadro(t, "Campo", izq, y, ancho, 108, Piezas.Borde, Piezas.Hex("f4fafc"), Piezas.Hex("f4fafc"));
            Text tx = Piezas.Texto(campo, "Texto", 24, 0, ancho - 48, 108, 54, Piezas.TextoCabecera, TextAnchor.MiddleLeft);
            tx.text = c.Texto + "_";
            y += 108 + 12;
            Piezas.Texto(t, "Mensaje", izq, y, ancho - 200, 33, 22, c.MensajeError ? Piezas.Hex("9b2c1f") : Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.Mensaje;
            Piezas.Texto(t, "Cuenta", izq + ancho - 200, y, 200, 33, 22, Piezas.TextoCuerpo, TextAnchor.MiddleRight).text = c.Cuenta;
            float abajo = AltoGrande - DentroX;
            Piezas.Caja(t, "Explicacion", izq, abajo - 84, ancho, 84, Piezas.CajaInterior);
            Piezas.Texto(t, "ExplicacionTexto", izq + 21, abajo - 84, ancho - 42, 84, 22, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.Explicacion;

            float wb = (anchoIzq - Hueco) / 2;
            FichaMediana(raiz, c.Guardar, 0, YFila, wb, AltoFila, GuardarNombre);
            FichaMediana(raiz, c.Steam, wb + Hueco, YFila, wb, AltoFila, delegate
            {
                Modelo.UsarNombreDeSteam();
                campoNombre.Poner(Modelo.Vista.Nombre);
                pedida = PantallaLan.Inicio;
                seleccionarTras = "LanNombre";
            });

            // Teclado en pantalla: 10 × 4 y la fila de MAYÚSCULAS / ESPACIO / BORRAR.
            float xk = anchoIzq + Hueco, wk = Ancho - xk;
            RectTransform k = PanelConTitulo(raiz, "Teclado", xk, 0, wk, AltoGrande, c.TecladoTitulo);
            float kx = DentroX, kw = wk - 2 * DentroX, ky = DentroArriba, kab = AltoGrande - DentroX, altoAbajo = 66, hk = 6;
            float altoTecla = (kab - ky - altoAbajo - 9 - 3 * hk) / 4, anchoTecla = (kw - 9 * hk) / 10;
            for (int i = 0; i < c.Teclas.Count; i++)
            {
                BotonLan d = c.Teclas[i];
                int fila = i / 10, col = i % 10;
                string id = d.Id;
                char letra = d.Titulo[0];
                // Coordenadas de la celda en la vista (para la navegación): el panel empieza en xk.
                float bx = kx + col * (anchoTecla + hk), by = ky + fila * (altoTecla + hk);
                T17Button b = BotonFila(k, d, bx, by, anchoTecla, altoTecla, false, 25, delegate { campoNombre.Letra(letra, false); seleccionarTras = id; });
                celdas[celdas.Count - 1] = new Celda(id, xk + bx, by, anchoTecla, altoTecla);
            }
            float yb = kab - altoAbajo, w3 = (kw - 2 * hk) / 3.4f;
            BotonLan[] abajoB = { c.Mayusculas, c.Espacio, c.Borrar };
            float[] anchos = { w3 * 1.2f, w3 * 1.2f, w3 };
            float bxa = kx;
            for (int i = 0; i < 3; i++)
            {
                BotonLan d = abajoB[i];
                string id = d.Id;
                Action accion = i == 0 ? (Action)delegate { campoNombre.AlternarMayusculas(); seleccionarTras = id; }
                              : i == 1 ? (Action)delegate { campoNombre.Espacio(); seleccionarTras = id; }
                              : delegate { campoNombre.Borrar(); seleccionarTras = id; };
                BotonFila(k, d, bxa, yb, anchos[i], altoAbajo, false, 21, accion);
                celdas[celdas.Count - 1] = new Celda(id, xk + bxa, yb, anchos[i], altoAbajo);
                bxa += anchos[i] + hk;
            }
        }

        private void GuardarNombre()
        {
            if (campoNombre.Vacio) return; // el mensaje en rojo ya lo dice
            if (Modelo.CambiarNombre(campoNombre.Texto) != null) return;
            pedida = PantallaLan.Inicio;
            seleccionarTras = "LanNombre"; // como Esc: el foco en la ficha de la que se salió
        }

        // ================================================================== diálogos del juego

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void Dialogos()
        {
            VistaLan v = Modelo.Vista;
            DialogoLan d = PantallasLan.DialogoAnfitrion(v);
            bool delInvitado = false;
            if (d == null)
            {
                d = PantallasLan.DialogoInvitado(v);
                delInvitado = d != null;
            }
            dialogoPedido = d != null;
            // Un estado del invitado en el menú con la pantalla cerrada (volvió al menú tras cortarse): se abre la pantalla.
            if (delInvitado && !PantallaAbierta && ficha != null) Abrir();
            string clave = d == null ? null : d.Clave;
            if (dialogo != null)
            {
                // El juego puede cerrar todos sus diálogos sin pasar por nuestros botones (ReleaseAll al acabar la
                // prisión, GlobalStart.cs:3139) y reutilizar la caja: entonces ya no es nuestra. Se olvida para volver a
                // pedirla y no se le hace Hide a una caja del juego (revisión f2-3, C7).
                if (dialogo.IsActive) dialogoVisto = true;
                if (!EsNuestra(dialogo) || (dialogoVisto && !dialogo.IsActive))
                {
                    dialogo = null;
                    dialogoClave = null;
                    dialogoTexto = null;
                    dialogoVisto = false;
                    focoPendiente = null;
                    focoDialogo.Olvidar();
                    // La caja puede estar aún ocultándose: el mismo respiro que tras pulsar (verificación f2-3, F4).
                    reabrirDesde = Time.realtimeSinceStartup + 0.6f;
                    callarHasta = reabrirDesde + 1f;
                    Restaurar();
                }
            }
            if (EscEnDialogo(d)) return;
            if (focoPendiente != null && focoPendiente == dialogo && focoPendiente.IsActive)
            {
                // Al mostrarse, el juego pone el foco en Decline (T17DialogBox.Focus, :314-318) en el frontal, pero sobre la
                // pausa la selección se quedaba donde estaba (MEDIDO 27-nov: «¿CERRAR LA PARTIDA LAN?» sin botón en
                // amarillo). Se pone una vez en el que toca; después HasFocus es cierto y el gestor ya no lo toca (:214-216).
                // Con el ratón no hay selección (regla del juego): se espera a que mande el teclado y se apunta qué botón
                // del diálogo toca el puntero; si la selección acaba en ese, se respeta (B2). El Decline que pone el juego
                // no cuenta como elegido (Logica\FocoDialogo, MEDIDO 17-dic: con el teclado todos abrían en el segundo).
                if (Piezas.MandaElRaton())
                {
                    focoDialogo.ConRaton(BotonBajoElPuntero(focoPendiente));
                }
                else
                {
                    T17Button elegido = focoIndice == 0 ? focoPendiente.m_ConfirmButton : focoPendiente.m_DeclineButton;
                    if (focoDialogo.PonerElDelDiseno(Piezas.Seleccionado()) && elegido != null && elegido.gameObject.activeInHierarchy)
                        Piezas.Seleccionar(elegido.gameObject);
                    focoPendiente = null;
                }
            }
            CambioDialogo cambio = PantallasLan.Comparar(dialogoClave, dialogoTexto, d);
            if (cambio == CambioDialogo.Texto && dialogo != null)
            {
                // El mismo diálogo con otro texto (el diagnóstico de «SE CORTÓ» llega hasta 3 s después): se cambia en la
                // caja abierta. Cerrarla y abrirla dejaba 0,6 s sin caja que se comían la pulsación y devolvía el foco a
                // VOLVER A ENTRAR (revisión del 17-dic, teclado-se-corto-renovado-pierde-foco; MEDIDO en el barrido).
                dialogo.SetMessage(d.Texto, false);
                dialogoTexto = d.Texto;
                return;
            }
            if (cambio != CambioDialogo.Otro) return;
            if (dialogo != null)
            {
                // Aunque aún no se haya mostrado: Hide también lo saca de la cola del gestor (ReleaseMe,
                // T17DialogBoxManager.cs:280-290). Si no, «LLAMANDO A…» (que dura un instante) se quedaba en la cola y el
                // siguiente esperaba detrás para siempre (MEDIDO 27-nov: «NO TE DEJA ENTRAR» no salía).
                dialogo.Hide();
                Piezas.Clics.Cambio();
                // El juego devuelve la misma caja mientras aún se oculta: pedirla ya mezclaba la salida de una con la
                // entrada de la otra (franja estrecha y botones apagados al pasar de «LLAMANDO A…» a «NO TE DEJA ENTRAR»,
                // MEDIDO 27-nov). Se deja un respiro antes de enseñar el siguiente.
                reabrirDesde = Time.realtimeSinceStartup + 0.6f;
                callarHasta = reabrirDesde + 1f;
            }
            Restaurar();
            dialogo = null;
            dialogoClave = null;
            dialogoTexto = null;
            if (d == null || Time.realtimeSinceStartup < reabrirDesde) return;
            T17DialogBox caja = T17DialogBoxManager.GetDialog(true);
            if (caja == null) return; // sin hueco: se intenta en el siguiente fotograma
            retorno = null;
            dialogoVisto = false;
            if (d.Simbolo == SimboloDialogo.Espera)
            {
                AccionVista a = d.Botones.Count > 0 ? d.Botones[0] : null;
                caja.InitializeSpinner(a != null, d.Titulo, d.Texto, a == null ? string.Empty : Localizacion.Boton(a.Accion.ToString(), a.Texto), false, false);
                if (a != null)
                {
                    TipoAccion accion = a.Accion;
                    caja.OnCancel = delegate { bool rebote = Piezas.Rebote(); Despues(); if (!rebote) Accion(accion); };
                    retorno = caja.OnCancel;
                }
            }
            else
            {
                // Uno o dos botones (el juego no reparte tres: un tercero se pintaba encima del segundo, MEDIDO 27-nov).
                AccionVista a0 = d.Botones.Count > 0 ? d.Botones[0] : null, a1 = d.Botones.Count > 1 ? d.Botones[1] : null;
                caja.Initialize(a0 != null, a1 != null, false, d.Titulo, d.Texto,
                                a0 == null ? string.Empty : Localizacion.Boton(a0.Accion.ToString(), a0.Texto),
                                a1 == null ? string.Empty : Localizacion.Boton(a1.Accion.ToString(), a1.Texto),
                                string.Empty, d.Simbolo == SimboloDialogo.Error ? T17DialogBox.Symbols.Error : T17DialogBox.Symbols.Warning, false, false);
                if (a0 != null)
                {
                    TipoAccion accion0 = a0.Accion;
                    // B3: el juego ya cerró la caja (T17DialogBox.Confirm hace Hide antes de llamar); si el clic era el
                    // rebote del que la abrió, no se hace nada y la caja vuelve a salir (Dialogos, tras el respiro).
                    caja.OnConfirm = delegate { bool rebote = Piezas.Rebote(); Despues(); if (!rebote) Accion(accion0); };
                    retorno = caja.OnConfirm;
                }
                if (a1 != null)
                {
                    TipoAccion accion1 = a1.Accion;
                    caja.OnDecline = delegate { bool rebote = Piezas.Rebote(); Despues(); if (!rebote) Accion(accion1); };
                    if (retorno == null) retorno = caja.OnDecline;
                }
                Ensanchar(caja.m_ConfirmButton, -1);
                Ensanchar(caja.m_DeclineButton, +1);
                if (a0 != null && a1 != null)
                {
                    focoPendiente = caja;
                    focoIndice = d.Foco;
                    focoDialogo.Mostrado();
                }
            }
            caja.Show();
            Piezas.Clics.Cambio(); // la caja tapa lo que había debajo del puntero (B3)
            dialogo = caja;
            dialogoClave = clave;
            dialogoTexto = d.Texto;
        }

        /// <summary>La caja LAN sobre la que se soltó Esc/B en el fotograma anterior (ver EscEnDialogo).</summary>
        private T17DialogBox escPara;

        /// <summary>
        /// Esc/B con una caja LAN propia a la vista pulsa su botón de salida (DialogoLan.Salida). Antes no hacía nada
        /// (decisión del 17-dic, teclado-dialogo-esc-no-cancela). El juego lee UI_Cancel al soltar la tecla, y sus menús
        /// (la pausa, la pantalla LAN) no hacen nada mientras haya un diálogo abierto. Por eso aquí se apunta en el
        /// fotograma en que se suelta y se pulsa en el siguiente: si la caja se fuera en ese mismo fotograma, el mismo Esc
        /// cerraría además la pausa, según qué Update corra antes. No pasa por Piezas.Rebote: Esc no es la segunda
        /// pulsación de Intro. El Esc siguiente lo frena TeclaAtras.AtrasPermitido. Devuelve cierto si pulsó.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private bool EscEnDialogo(DialogoLan d)
        {
            bool propia = dialogo != null && dialogo.IsActive && EsNuestra(dialogo) && d != null && d.Clave == dialogoClave;
            if (escPara != null)
            {
                T17DialogBox caja = escPara;
                escPara = null;
                if (caja == dialogo && TeclaAtras.PulsaLaSalida(propia, DialogoEnCamino(), d == null ? -1 : d.Salida))
                {
                    TipoAccion accion = d.Botones[d.Salida].Accion;
                    teclaAtras.SalioDeUnDialogo(Time.realtimeSinceStartup);
                    caja.Hide(); // lo que hacen Confirm, Decline y Cancel del juego antes de llamar a su retorno
                    Despues();
                    Accion(accion);
                    return true;
                }
            }
            // Solo si la caja LAN es la de arriba: si un aviso del juego salió encima, ese Esc es para él (segunda revisión
            // del 17-dic, nuevo-esc-actua-bajo-dialogo-del-juego). Se mira al soltar, solo entonces: no cada fotograma.
            if (propia && CancelarSoltado() && TeclaAtras.CajaArriba(EsBotonDeCajaLan(Piezas.Seleccionado()), OtrasCajasAbiertas(dialogo)))
                escPara = dialogo;
            return false;
        }

        private static System.Reflection.FieldInfo campoPoolDeCajas;

        /// <summary>
        /// Cajas del juego abiertas además de <paramref name="caja"/>: las de su reserva de 15
        /// (T17DialogBoxManager.m_DialogBoxPool, privada; la recorre igual HasAnyOpenDialogs). Si una actualización del
        /// juego la quitara, 0: Esc vuelve a mirar solo la caja LAN, como antes de esta guarda.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int OtrasCajasAbiertas(T17DialogBox caja)
        {
            T17DialogBoxManager m = T17DialogBoxManager.Instance;
            if (m == null) return 0;
            if (campoPoolDeCajas == null)
                campoPoolDeCajas = typeof(T17DialogBoxManager).GetField("m_DialogBoxPool", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            List<T17DialogBox> reserva = campoPoolDeCajas == null ? null : campoPoolDeCajas.GetValue(m) as List<T17DialogBox>;
            if (reserva == null) return 0;
            int n = 0;
            foreach (T17DialogBox b in reserva)
                if (b != null && b != caja && b.IsActive) n++;
            return n;
        }

        /// <summary>Esc/B acaba de sacar de un diálogo LAN (TeclaAtras.RecienSalido): los parches de la pausa no dejan
        /// que el segundo Esc de una doble pulsación la cierre o la abra (EstadoLan.EscRecienUsado).</summary>
        public bool EscRecienUsado()
        {
            return teclaAtras.RecienSalido(Time.realtimeSinceStartup);
        }

        /// <summary>UI_Cancel (Esc del teclado, B del mando) soltado en este fotograma, como lo leen los menús del juego.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool CancelarSoltado()
        {
            Gamer g = Gamer.GetPrimaryGamer();
            return g != null && g.m_RewiredPlayer != null && g.m_RewiredPlayer.GetButtonUp("UI_Cancel");
        }

        // Uno de los retornos que le pusimos a la caja: si ya no lo lleva, la caja es otra vez del juego.
        private object retorno;
        private bool dialogoVisto;

        private bool EsNuestra(T17DialogBox caja)
        {
            return retorno != null && (ReferenceEquals(caja.OnConfirm, retorno) || ReferenceEquals(caja.OnDecline, retorno)
                                       || ReferenceEquals(caja.OnCancel, retorno));
        }

        /// <summary>
        /// ¿Es <paramref name="boton"/> uno de los botones de la caja LAN que está a la vista? RatonLan adelanta para ellos
        /// el cambio de teclado a ratón. En la prisión el primer clic tras el teclado se perdía (MEDIDO 17-dic en
        /// «¿DEJAR ENTRAR?» y «¿CERRAR LA PARTIDA LAN?»; revisión raton-dialogos-lan-prision-primer-clic). Una caja del juego
        /// no cuenta.
        /// </summary>
        public bool EsBotonDeCajaLan(GameObject boton)
        {
            T17DialogBox caja = dialogo;
            if (boton == null || caja == null || !caja.IsActive || !EsNuestra(caja)) return false;
            return (caja.m_ConfirmButton != null && boton == caja.m_ConfirmButton.gameObject)
                || (caja.m_DeclineButton != null && boton == caja.m_DeclineButton.gameObject)
                || (caja.m_CancelButton != null && boton == caja.m_CancelButton.gameObject);
        }

        /// <summary>
        /// Con un diálogo nuestro abierto sobre la pantalla LAN, el contenido de detrás baja al 30 % para no competir con
        /// el mensaje: la franja del juego es translúcida (revisión f2-3, V3). Solo nuestra pantalla, no la pausa.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void Velo()
        {
            if (vista == null) return;
            bool tapar = dialogo != null && dialogo.IsActive && PantallaAbierta;
            CanvasGroup g = vista.GetComponent<CanvasGroup>();
            if (tapar)
            {
                if (g == null) g = vista.AddComponent<CanvasGroup>();
                if (g.alpha != OpacidadTapada) g.alpha = OpacidadTapada;
            }
            else if (g != null && g.alpha != 1f)
            {
                g.alpha = 1f;
            }
        }

        public const float OpacidadTapada = 0.3f;

        /// <summary>
        /// En «Tu nombre», el Espacio del PC escribe un espacio: no pulsa el botón seleccionado. En el frontal Espacio es
        /// UI_Submit (SELECCIONAR en la barra de ayudas): MEDIDO 28-nov, en «Tu nombre» guardaba el nombre con el espacio y
        /// volvía al inicio (revisión f2-3, C8). En «Unirse» no se escribe ningún espacio, así que ahí Espacio sigue
        /// pulsando lo seleccionado, como en el resto del juego (verificación f2-3, C8b).
        /// </summary>
        private bool EspacioEscribiendo()
        {
            return actual == PantallaLan.Nombre && PantallaAbierta && Input.GetKey(KeyCode.Space);
        }

        /// <summary>
        /// El botón de la caja que está bajo el puntero mientras manda el ratón: el que el juego pinta resaltado sin tenerlo
        /// seleccionado (Selectable.currentSelectionState, Piezas.Iluminado). Null si ninguno.
        /// </summary>
        private static GameObject BotonBajoElPuntero(T17DialogBox caja)
        {
            GameObject sel = Piezas.Seleccionado();
            T17Button[] botones = { caja.m_ConfirmButton, caja.m_DeclineButton, caja.m_CancelButton };
            foreach (T17Button b in botones)
                if (b != null && b.gameObject.activeInHierarchy && b.gameObject != sel && Piezas.Iluminado(b)) return b.gameObject;
            return null;
        }

        /// <summary>Piezas.Callar: los botones propios no hacen nada mientras esto sea cierto.</summary>
        private bool BotonesCallados()
        {
            return EspacioEscribiendo() || DialogoEnCamino();
        }

        /// <summary>
        /// El modelo pide un diálogo LAN y aún no se ve: el respiro de 0,6 s entre dos diálogos (Dialogos) o tras pulsar uno
        /// (Despues). En ese hueco la pantalla de detrás volvía a responder y una pulsación caía en UNIRSE, que volvía a
        /// llamar (auditoría estado-hueco-entre-dialogos-reactiva-unirse). Acotado a un segundo más que el respiro: si el
        /// juego no diera caja, la pantalla no se queda muda.
        /// </summary>
        private bool DialogoEnCamino()
        {
            return TeclaAtras.EnCamino(dialogoPedido, dialogo != null && dialogo.IsActive, Time.realtimeSinceStartup, callarHasta);
        }

        /// <summary>Lo que hace un botón de diálogo; «volver al menú» y «salir al menú» del invitado, al inicio de la pantalla.</summary>
        private void Accion(TipoAccion a)
        {
            if (a == TipoAccion.VolverAlMenu || a == TipoAccion.SalirAlMenu)
            {
                pedida = PantallaLan.Inicio;
                seleccionarTras = fichaDeEntrada ?? "LanUnirse"; // la ficha por la que se entró (auditoría teclado-vuelta-al-inicio-otra-ficha)
            }
            Modelo.Ejecutar(a);
        }

        /// <summary>
        /// El diálogo ya lo cierra el juego al pulsar: se olvida para no volver a cerrarlo, y también su clave: si tras
        /// pulsar el estado sigue igual (Probar otra vez con el puerto aún ocupado), el diálogo vuelve a salir.
        /// </summary>
        private void Despues()
        {
            Piezas.Clics.Cambio(); // la caja se va: debajo del puntero queda la pantalla (B3)
            dialogo = null;
            dialogoClave = null;
            dialogoTexto = null;
            retorno = null;
            dialogoVisto = false;
            reabrirDesde = Time.realtimeSinceStartup + 0.6f; // la caja se está ocultando: ver Dialogos
            callarHasta = reabrirDesde + 1f;
            Restaurar();
        }

        /// <summary>
        /// Rótulos del diálogo con aire (revisión visual F7: llenaban el botón de lado a lado). El botón del juego ya mide
        /// más que el mínimo del lienzo (≈309 de referencia frente a 300); al rótulo se le baja el tamaño hasta que quedan
        /// 24 de relleno por lado (16 del lienzo). No se toca la geometría del diálogo: ensanchar y mover sus botones le
        /// rompía la composición al reutilizarlo (MEDIDO 27-nov: franja estrecha y sin foco). Se devuelve como estaba al
        /// cerrar. (<paramref name="lado"/> queda por si hace falta distinguir izquierda y derecha.)
        /// </summary>
        private void Ensanchar(T17Button b, int lado)
        {
            if (b == null || !b.gameObject.activeSelf) return;
            RectTransform rt = (RectTransform)b.transform;
            Text tx = b.GetComponentInChildren<Text>(true);
            if (tx == null) return;
            if (!letrasOriginales.ContainsKey(tx)) letrasOriginales[tx] = new int[] { tx.fontSize, tx.resizeTextForBestFit ? 1 : 0, tx.resizeTextMaxSize };
            int tam = tx.resizeTextForBestFit ? tx.resizeTextMaxSize : tx.fontSize;
            tx.resizeTextForBestFit = false;
            tx.fontSize = tam;
            float disponible = rt.rect.width - 2 * 24 - 12; // 24 por lado más el marco del botón
            float ancho = tx.preferredWidth;
            if (ancho > disponible && ancho > 0) tx.fontSize = Math.Max(10, (int)(tam * disponible / ancho));
        }

        private readonly Dictionary<Text, int[]> letrasOriginales = new Dictionary<Text, int[]>();

        private void Restaurar()
        {
            foreach (KeyValuePair<Text, int[]> kv in letrasOriginales)
            {
                if (kv.Key == null) continue;
                kv.Key.fontSize = kv.Value[0];
                kv.Key.resizeTextForBestFit = kv.Value[1] == 1;
                kv.Key.resizeTextMaxSize = kv.Value[2];
            }
            letrasOriginales.Clear();
        }

        // ================================================================== firma del contenido (rehacer solo si cambia)

        private static string Firma(BotonLan b)
        {
            return b == null ? "-" : b.Id + "/" + b.Titulo + "/" + b.Detalle + "/" + b.Lateral + "/" + b.Habilitado;
        }

        private static string Firma(ContenidoInicio c)
        {
            return Firma(c.Crear) + "|" + Firma(c.Unirse) + "|" + Firma(c.Volver) + "|" + Firma(c.Nombre);
        }

        private static string Firma(ContenidoAnfitrion c)
        {
            StringBuilder s = new StringBuilder();
            s.Append(c.Encabezado).Append('|').Append(c.Estado).Append('|')
             .Append(c.Octetos == null ? "-" : string.Join(".", c.Octetos)).Append('|').Append(c.Puerto).Append('|')
             .Append(c.Explicacion).Append('|').Append(c.Aviso).Append('|').Append(c.Franja).Append('|').Append(c.BuscarOtraVez).Append('|')
             .Append(c.Mensaje).Append('|').Append(c.ListaTitulo).Append('|').Append(c.ListaCuenta).Append('|').Append(c.NadieTitulo).Append('|')
             .Append(c.NadieTexto).Append('|').Append(Firma(c.Rechazado)).Append('|');
            foreach (FilaJugadorLan f in c.Filas) s.Append(f.Nombre).Append('/').Append(f.Estado).Append('/').Append(f.Libre).Append(';');
            foreach (BotonLan b in c.Botones) s.Append(Firma(b)).Append(';');
            s.Append(Firma(c.Otras)).Append('|');
            foreach (BotonLan b in c.OtrasDirecciones) s.Append(Firma(b)).Append(';');
            return s.ToString();
        }

        private static string Firma(ContenidoUnirse c)
        {
            StringBuilder s = new StringBuilder();
            s.Append(string.Join(".", c.Octetos)).Append('|').Append(c.Foco).Append('|').Append(c.ConPuerto).Append('|').Append(c.Puerto).Append('|')
             .Append(c.Mensaje).Append('|').Append(c.Tono).Append('|').Append(c.ListaTitulo).Append('|').Append(c.VacioTitulo).Append('|').Append(Firma(c.BotonPuerto)).Append('|');
            foreach (BotonLan b in c.Filas) s.Append(Firma(b)).Append(';');
            return s.ToString();
        }

        private static string Firma(ContenidoNombre c)
        {
            StringBuilder s = new StringBuilder();
            s.Append(c.Texto).Append('|').Append(c.Mensaje).Append('|').Append(c.Cuenta).Append('|').Append(Firma(c.Steam)).Append('|').Append(Firma(c.Mayusculas)).Append('|');
            foreach (BotonLan b in c.Teclas) s.Append(b.Titulo);
            return s.ToString();
        }
    }
}
