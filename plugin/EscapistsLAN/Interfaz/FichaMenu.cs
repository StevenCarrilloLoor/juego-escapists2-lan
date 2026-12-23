// Ficha «JUGAR POR LAN» del menú principal: un clon de la de PRISIONES PERSONALIZADAS (su marco, su fuente, su sonido y
// su amarillo de selección por su Animator) en el hueco entre las dos columnas de fichas. Lo único que cambia del menú
// con el modo LAN apagado es que existe esta ficha y que Historial y Prisiones apuntan a ella al navegar
// (INTERFAZ-DEL-JUEGO.md, «Añadir la ficha»).
using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EscapistsLAN.Interfaz
{
    public static class FichaMenu
    {
        public const string Nombre = "LanButton";

        // MEDIDO 27-nov (ui_arbol): MenuBody y MainMenu en (96, 254) de referencia, 1728×687; PanelLeft acaba en x=1244 y
        // PanelRight empieza en 1552 (hueco de 308); la fila 1 empieza en y=310. La ficha pequeña mide 269×270.
        public const float Ancho = 269, Alto = 270;
        public const float X = 1244 + (308 - Ancho) / 2 - 96;  // relativo a MainMenu: centrada en el hueco
        public const float Y = 310 - 254;
        /// <summary>
        /// Rectángulo de la ilustración (ficha-lan-76x57.png ×3): 228×171 de referencia, centrado en la ficha en
        /// horizontal y en su sitio en vertical, con la esquina en múltiplos de 3 para que cada píxel del dibujo sean
        /// 2, 3 o 4 píxeles enteros a 720p, 1080p y 1440p (la del juego medía 229×170: revisión visual D12).
        /// </summary>
        public const float AnchoIlustracion = 228, AltoIlustracion = 171;
        private const float XAbsoluta = 96 + X, YAbsoluta = 254 + Y;

        public static T17Button Crear(MainFrontendMenu menu, Action abrir)
        {
            if (menu == null || menu.m_CustomPrisonsButton == null) return null;
            Transform ya = menu.transform.Find(Nombre);
            if (ya != null) UnityEngine.Object.Destroy(ya.gameObject);
            GameObject modelo = menu.m_CustomPrisonsButton;
            GameObject go = UnityEngine.Object.Instantiate(modelo, menu.transform, false);
            go.name = Nombre;
            go.SetActive(true);
            // Lo que el clon traería de la ficha original y no es suyo: sus disparadores y la cámara de su animación.
            foreach (EventTrigger et in go.GetComponents<EventTrigger>()) UnityEngine.Object.Destroy(et);
            T17Button b = go.GetComponent<T17Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(delegate { if (!Piezas.Rebote()) abrir(); }); // apunta la pulsación: la segunda de un doble clic o de dos Espacios no pulsa lo de la pantalla nueva (B3)
            b.OnButtonSelectEvent = new UnityEvent();
            b.OnButtonSelect = null;
            b.OnButtonDeselect = null;
            b.m_PC_UIAnimToRenderTex_HoverCapture = null;
            Gamer g = Gamer.GetPrimaryGamer();
            if (g != null) b.SetGamerForEventSystem(g, null);
            Piezas.Colocar((RectTransform)go.transform, X, Y, Ancho, Alto);
            // Ilustración propia donde la ficha pinta su animación (hijo «Animation», T17RawImage).
            // UI_DrawRenderTextureToRawImage, al clonarse, ya apagó la imagen en su Awake y volvió a poner la cámara de
            // la ficha original en el botón en su OnEnable (UI_DrawRenderTextureToRawImage.cs:16-28): se quita al
            // momento (si no, su Update pondría su textura) y se deshace lo que hizo.
            Transform anim = go.transform.Find("Animation");
            if (anim != null)
            {
                foreach (UI_DrawRenderTextureToRawImage d in anim.GetComponents<UI_DrawRenderTextureToRawImage>()) UnityEngine.Object.DestroyImmediate(d);
                RawImage ri = anim.GetComponent<RawImage>();
                Texture2D t = Recursos.Textura(Recursos.FichaLan);
                if (ri != null && t != null)
                {
                    ri.texture = t;
                    ri.uvRect = new Rect(0, 0, 1, 1);
                    ri.enabled = true;
                    Encajar((RectTransform)go.transform, (RectTransform)anim);
                }
            }
            b.m_PC_UIAnimToRenderTex_HoverCapture = null;
            Transform cab = go.transform.Find("HeaderText");
            T17Text texto = cab == null ? null : cab.GetComponent<T17Text>();
            if (texto != null) texto.SetNewLocalizationTag(Localizacion.Ficha);
            Enlazar(menu, b);
            return b;
        }

        /// <summary>La ilustración a 228×171, centrada en la ficha y con la esquina en la rejilla de 1,5 (ver AnchoIlustracion).</summary>
        private static void Encajar(RectTransform ficha, RectTransform anim)
        {
            Vector3[] w = new Vector3[4];
            anim.GetWorldCorners(w); // 1: arriba a la izquierda, 3: abajo a la derecha
            Vector3 a = ficha.InverseTransformPoint(w[1]), b = ficha.InverseTransformPoint(w[3]);
            float centro = -(a.y + b.y) / 2; // desde arriba de la ficha (pivote arriba a la izquierda)
            float x = (Ancho - AnchoIlustracion) / 2;
            float y = centro - AltoIlustracion / 2;
            // Múltiplos de 3: entero a 1080p, de 1,5 a 720p y de 0,75 a 1440p (con 1,5 a secas, a 1080p podía caer en medio píxel).
            x = Mathf.Round((XAbsoluta + x) / 3f) * 3f - XAbsoluta;
            y = Mathf.Round((YAbsoluta + y) / 3f) * 3f - YAbsoluta;
            // De la ficha al padre de «Animation» (puede no ser la ficha misma), anclado arriba a la izquierda del padre.
            RectTransform padre = anim.parent as RectTransform;
            Vector3 esquina = ficha.TransformPoint(new Vector3(x, -y, 0));
            Vector3 p = padre == null ? new Vector3(x, -y, 0) : padre.InverseTransformPoint(esquina);
            Rect rp = padre == null ? new Rect(0, 0, 0, 0) : padre.rect;
            anim.anchorMin = new Vector2(0, 1);
            anim.anchorMax = new Vector2(0, 1);
            anim.pivot = new Vector2(0, 1);
            anim.anchoredPosition = new Vector2(p.x - rp.xMin, p.y - rp.yMax);
            anim.sizeDelta = new Vector2(AnchoIlustracion, AltoIlustracion);
        }

        private static T17Button Buscar(MainFrontendMenu menu, string nombre)
        {
            foreach (T17Button x in menu.GetComponentsInChildren<T17Button>(true)) if (x.name == nombre) return x;
            return null;
        }

        /// <summary>Navegación explícita: Historial → ficha → Prisiones; abajo, Ayuda y opciones (no hay nada justo debajo).</summary>
        private static void Enlazar(MainFrontendMenu menu, T17Button ficha)
        {
            T17Button historial = Buscar(menu, "CriminalRecordButton");
            T17Button prisiones = menu.m_CustomPrisonsButton.GetComponent<T17Button>();
            T17Button ayuda = Buscar(menu, "HelpAndOptionsButton");
            Navigation n = new Navigation();
            n.mode = Navigation.Mode.Explicit;
            n.selectOnLeft = historial;
            n.selectOnRight = prisiones;
            n.selectOnDown = ayuda;
            ficha.navigation = n;
            if (historial != null)
            {
                Navigation h = historial.navigation;
                h.selectOnRight = ficha;
                historial.navigation = h;
            }
            if (prisiones != null)
            {
                Navigation p = prisiones.navigation;
                p.selectOnLeft = ficha;
                prisiones.navigation = p;
            }
        }
    }
}
