// FASE 3: la pausa con la partida LAN (láminas Pausa.dc.html, ModoLan.dc.html y EnPartida.dc.html de DISENO-PANEL.md).
// Solo con una partida LAN en marcha (anfitrión con su sala, o invitado dentro) y la pausa abierta; si no, deja todo como
// estaba (Quitar):
//  · la ficha «PARTIDA LAN» ocupa el sitio de la lista de amigos de Steam (PauseMenu.m_FriendsCarousel), que se oculta;
//  · el botón MODO dice «LAN» (y, el del anfitrión, «2 de 4 dentro»); en su selector aparece LAN como cuarta opción
//    (LOCAL la cierra: Parches.Pre_ModoDeLaPausa);
//  · quien no se dejó entrar sale en el chat del juego y se le deja entrar desde la ficha (bloque V).
// El chat «La partida es LAN.» lo pone Parches.Pre_ChatModo.
using System;
using System.Collections.Generic;
using BepInEx.Logging;
using EscapistsLAN.Logica;
using UnityEngine;
using UnityEngine.UI;

namespace EscapistsLAN.Interfaz
{
    public sealed class PausaLan : MonoBehaviour
    {
        public ModeloLan Modelo;
        public ManualLogSource Registro;

        private PauseMenu pausa;
        private float proximaBusqueda;
        private string avisadoRechazado;
        private string ultimoError;

        // Ficha
        private RectTransform ficha;
        private string firma;
        private GameObject amigosOcultos;
        // Lo que la columna de la derecha le daba a «OnlineFriends» (mín., preferido y flexible; ancho y alto), medido antes
        // de ocultarlo: la ficha lo hereda para que la columna no se reparta de nuevo.
        private float[] hueco;
        private readonly List<T17Button> botonesFicha = new List<T17Button>();

        // Botón MODO
        private bool modoCambiado;
        private Navigation? navModo;
        private CanvasGroup animacionOculta;
        private bool grupoAnimacionNuevo;
        private float alfaAnimacion;
        private RectTransform detalle;
        private string textoDetalle;

        // Selector de modo
        private T17Button itemLan;
        private Navigation[] navItems;
        private bool[] pulsablesItems;
        private GameObject claveOculta;
        private bool selectorAbierto;

        public bool FichaPuesta { get { return ficha != null; } }
        public RectTransform FichaRt { get { return ficha; } }
        public T17Button ItemLan { get { return itemLan; } }
        public IList<T17Button> BotonesFicha { get { return botonesFicha; } }

        private bool AlgoPuesto
        {
            get { return ficha != null || amigosOcultos != null || modoCambiado || animacionOculta != null || detalle != null || itemLan != null || claveOculta != null || navModo.HasValue; }
        }

        private void Update()
        {
            try
            {
                Hacer();
            }
            catch (Exception e)
            {
                string s = Fallos.Firma(e); // con el método que falló: verificación f2-3, F10
                if (s != ultimoError && Registro != null) Registro.LogError("Pausa LAN: " + e);
                ultimoError = s;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void Hacer()
        {
            VistaLan v = Modelo.Vista;
            ContenidoPausa c = PantallasLan.Pausa(v);
            AvisoEnElChat(v);
            if (c == null && !AlgoPuesto) return; // sin partida LAN: nada
            if (pausa == null && Time.realtimeSinceStartup >= proximaBusqueda)
            {
                proximaBusqueda = Time.realtimeSinceStartup + 1f;
                pausa = FindObjectOfType<PauseMenu>();
            }
            bool abierta = pausa != null && pausa.isActiveAndEnabled;
            if (!abierta || c == null)
            {
                Quitar();
                return;
            }
            Ficha(c, v);
            Modo(v, c);
            Selector(v);
        }

        /// <summary>Todo como estaba: la lista de amigos, el botón MODO (texto, animación y navegación) y el selector.</summary>
        private void Quitar()
        {
            if (ficha != null) Destroy(ficha.gameObject);
            ficha = null;
            firma = null;
            botonesFicha.Clear();
            if (amigosOcultos != null) amigosOcultos.SetActive(true);
            amigosOcultos = null;

            if (detalle != null) Destroy(detalle.gameObject);
            detalle = null;
            textoDetalle = null;
            if (animacionOculta != null)
            {
                if (grupoAnimacionNuevo) Destroy(animacionOculta);
                else animacionOculta.alpha = alfaAnimacion;
            }
            animacionOculta = null;
            if (pausa != null && pausa.m_SessionModeButton != null && navModo.HasValue) pausa.m_SessionModeButton.navigation = navModo.Value;
            navModo = null;
            if (modoCambiado && pausa != null && pausa.m_PlaymodeText != null && pausa.m_PlaymodeText.m_LocalizationTag == Localizacion.Modo)
                pausa.m_PlaymodeText.SetNewLocalizationTag(EtiquetaDelModoDelJuego());
            modoCambiado = false;

            if (claveOculta != null) claveOculta.SetActive(true);
            claveOculta = null;
            BaseContextMenu menu = pausa == null ? null : pausa.m_PlayModeContextMenu;
            if (itemLan != null)
            {
                if (menu != null && menu.m_Items != null)
                {
                    List<T17Button> l = new List<T17Button>(menu.m_Items);
                    l.Remove(itemLan);
                    menu.m_Items = l.ToArray();
                }
                Destroy(itemLan.gameObject);
            }
            if (menu != null && menu.m_Items != null && navItems != null)
            {
                for (int i = 0; i < navItems.Length && i < menu.m_Items.Length; i++)
                {
                    if (menu.m_Items[i] == null) continue;
                    menu.m_Items[i].navigation = navItems[i];
                    menu.m_Items[i].interactable = pulsablesItems[i];
                }
            }
            itemLan = null;
            navItems = null;
            pulsablesItems = null;
            selectorAbierto = false;
        }

        /// <summary>Lo que el juego pone en MODO según la sala (PauseMenu.cs:505-530).</summary>
        private static string EtiquetaDelModoDelJuego()
        {
            switch (T17NetRoomManager.CurrentGameRoomType)
            {
                case T17NetRoomGameView.GameRoomType.Public: return "Text.Menu.Public";
                case T17NetRoomGameView.GameRoomType.Private: return "Text.Menu.Private";
                default: return "Text.Menu.Local";
            }
        }

        // ------------------------------------------------------------------ ficha «PARTIDA LAN» en el sitio de los amigos

        /// <summary>
        /// La ficha va en el sitio de «OnlineFriends» entero (la lista y su paginador «PÁG. 1/7»), que se oculta mientras
        /// tanto. Dibujada como en el lienzo (borde, filo #a1bad6, cuerpo #d3e7ed y cabecera #adc8e1): en la prisión no
        /// están cargados los sprites del frontal (MEDIDO 27-nov: con ellos salía blanca y sin cabecera).
        /// «OnlineFriends» está en una columna con reparto automático: la ficha hereda su hueco (LayoutElement con sus
        /// medidas); sin eso MODO crecía hasta tapar media ficha (MEDIDO 27-nov, captura con dos jugadores).
        /// </summary>
        private void Ficha(ContenidoPausa c, VistaLan v)
        {
            UIFriendCampaignCarousel amigos = pausa.m_FriendsCarousel;
            if (amigos == null || amigos.transform.parent == null) return;
            RectTransform sitio = (RectTransform)amigos.transform.parent; // «OnlineFriends»
            if (sitio.gameObject.activeSelf)
            {
                hueco = new float[]
                {
                    LayoutUtility.GetMinWidth(sitio), LayoutUtility.GetPreferredWidth(sitio), LayoutUtility.GetFlexibleWidth(sitio),
                    LayoutUtility.GetMinHeight(sitio), LayoutUtility.GetPreferredHeight(sitio), LayoutUtility.GetFlexibleHeight(sitio),
                    sitio.rect.width, sitio.rect.height,
                };
                sitio.gameObject.SetActive(false);
                amigosOcultos = sitio.gameObject;
            }
            if (hueco == null) return;
            string f = c.Titulo + "|" + c.Estado + "|" + c.Direccion + "|" + c.Red + "|" + c.Texto + "|" + c.RechazadoIp + "|" + c.ModoDetalle;
            if (ficha != null && f == firma) return;
            // Con el botón del ratón sujeto no se rehace: Rewired entrega el clic al objeto que recibió la pulsación, y si se
            // destruye el clic se pierde (COPIAR mientras alguien entra o sale; auditoría raton-pausa-ficha-rehecha-al-pulsar).
            // Se rehace en el fotograma siguiente a soltar, como InterfazLan.Refrescar («pulsando»).
            if (ficha != null && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))) return;
            // Si la selección estaba en un botón de la ficha, vuelve al botón del mismo nombre de la ficha nueva.
            GameObject sel = Piezas.Seleccionado();
            string antes = sel != null && ficha != null && sel.transform.IsChildOf(ficha) ? sel.name : null;
            if (ficha != null) Destroy(ficha.gameObject);
            botonesFicha.Clear();
            firma = f;
            GameObject go = new GameObject("PartidaLan", typeof(RectTransform));
            go.layer = sitio.gameObject.layer;
            ficha = (RectTransform)go.transform;
            ficha.SetParent(sitio.parent, false);
            ficha.anchorMin = sitio.anchorMin;
            ficha.anchorMax = sitio.anchorMax;
            ficha.pivot = sitio.pivot;
            ficha.anchoredPosition = sitio.anchoredPosition;
            ficha.sizeDelta = sitio.sizeDelta;
            ficha.localScale = sitio.localScale;
            ficha.SetSiblingIndex(sitio.GetSiblingIndex() + 1);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minWidth = hueco[0];
            le.preferredWidth = hueco[1];
            le.flexibleWidth = hueco[2];
            le.minHeight = hueco[3];
            le.preferredHeight = hueco[4];
            le.flexibleHeight = hueco[5];
            float w = hueco[6], h = hueco[7];
            RectTransform raiz = Piezas.Nodo(ficha, "Contenido", 0, 0, w, h);
            // Bordes de arriba y de abajo a la altura de los del panel GESTIÓN DEL JUGADOR: el hueco de la lista de amigos
            // empieza 6 de referencia antes y acaba 6 después (MEDIDO 28-nov con PIL a 1280, 1920 y 2560; revisión f2-3, V5).
            const float arriba = 6f, abajo = 6f;
            float hp = h - arriba - abajo;
            RectTransform p = Piezas.Marco(raiz, "Panel", 0, arriba, w, hp, Piezas.Borde, 4.5f, Piezas.MarcoClaro, 4.5f, Piezas.Cuerpo).Rt;
            const float altoCab = 57;
            Piezas.Caja(p, "Cabecera", 9, 9, w - 18, altoCab, Piezas.FilaClara);
            Text t = Piezas.Texto(p, "Titulo", 24, 9, w - 48, altoCab, 24, Piezas.TextoCabecera, TextAnchor.MiddleLeft);
            t.text = c.Titulo;
            if (c.Estado != null)
            {
                // La marca y la palabra forman un grupo con un hueco FIJO entre las dos: la palabra empieza justo después
                // de la marca. El ancho medido del texto solo decide dónde empieza el grupo; si sale mal (a 1080p medía
                // de menos y la marca tocaba la palabra, MEDIDO 28-nov) se mueve el margen derecho, no el hueco.
                // El ancho de la palabra lo pone un HorizontalLayoutGroup alineado a la derecha, en el reparto de la UI y con
                // la escala ya puesta: medido al crear salía corto y el margen derecho bailaba (revisión f2-3, V2). Hueco 9 y
                // margen derecho 24, fijos.
                // Hueco 7,5 y grupo 2 más a la derecha: las letras llevan su margen dentro de la caja del texto (MEDIDO con PIL:
                // con 9 y 24, a la vista salían 10-10,5 y 16,5-17,2 desde la banda); así se VEN 9 y 24.
                const float ladoMarca = 15, separacion = 7.5f;
                RectTransform grupo = Piezas.Nodo(p, "EstadoGrupo", 24, 9, w - 48 + 2, altoCab);
                HorizontalLayoutGroup hl = grupo.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.childAlignment = TextAnchor.MiddleRight;
                hl.spacing = separacion;
                hl.childForceExpandWidth = false;
                hl.childForceExpandHeight = false;
                hl.childControlWidth = true;
                hl.childControlHeight = false;
                Image m = Piezas.Caja(grupo, "Marca", 0, 0, ladoMarca, ladoMarca, Piezas.TextoCabecera);
                LayoutElement lm = m.gameObject.AddComponent<LayoutElement>();
                lm.minWidth = lm.preferredWidth = ladoMarca;
                lm.minHeight = lm.preferredHeight = ladoMarca;
                Piezas.Caja(m.transform, "Verde", 3, 3, 9, 9, Piezas.Verde);
                Text e = Piezas.Texto(grupo, "Estado", 0, 0, 150, altoCab, 19, Piezas.TextoCabecera, TextAnchor.MiddleRight);
                e.resizeTextForBestFit = false;
                e.horizontalOverflow = HorizontalWrapMode.Overflow;
                e.text = c.Estado;
            }
            float y = 9 + altoCab + 15, x = 24, ancho = w - 48;
            const float altoTexto = 66;
            if (c.Direccion != null)
            {
                Piezas.Texto(p, "Etiqueta", x, y, ancho, 27, 19, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.Etiqueta;
                y += 27 + 9;
                RectTransform pant = Piezas.Recuadro(p, "Direccion", x, y, ancho, 87, Piezas.Borde, Piezas.PantallaMarco, Piezas.Pantalla);
                Text d = Piezas.Texto(pant, "Cifras", 0, 0, ancho, 87, 36, Color.white, TextAnchor.MiddleCenter);
                d.text = c.Direccion;
                y += 87 + 9;
                Piezas.Texto(p, "Red", x, y, ancho, 27, 19, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.Red;
                y += 27 + 9;
                T17Button b = Piezas.BotonDibujado(p, "LanPausaCopiar", x, y, ancho, 60, false, delegate { Modelo.CopiarDireccion(null); });
                Text bt = Piezas.Texto(b.transform, "Titulo", 9, 0, ancho - 18, 60, 22, Piezas.TextoCabecera, TextAnchor.MiddleCenter);
                bt.text = c.Copiar == null ? Textos.PausaCopiar : c.Copiar.Titulo;
                b.GetComponent<Resalte>().Texto(bt);
                botonesFicha.Add(b);
                y += 60 + 9;
            }
            else
            {
                // Invitado: no tiene dirección que dictar. Arriba, de quién es la partida y cuántos hay dentro.
                Piezas.Caja(p, "Partida", x, y, ancho, altoTexto, Piezas.CajaInterior);
                Piezas.Texto(p, "PartidaTexto", x + 12, y, ancho - 24, altoTexto, 19, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.Texto;
                y += altoTexto + 15;
                RectTransform linea = Piezas.Nodo(p, "Dentro", x, y, ancho, 42);
                DibujarPcs(linea, 0, 0, 3);
                Piezas.Texto(linea, "Texto", 66 + 15, 0, ancho - 81, 42, 20, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.ModoDetalle;
                y += 42 + 9;
            }
            if (c.Rechazado != null)
            {
                string ip = c.RechazadoIp;
                T17Button r = Piezas.BotonDibujado(p, "LanPausaRechazado", x, y, ancho, 72, false, delegate { Modelo.PedirDejarEntrar(ip); });
                Text rt = Piezas.Texto(r.transform, "Titulo", 12, 0, ancho - 24, 72, 19, Piezas.TextoCabecera, TextAnchor.MiddleLeft);
                rt.text = c.Rechazado.Titulo;
                r.GetComponent<Resalte>().Texto(rt);
                botonesFicha.Add(r);
                y += 72 + 9;
            }
            if (c.Direccion != null)
            {
                Piezas.Caja(p, "Pie", x, hp - 24 - altoTexto, ancho, altoTexto, Piezas.CajaInterior);
                Piezas.Texto(p, "PieTexto", x + 12, hp - 24 - altoTexto, ancho - 24, altoTexto, 19, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = c.Texto;
            }
            Navegacion();
            if (antes != null)
            {
                T17Button otra = botonesFicha.Find(b => b.name == antes);
                Piezas.Seleccionar(otra != null ? otra.gameObject : pausa.m_SessionModeButton != null ? pausa.m_SessionModeButton.gameObject : null);
            }
        }

        /// <summary>
        /// Los botones de la ficha entran en la navegación de la pausa: MODO sube al último de la ficha (antes subía a la
        /// flecha del paginador de amigos, que ahora está oculta) y en la ficha se baja hasta MODO.
        /// </summary>
        private void Navegacion()
        {
            T17Button modo = pausa.m_SessionModeButton;
            if (modo == null) return;
            if (!navModo.HasValue) navModo = modo.navigation;
            Navigation nm = navModo.Value;
            if (botonesFicha.Count > 0)
            {
                nm.mode = Navigation.Mode.Explicit;
                nm.selectOnUp = botonesFicha[botonesFicha.Count - 1];
                nm.selectOnRight = botonesFicha[botonesFicha.Count - 1];
            }
            modo.navigation = nm;
            for (int i = 0; i < botonesFicha.Count; i++)
            {
                Navigation n = botonesFicha[i].navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnUp = i > 0 ? botonesFicha[i - 1] : null;
                n.selectOnDown = i + 1 < botonesFicha.Count ? botonesFicha[i + 1] : (Selectable)modo;
                n.selectOnLeft = navModo.Value.selectOnLeft; // a SALIR, como MODO
                n.selectOnRight = null;
                botonesFicha[i].navigation = n;
            }
        }

        /// <summary>El icono de LAN del selector: dos pantallas con su pie, unidas por un cable; 12×8 casillas de 3.</summary>
        private static void DibujarPcsPequenos(Transform padre)
        {
            const float u = 3;
            Color oscuro = Piezas.TextoCabecera, pantalla = Piezas.FilaClara, cable = new Color32(0xb8, 0x86, 0x0b, 0xff);
            float[,] dibujo =
            {
                { 0, 0, 5, 1, 0 }, { 7, 0, 5, 1, 0 }, { 0, 1, 1, 2, 0 }, { 4, 1, 1, 2, 0 }, { 7, 1, 1, 2, 0 }, { 11, 1, 1, 2, 0 },
                { 0, 3, 5, 1, 0 }, { 7, 3, 5, 1, 0 }, { 2, 4, 1, 1, 0 }, { 9, 4, 1, 1, 0 }, { 1, 5, 3, 1, 0 }, { 8, 5, 3, 1, 0 },
                { 1, 1, 3, 2, 1 }, { 8, 1, 3, 2, 1 },
                { 2, 6, 1, 1, 2 }, { 9, 6, 1, 1, 2 }, { 2, 7, 8, 1, 2 },
            };
            for (int i = 0; i < dibujo.GetLength(0); i++)
            {
                Color col = dibujo[i, 4] == 0 ? oscuro : dibujo[i, 4] == 1 ? pantalla : cable;
                Piezas.Caja(padre, "Pc" + i, dibujo[i, 0] * u, dibujo[i, 1] * u, dibujo[i, 2] * u, dibujo[i, 3] * u, col);
            }
        }

        /// <summary>Dos PC unidos por un cable (22×14 casillas del lienzo, de `u` unidades de referencia cada una).</summary>
        private static void DibujarPcs(Transform padre, float x, float y, float u)
        {
            Color oscuro = Piezas.TextoCabecera, pantalla = Piezas.FilaClara, cable = new Color32(0xb8, 0x86, 0x0b, 0xff);
            float[,] dibujo =
            {
                { 0, 1, 8, 6, 0 }, { 14, 1, 8, 6, 0 }, { 3, 7, 2, 2, 0 }, { 17, 7, 2, 2, 0 }, { 2, 9, 4, 1, 0 }, { 16, 9, 4, 1, 0 },
                { 1, 2, 6, 4, 1 }, { 15, 2, 6, 4, 1 },
                { 4, 10, 1, 3, 2 }, { 4, 12, 14, 1, 2 }, { 17, 10, 1, 3, 2 },
            };
            for (int i = 0; i < dibujo.GetLength(0); i++)
            {
                Color col = dibujo[i, 4] == 0 ? oscuro : dibujo[i, 4] == 1 ? pantalla : cable;
                Piezas.Caja(padre, "Pc" + i, x + dibujo[i, 0] * u, y + dibujo[i, 1] * u, dibujo[i, 2] * u, dibujo[i, 3] * u, col);
            }
        }

        // ------------------------------------------------------------------ botón MODO y su selector

        /// <summary>
        /// El botón MODO dice «LAN» con la partida LAN (los dos; el del invitado lo tiene apagado el juego y antes decía
        /// PRIVADA). El del anfitrión dice además «2 de 4 dentro» en el sitio de su animación (lámina Pausa.dc.html).
        /// </summary>
        private void Modo(VistaLan v, ContenidoPausa c)
        {
            if (pausa.m_PlaymodeText == null) return;
            if (pausa.m_PlaymodeText.m_LocalizationTag != Localizacion.Modo)
            {
                pausa.m_PlaymodeText.SetNewLocalizationTag(Localizacion.Modo);
                modoCambiado = true;
            }
            if (v.Rol == RolLan.Anfitrion) Detalle(c.ModoDetalle);
        }

        /// <summary>«2 de 4 dentro» en el sitio de la animación del botón MODO (hijo «Animation», 315,7×62,2 de referencia).</summary>
        private void Detalle(string texto)
        {
            if (pausa.m_SessionModeButton == null || texto == null) return;
            Transform boton = pausa.m_SessionModeButton.transform;
            Transform anim = boton.Find("Animation");
            if (anim == null) return;
            // Se oculta con un CanvasGroup a 0 y no apagándola: el Animator del botón vuelve a encender ese hijo en
            // algunas transiciones (MEDIDO 27-nov: con «¿CERRAR LA PARTIDA LAN?» abierta se veían la animación y el detalle).
            if (animacionOculta == null)
            {
                animacionOculta = anim.GetComponent<CanvasGroup>();
                grupoAnimacionNuevo = animacionOculta == null;
                if (grupoAnimacionNuevo) animacionOculta = anim.gameObject.AddComponent<CanvasGroup>();
                alfaAnimacion = animacionOculta.alpha;
            }
            animacionOculta.alpha = 0;
            if (detalle != null && texto == textoDetalle) return;
            if (detalle != null) Destroy(detalle.gameObject);
            textoDetalle = texto;
            RectTransform a = (RectTransform)anim;
            GameObject go = new GameObject("LanDetalle", typeof(RectTransform));
            go.layer = anim.gameObject.layer;
            detalle = (RectTransform)go.transform;
            detalle.SetParent(boton, false);
            detalle.anchorMin = a.anchorMin;
            detalle.anchorMax = a.anchorMax;
            detalle.pivot = a.pivot;
            detalle.anchoredPosition = a.anchoredPosition;
            detalle.sizeDelta = a.sizeDelta;
            detalle.localScale = a.localScale;
            detalle.SetSiblingIndex(a.GetSiblingIndex() + 1);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            float w = a.rect.width, h = a.rect.height;
            const float u = 3, ix = 12;
            DibujarPcs(detalle, ix, Mathf.Max(0, (h - 14 * u) / 2), u);
            float tx = ix + 22 * u + 15;
            Piezas.Texto(detalle, "Texto", tx, 0, Math.Max(10, w - tx - 6), h, 20, Piezas.TextoCuerpo, TextAnchor.MiddleLeft).text = texto;
        }

        /// <summary>
        /// LAN como cuarta opción del selector de modo (lámina ModoLan.dc.html): un clon de la de PÚBLICA que llama al
        /// modelo, con el dibujo de los dos PC en vez del globo. Con la partida LAN, PRIVADA y PÚBLICA no se pueden elegir
        /// (irían a Steam con el modo LAN puesto) y la casilla de contraseña de PÚBLICA se oculta; se navega LOCAL ↔ LAN
        /// (la navegación del juego es explícita y en ciclo: sin tocarla, a LAN no se llegaba con mando ni teclado).
        /// </summary>
        private void Selector(VistaLan v)
        {
            BaseContextMenu menu = pausa.m_PlayModeContextMenu;
            if (menu == null || menu.m_Items == null || menu.m_Items.Length < 3 || v.Rol != RolLan.Anfitrion) return;
            if (itemLan == null) CrearItemLan(menu);
            menu.m_Items[1].interactable = false;
            menu.m_Items[2].interactable = false;
            Transform clave = menu.transform.Find("PasswordButton");
            if (clave != null && clave.gameObject.activeSelf)
            {
                clave.gameObject.SetActive(false);
                claveOculta = clave.gameObject;
            }
            // Al abrirse, el juego selecciona su opción por el tipo de sala (privada); se pasa a LAN.
            bool abierto = menu.isContextMenuOpen;
            if (abierto && !selectorAbierto) Piezas.Seleccionar(itemLan.gameObject);
            selectorAbierto = abierto;
        }

        private void CrearItemLan(BaseContextMenu menu)
        {
            T17Button[] originales = menu.m_Items;
            navItems = new Navigation[originales.Length];
            pulsablesItems = new bool[originales.Length];
            for (int i = 0; i < originales.Length; i++)
            {
                navItems[i] = originales[i].navigation;
                pulsablesItems[i] = originales[i].interactable;
            }
            T17Button modelo = originales[2];
            GameObject go = Instantiate(modelo.gameObject, modelo.transform.parent, false);
            go.name = "LanModo";
            itemLan = go.GetComponent<T17Button>();
            itemLan.onClick = new Button.ButtonClickedEvent();
            itemLan.onClick.AddListener(delegate
            {
                menu.Hide();
                Modelo.ElegirLanEnLaPausa();
            });
            // Hijos medidos del clon de PÚBLICA (27-nov): «Text» (título), «Icon», «Body» (apagado en PC) y «Body - PC».
            foreach (Transform h in go.transform)
            {
                T17Text tx = h.GetComponent<T17Text>();
                if (h.name == "Text" && tx != null) tx.SetNewLocalizationTag(Localizacion.Modo);
                else if (h.name == "Body" && tx != null)
                {
                    tx.SetNewLocalizationTag(Localizacion.ModoTexto);
                    h.gameObject.SetActive(true);
                }
                else if (h.name.StartsWith("Body", StringComparison.Ordinal)) h.gameObject.SetActive(false);
                else if (h.name == "Icon")
                {
                    Image globo = h.GetComponent<Image>();
                    if (globo != null) globo.enabled = false;
                    // Del alto de la casa, el candado y el globo (25 de referencia, MEDIDO 28-nov) con casillas de 3 (píxeles
                    // enteros a 720p, 1080p y 1440p): 12×8 casillas = 36×24, desde la esquina del hueco (que cae en múltiplo
                    // de 3). Antes, 22×14 casillas de 1,5: medía la mitad (revisión f2-3, V6).
                    DibujarPcsPequenos(h);
                }
            }
            List<T17Button> items = new List<T17Button>(originales);
            items.Add(itemLan);
            menu.m_Items = items.ToArray();
            T17Button local = originales[0];
            Navigation nl = local.navigation;
            nl.mode = Navigation.Mode.Explicit;
            nl.selectOnUp = itemLan;
            nl.selectOnDown = itemLan;
            local.navigation = nl;
            Navigation nn = itemLan.navigation;
            nn.mode = Navigation.Mode.Explicit;
            nn.selectOnUp = local;
            nn.selectOnDown = local;
            nn.selectOnLeft = null;
            nn.selectOnRight = null;
            itemLan.navigation = nn;
        }

        // ------------------------------------------------------------------ aviso del chat (bloque V)

        /// <summary>En la prisión, quien no se dejó entrar sale una vez en el chat del juego.</summary>
        private void AvisoEnElChat(VistaLan v)
        {
            if (v.Rol != RolLan.Anfitrion || string.IsNullOrEmpty(v.Rechazado))
            {
                if (v.Rol != RolLan.Anfitrion) avisadoRechazado = null;
                return;
            }
            if (!v.EnPrision || v.Rechazado == avisadoRechazado) return;
            ChatFeedManager chat = ChatFeedManager.GetInstance();
            Gamer g = Gamer.GetPrimaryGamer();
            if (chat == null || g == null) return;
            chat.DisplayMessageToUser(g, Textos.AlguienIntentaEntrar(v.Rechazado), ChatFeedManager.MessageTag.System, false);
            avisadoRechazado = v.Rechazado;
            EscapistsLAN.Juego.EstadoLan.Contar("chat: alguien intenta entrar"); // para medirlo (lan.py caso=rechazado)
        }
    }
}
