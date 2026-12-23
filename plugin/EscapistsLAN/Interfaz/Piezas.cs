// Piezas de la interfaz propia hechas con lo del juego: sus sprites (cortados en 9 en memoria para poder darles otro
// tamaño sin deformar el borde de píxeles), su fuente y sus botones (T17Button, con su sonido y su registro DART). Todas
// las medidas van en unidades de referencia del juego (lienzo de 1920×1080; el CanvasScaler escala solo) y con el origen
// arriba a la izquierda del padre, como en las láminas (×1,5 de la medida a 720).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EscapistsLAN.Interfaz
{
    public static class Piezas
    {
        // Colores de docs\DISENO-PANEL.md, «Colores» (muestreados del juego).
        public static readonly Color Borde = Hex("241912");
        public static readonly Color FilaClara = Hex("adc8e1");
        public static readonly Color MarcoClaro = Hex("a1bad6");
        public static readonly Color Cuerpo = Hex("d3e7ed");
        public static readonly Color CajaInterior = Hex("bdd6df");
        public static readonly Color TextoCabecera = Hex("282828");
        public static readonly Color TextoCuerpo = Hex("3d4f63");
        public static readonly Color Seleccion = Hex("f8ed7b");
        public static readonly Color SeleccionCuerpo = Hex("fdf3a6");
        public static readonly Color Pantalla = Hex("151a21");
        public static readonly Color PantallaMarco = Hex("445263");
        public static readonly Color Libre = Hex("c2c2c2");
        public static readonly Color TextoLibre = Hex("4a4a4a");
        public static readonly Color Verde = Hex("2f8a3c");
        public static readonly Color VerdeClaro = Hex("7bd67b");
        public static readonly Color Ambar = Hex("ffd27a");
        public static readonly Color TextoPantalla = Hex("cfd8e3");
        public static readonly Color MarcoIlustracion = Hex("e2f2f7");
        public static readonly Color Deshabilitado = Hex("7e7e7e");
        // Piezas dibujadas del lienzo (borde 3, filo 2 y relleno; ×1,5 en referencia): filas, cabeceras y botones pequeños.
        public static readonly Color CabeceraLista = Hex("a5bfd8");
        public static readonly Color FiloFila = Hex("cfe0f0");
        public static readonly Color BordeSel = Hex("6a4918");
        public static readonly Color FiloSel = Hex("fffbd0");
        public static readonly Color FiloLibre = Hex("dcdcdc");
        // Deshabilitado del juego (CONTINUAR y CARGAR en JUGAR; FE_MediumButton_Disabled: borde 27, cabecera 194/182, cuerpo 224).
        public static readonly Color GrisBorde = Hex("1b1b1b");
        public static readonly Color GrisCabecera = Hex("c2c2c2");
        public static readonly Color GrisRaya = Hex("b6b6b6");
        public static readonly Color GrisCuerpo = Hex("e0e0e0");
        public static readonly Color GrisTexto = Hex("4a4a4a");

        /// <summary>
        /// Los sprites del frontal llevan 3 píxeles de sombra fuera de su borde de 2 (MEDIDO en FE_Large/Medium/SmallButton):
        /// 6 unidades de referencia. Se pintan 6 más grandes por cada lado para que su BORDE quede justo en el rectángulo
        /// del diseño (antes medían 280 de 288 a 1280: revisión visual F1) y la sombra caiga fuera, como en el juego.
        /// </summary>
        public const float Sombra = 6f;
        /// <summary>Banda de la cabecera de FE_Large/MediumButton dentro del borde: filas 5-34 del sprite → 4-64 de referencia.</summary>
        public const float CabeceraArriba = 4f, CabeceraAbajo = 64f;

        /// <summary>El gris de un color (para lo dibujado de una pieza deshabilitada).</summary>
        public static Color Gris(Color c)
        {
            float l = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            return new Color(l, l, l, c.a);
        }

        public static Color Hex(string h)
        {
            Color c;
            ColorUtility.TryParseHtmlString("#" + h, out c);
            return c;
        }

        // ------------------------------------------------------------------ sprites y fuente del juego

        private static Dictionary<string, Sprite> originales;
        private static readonly Dictionary<string, Sprite> cortados = new Dictionary<string, Sprite>();
        private static Font fuente;
        // Buscar en todos los sprites o fuentes del juego cuesta: si falta uno (aún cargando, o una actualización lo
        // renombró), se vuelve a buscar como mucho una vez por segundo, no en cada fotograma (revisión f2-3, C5).
        private static float proximaBusquedaSprites, proximaBusquedaFuente;
        public const float EsperaEntreBusquedas = 1f;

        /// <summary>Si devuelve cierto, los botones propios no hacen nada al pulsarse (InterfazLan.BotonesCallados: Espacio escribiendo en TU NOMBRE, o un diálogo LAN a punto de salir).</summary>
        public static Func<bool> Callar;

        public static Sprite Original(string nombre)
        {
            Sprite r;
            if (originales != null && originales.TryGetValue(nombre, out r) && r != null) return r;
            // Falta (aún cargando, o renombrado): se vuelve a recorrer todo, pero no más de una vez por segundo; los que
            // ya estaban se siguen encontrando entretanto.
            if (originales != null && Time.realtimeSinceStartup < proximaBusquedaSprites) return null;
            originales = new Dictionary<string, Sprite>();
            foreach (Sprite s in Resources.FindObjectsOfTypeAll<Sprite>())
                if (s != null && s.texture != null && !originales.ContainsKey(s.name)) originales[s.name] = s;
            proximaBusquedaSprites = Time.realtimeSinceStartup + EsperaEntreBusquedas;
            return originales.TryGetValue(nombre, out r) && r != null ? r : null;
        }

        /// <summary>
        /// El sprite del juego con bordes de 9 piezas propios (izquierda, abajo, derecha, arriba, en píxeles del sprite).
        /// Misma textura y mismo rectángulo: no es un sprite nuevo, es el suyo cortado para poder estirar el centro.
        /// </summary>
        public static Sprite Cortado(string nombre, float izq, float abajo, float der, float arriba)
        {
            string clave = nombre + "|" + izq + "," + abajo + "," + der + "," + arriba;
            Sprite s;
            if (cortados.TryGetValue(clave, out s) && s != null) return s;
            Sprite o = Original(nombre);
            if (o == null) return null;
            s = Sprite.Create(o.texture, o.textureRect, new Vector2(0.5f, 0.5f), o.pixelsPerUnit, 0, SpriteMeshType.FullRect,
                              new Vector4(izq, abajo, der, arriba));
            s.name = nombre + "-LAN";
            cortados[clave] = s;
            return s;
        }

        public static Font Fuente()
        {
            if (fuente != null) return fuente;
            if (Time.realtimeSinceStartup < proximaBusquedaFuente) return null;
            foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
                if (f != null && f.name == "EscapistsMobileFont_2016") { fuente = f; break; }
            if (fuente == null) proximaBusquedaFuente = Time.realtimeSinceStartup + EsperaEntreBusquedas;
            return fuente;
        }

        // ------------------------------------------------------------------ nodos

        public static RectTransform Nodo(Transform padre, string nombre, float x, float y, float ancho, float alto)
        {
            GameObject go = new GameObject(nombre, typeof(RectTransform));
            go.layer = padre.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(padre, false);
            Colocar(rt, x, y, ancho, alto);
            return rt;
        }

        public static void Colocar(RectTransform rt, float x, float y, float ancho, float alto)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(ancho, alto);
            rt.localScale = Vector3.one;
        }

        public static Image Caja(Transform padre, string nombre, float x, float y, float ancho, float alto, Color c)
        {
            Image i = Nodo(padre, nombre, x, y, ancho, alto).gameObject.AddComponent<Image>();
            i.color = c;
            i.raycastTarget = false;
            return i;
        }

        public static Image ConSprite(Transform padre, string nombre, float x, float y, float ancho, float alto, Sprite s)
        {
            Image i = Nodo(padre, nombre, x, y, ancho, alto).gameObject.AddComponent<Image>();
            i.sprite = s;
            i.type = Image.Type.Sliced;
            i.raycastTarget = false;
            return i;
        }

        /// <summary>
        /// Panel con un sprite del juego: el nodo mide lo del diseño (su contenido se coloca dentro) y el sprite, en su
        /// primer hijo «Fondo», sale Sombra más por cada lado (ver Sombra).
        /// </summary>
        public static RectTransform Panel(Transform padre, string nombre, float x, float y, float ancho, float alto, Sprite s)
        {
            RectTransform rt = Nodo(padre, nombre, x, y, ancho, alto);
            ConSprite(rt, "Fondo", -Sombra, -Sombra, ancho + 2 * Sombra, alto + 2 * Sombra, s);
            return rt;
        }

        /// <summary>Las partes de un recuadro dibujado (para recolorearlo al seleccionar o deshabilitar).</summary>
        public sealed class PartesMarco
        {
            public RectTransform Rt;
            public Image Borde, Filo, Relleno;
        }

        /// <summary>Recuadro del lienzo: borde, filo interior y relleno, cada uno con su grosor (en referencia).</summary>
        public static PartesMarco Marco(Transform padre, string nombre, float x, float y, float ancho, float alto, Color borde, float gBorde, Color filo, float gFilo, Color relleno)
        {
            PartesMarco m = new PartesMarco();
            m.Borde = Caja(padre, nombre, x, y, ancho, alto, borde);
            m.Rt = (RectTransform)m.Borde.transform;
            m.Filo = Caja(m.Rt, "Filo", gBorde, gBorde, ancho - 2 * gBorde, alto - 2 * gBorde, filo);
            float g = gBorde + gFilo;
            m.Relleno = Caja(m.Rt, "Relleno", g, g, ancho - 2 * g, alto - 2 * g, relleno);
            return m;
        }

        /// <summary>Fila, cabecera o tecla del lienzo: borde 3, filo 2 y relleno (4,5 + 3 de referencia).</summary>
        public static PartesMarco Fila(Transform padre, string nombre, float x, float y, float ancho, float alto, Color relleno, Color filo)
        {
            return Marco(padre, nombre, x, y, ancho, alto, Borde, 4.5f, filo, 3f, relleno);
        }

        /// <summary>Recuadro de los del diseño: borde, aro interior y relleno (3+3 del lienzo = 4,5+4,5 de referencia).</summary>
        public static RectTransform Recuadro(Transform padre, string nombre, float x, float y, float ancho, float alto, Color borde, Color aro, Color relleno, float grosor = 4.5f)
        {
            Image b = Caja(padre, nombre, x, y, ancho, alto, borde);
            Caja(b.transform, "Aro", grosor, grosor, ancho - 2 * grosor, alto - 2 * grosor, aro);
            Image r = Caja(b.transform, "Relleno", 2 * grosor, 2 * grosor, ancho - 4 * grosor, alto - 4 * grosor, relleno);
            return (RectTransform)b.transform;
        }

        /// <summary>
        /// El deshabilitado del juego dibujado encima de un panel de sprite (borde, cabecera gris con su raya y cuerpo gris),
        /// apagado: Resalte lo enciende cuando el botón no se puede pulsar. Va justo después del «Fondo».
        /// </summary>
        public static GameObject GrisDePanel(Transform padre, float ancho, float alto)
        {
            Image b = Caja(padre, "Gris", 0, 0, ancho, alto, GrisBorde);
            Transform t = b.transform;
            Caja(t, "Cuerpo", CabeceraArriba, CabeceraArriba, ancho - 2 * CabeceraArriba, alto - 2 * CabeceraArriba, GrisCuerpo);
            Caja(t, "Cabecera", CabeceraArriba, CabeceraArriba, ancho - 2 * CabeceraArriba, CabeceraAbajo - CabeceraArriba, GrisCabecera);
            Caja(t, "Raya", CabeceraArriba, CabeceraAbajo - 4, ancho - 2 * CabeceraArriba, 4, GrisRaya);
            t.SetSiblingIndex(1);
            b.gameObject.SetActive(false);
            return b.gameObject;
        }

        public static Text Texto(Transform padre, string nombre, float x, float y, float ancho, float alto, int tam, Color c, TextAnchor al)
        {
            Text t = Nodo(padre, nombre, x, y, ancho, alto).gameObject.AddComponent<Text>();
            t.font = Fuente();
            t.fontSize = tam;
            t.color = c;
            t.alignment = al;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Math.Max(10, (int)(tam * 0.6f));
            t.resizeTextMaxSize = tam;
            t.supportRichText = false;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Ilustración de píxeles que cubre el recuadro (recorta lo que sobra, centrada, sin deformar).</summary>
        public static RawImage Ilustracion(Transform padre, string nombre, float x, float y, float ancho, float alto, Texture2D tex)
        {
            RawImage r = Nodo(padre, nombre, x, y, ancho, alto).gameObject.AddComponent<RawImage>();
            r.raycastTarget = false;
            r.texture = tex;
            if (tex != null)
            {
                float escala = Math.Max(ancho / tex.width, alto / tex.height);
                float u = ancho / (tex.width * escala), v = alto / (tex.height * escala);
                r.uvRect = new Rect((1 - u) / 2, (1 - v) / 2, u, v);
            }
            return r;
        }

        // ------------------------------------------------------------------ selección (un T17EventSystem por jugador)

        public static T17EventSystem SistemaDeEventos()
        {
            Gamer g = Gamer.GetPrimaryGamer();
            if (g == null || T17EventSystemsManager.Instance == null) return null;
            return T17EventSystemsManager.Instance.GetEventSystemForGamer(g);
        }

        public static GameObject Seleccionado()
        {
            T17EventSystem es = SistemaDeEventos();
            return es == null ? null : es.currentSelectedGameObject;
        }

        /// <summary>
        /// ¿Manda el ratón? Es la regla del juego: mientras manda el ratón no hay selección (EnableMouse la quita,
        /// T17RewiredStandaloneInputModule.cs:130-156) y el amarillo es solo el del botón bajo el puntero.
        /// </summary>
        public static bool MandaElRaton()
        {
            Gamer g = Gamer.GetPrimaryGamer();
            return g != null && !T17RewiredStandaloneInputModule.IsControllerDrivingInput(g);
        }

        /// <summary>
        /// Lo que la interfaz quiere seleccionado. Con el teclado o el mando, lo selecciona; con el ratón, solo lo apunta
        /// como «última selección pedida» (la versión sin forzar, T17EventSystem.cs:403-421): forzarlo dejaba ese botón
        /// en amarillo lejos del puntero y, al pasar por otro, había dos amarillos (MEDIDO 16-dic, B2 en
        /// docs\revision\20261216-botones-barrido.md). Cuando el teclado vuelve a mandar, el juego selecciona el último
        /// botón que tocó el puntero o, si no hay, este (DisableMouse, :93-128).
        /// </summary>
        public static void Seleccionar(GameObject go)
        {
            T17EventSystem es = SistemaDeEventos();
            if (es == null || go == null) return;
            if (!MandaElRaton()) es.SetSelectedGameObject(go, true);
            es.SetSelectedGameObject(go);
        }

        /// <summary>
        /// Selecciona aunque mande el ratón (SetSelectedGameObject(go, true)) y lo apunta como «última selección pedida».
        /// Solo para el laboratorio (ApiLan.Seleccionar y Pulsar): un guion necesita la selección donde la pide aunque el
        /// juego crea que manda el ratón. La interfaz usa Seleccionar.
        /// </summary>
        public static void SeleccionarSiempre(GameObject go)
        {
            T17EventSystem es = SistemaDeEventos();
            if (es == null || go == null) return;
            es.SetSelectedGameObject(go, true);
            es.SetSelectedGameObject(go);
        }

        private static readonly System.Reflection.PropertyInfo estadoVisual = typeof(Selectable).GetProperty("currentSelectionState",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        /// <summary>
        /// ¿El juego lo pinta como resaltado? Es el estado que usa su transición (Selectable.currentSelectionState):
        /// Highlighted con el puntero encima o con la selección, Pressed mientras se pulsa. Con él, las franjas y los botones
        /// dibujados se ponen amarillos bajo el puntero igual que el sprite (antes solo con la selección: B1).
        /// </summary>
        public static bool Iluminado(Selectable s)
        {
            if (s == null || estadoVisual == null) return false;
            object e = estadoVisual.GetValue(s, null);
            if (e == null) return false;
            int v = Convert.ToInt32(e); // SelectionState: Normal 0, Highlighted 1, Pressed 2, Disabled 3
            return v == 1 || v == 2;
        }

        // ------------------------------------------------------------------ doble clic

        /// <summary>El segundo clic de un doble clic (Logica\DobleClic.cs, B3). InterfazLan avisa de cada cambio de pantalla.</summary>
        public static readonly Logica.DobleClic Clics = new Logica.DobleClic();

        /// <summary>
        /// ¿Este botón se está pulsando con el ratón y es el rebote de un doble clic? Si viene del ratón y no es rebote, se
        /// apunta como clic. Se llama dentro del onClick: el clic de Unity llega en el fotograma en que se suelta el botón.
        /// </summary>
        public static bool ReboteDelRaton()
        {
            if (!Input.GetMouseButtonUp(0)) return false; // teclado o mando: lo mira ReboteDeTecla
            Vector2 p = PosicionDelRaton();
            return Clics.Rebote(Time.realtimeSinceStartup, p.x, p.y);
        }

        /// <summary>
        /// Solo laboratorio: ApiLan.Pulsar lo pone mientras pulsa. Los guiones encadenan pulsaciones por la API más deprisa
        /// que una persona (abrir la pantalla y pulsar CREAR en el mismo segundo) y no son el rebote de nadie.
        /// </summary>
        public static bool PulsandoDesdeElLaboratorio;

        /// <summary>
        /// Lo que preguntan todos los botones propios (y los de los diálogos LAN) antes de hacer nada: ¿es el rebote de una
        /// pulsación que ya cambió la pantalla? Con el ratón, el segundo clic de un doble clic (B3); con el teclado o el
        /// mando, la segunda pulsación rápida (Logica\DobleClic.ReboteDeTecla). Si no lo es, la apunta.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static bool Rebote()
        {
            if (PulsandoDesdeElLaboratorio) return false;
            if (Input.GetMouseButtonUp(0)) return ReboteDelRaton();
            return Clics.ReboteDeTecla(Time.realtimeSinceStartup);
        }

        /// <summary>Donde está el puntero según el módulo de entrada del juego (Rewired), el mismo que decide el clic.</summary>
        public static Vector2 PosicionDelRaton()
        {
            try
            {
                if (Rewired.ReInput.isReady && Rewired.ReInput.controllers.Mouse != null) return Rewired.ReInput.controllers.Mouse.screenPosition;
            }
            catch (Exception) { }
            return Input.mousePosition;
        }

        // ------------------------------------------------------------------ botones

        /// <summary>
        /// Botón del juego (T17Button: su sonido, su «**DART** OnSelect») con el sprite normal y el amarillo de selección
        /// por cambio de sprite. Sin Animator: el del juego volvería a poner el sprite original, sin cortar.
        /// </summary>
        public static T17Button Boton(Transform padre, string nombre, float x, float y, float ancho, float alto, Sprite normal, Sprite resaltado, Action alPulsar)
        {
            RectTransform rt = Nodo(padre, nombre, x, y, ancho, alto);
            // El sprite en un hijo, Sombra más grande por cada lado (ver Sombra); el botón mide lo del diseño.
            Image img = ConSprite(rt, "Fondo", -Sombra, -Sombra, ancho + 2 * Sombra, alto + 2 * Sombra, normal);
            img.raycastTarget = true;
            T17Button b = rt.gameObject.AddComponent<T17Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.SpriteSwap;
            SpriteState ss = new SpriteState();
            ss.highlightedSprite = resaltado;
            ss.pressedSprite = resaltado;
            ss.disabledSprite = normal;
            b.spriteState = ss;
            Navigation n = new Navigation();
            n.mode = Navigation.Mode.Explicit;
            b.navigation = n;
            if (alPulsar != null) b.onClick.AddListener(delegate { if ((Callar == null || !Callar()) && !Rebote()) alPulsar(); });
            Resalte r = rt.gameObject.AddComponent<Resalte>();
            r.Boton = b;
            r.Gris = GrisDePanel(rt, ancho, alto);
            return b;
        }

        /// <summary>
        /// Botón dibujado como en el lienzo (borde 3 #241912, filo 2 #cfe0f0 y relleno #adc8e1; amarillo al seleccionarlo):
        /// para las piezas que van dentro de un panel claro, donde la sombra del sprite se veía como un halo (revisión
        /// visual F11/D6), y para teclas y filas. <paramref name="principal"/>: la acción principal de la pantalla (UNIRSE):
        /// filo blanco sin seleccionar; amarillo solo al seleccionarlo, como los demás.
        /// </summary>
        public static T17Button BotonDibujado(Transform padre, string nombre, float x, float y, float ancho, float alto, bool principal, Action alPulsar)
        {
            PartesMarco m = Fila(padre, nombre, x, y, ancho, alto, FilaClara, FiloFila);
            m.Borde.raycastTarget = true;
            T17Button b = m.Rt.gameObject.AddComponent<T17Button>();
            b.targetGraphic = m.Relleno;
            b.transition = Selectable.Transition.None;
            Navigation n = new Navigation();
            n.mode = Navigation.Mode.Explicit;
            b.navigation = n;
            if (alPulsar != null) b.onClick.AddListener(delegate { if ((Callar == null || !Callar()) && !Rebote()) alPulsar(); });
            Resalte r = m.Rt.gameObject.AddComponent<Resalte>();
            r.Boton = b;
            r.Marco = m;
            r.Principal = principal;
            return b;
        }
    }

    /// <summary>
    /// Lo que el cambio de sprite no cubre de una ficha compuesta: las franjas y textos propios que pasan al amarillo de
    /// selección, los colores de un botón dibujado, y el deshabilitado del juego (como «CONTINUAR» y «CARGAR» en JUGAR):
    /// gris neutro, texto #4a4a4a e ilustración en escala de grises (revisión visual F2).
    /// </summary>
    public sealed class Resalte : MonoBehaviour
    {
        public T17Button Boton;
        public readonly List<Graphic> Franjas = new List<Graphic>();
        public readonly List<Color> FranjasNormal = new List<Color>();
        public readonly List<Text> Textos = new List<Text>();
        public readonly List<Color> TextosNormal = new List<Color>();
        public readonly List<RawImage> Ilustraciones = new List<RawImage>();
        public readonly List<Texture> IlustracionesNormal = new List<Texture>();
        public readonly List<Texture> IlustracionesGris = new List<Texture>();
        /// <summary>Deshabilitado de un panel de sprite (Piezas.GrisDePanel); null en los dibujados.</summary>
        public GameObject Gris;
        /// <summary>Partes de un botón dibujado (Piezas.BotonDibujado); null en los de sprite.</summary>
        public Piezas.PartesMarco Marco;
        public bool Principal;
        private int estado = -1;

        public void Franja(Graphic g)
        {
            Franjas.Add(g);
            FranjasNormal.Add(g.color);
        }

        public void Texto(Text t)
        {
            Textos.Add(t);
            TextosNormal.Add(t.color);
        }

        public void Ilustracion(RawImage r, Texture gris)
        {
            Ilustraciones.Add(r);
            IlustracionesNormal.Add(r.texture);
            IlustracionesGris.Add(gris);
        }

        private void LateUpdate()
        {
            if (Boton == null) return;
            bool hab = Boton.IsInteractable();
            // Amarillo cuando el juego lo pinta resaltado: con la selección (teclado, mando) o con el puntero encima
            // (ratón). Antes solo con la selección: bajo el puntero el sprite se ponía amarillo y la franja no, y los
            // dibujados no se encendían (B1, MEDIDO 16-dic).
            bool sel = hab && (Piezas.Seleccionado() == gameObject || Piezas.Iluminado(Boton));
            int e = !hab ? 2 : sel ? 1 : 0;
            if (e == estado) return;
            estado = e;
            for (int i = 0; i < Franjas.Count; i++)
                Franjas[i].color = e == 1 ? Piezas.SeleccionCuerpo : e == 2 ? Piezas.Gris(FranjasNormal[i]) : FranjasNormal[i];
            for (int i = 0; i < Textos.Count; i++)
                Textos[i].color = e == 2 ? Piezas.GrisTexto : TextosNormal[i];
            for (int i = 0; i < Ilustraciones.Count; i++)
                Ilustraciones[i].texture = e == 2 && IlustracionesGris[i] != null ? IlustracionesGris[i] : IlustracionesNormal[i];
            if (Gris != null) Gris.SetActive(e == 2);
            if (Marco != null)
            {
                // En este juego el amarillo es SOLO la selección. El botón principal (UNIRSE) iba en amarillo siempre y,
                // con una tecla seleccionada, había dos amarillos y no se sabía dónde estaba el foco (revisión del
                // 28-nov). Ahora destaca por tamaño y por un filo blanco, y se pone amarillo al seleccionarlo como todos.
                bool amarillo = e == 1;
                Marco.Borde.color = amarillo ? Piezas.BordeSel : Piezas.Borde;
                Marco.Filo.color = e == 2 ? Piezas.FiloLibre : amarillo ? Piezas.FiloSel : Principal ? Color.white : Piezas.FiloFila;
                Marco.Relleno.color = e == 2 ? Piezas.Libre : amarillo ? Piezas.Seleccion : Piezas.FilaClara;
            }
        }

        /// <summary>Para repintar ya (tras cambiar textos o habilitado).</summary>
        public void Forzar()
        {
            estado = -1;
        }
    }
}
