// La pantalla «JUGAR POR LAN» del frontal: una FrontendMenuBehaviour hija del menú principal (como el aviso de DLC), así
// hereda del juego el título de arriba a la derecha (MenuName), la barra de ayudas (m_LegendTextItem) y volver con B/Esc
// (NavigateOnUICancel). Lo que se pinta dentro lo pone InterfazLan.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace EscapistsLAN.Interfaz
{
    public sealed class PantallaMenuLan : FrontendMenuBehaviour
    {
        public const string Nombre = "PanelLan";

        /// <summary>Crea la pantalla (inactiva) junto al menú principal y la añade a su lista de pantallas del frontal.</summary>
        public static PantallaMenuLan Crear(MainFrontendMenu menu, UnityAction atras)
        {
            Transform padre = menu.transform.parent;
            Transform ya = padre.Find(Nombre);
            if (ya != null) Object.Destroy(ya.gameObject);
            GameObject go = new GameObject(Nombre, typeof(RectTransform));
            go.SetActive(false); // Show solo actúa si está inactiva (BaseMenuBehaviour.cs:329)
            go.layer = menu.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            RectTransform m = (RectTransform)menu.transform;
            rt.SetParent(padre, false);
            rt.anchorMin = m.anchorMin;
            rt.anchorMax = m.anchorMax;
            rt.pivot = m.pivot;
            rt.anchoredPosition = m.anchoredPosition;
            rt.sizeDelta = m.sizeDelta;
            // ANTES del primer Show: el menú busca su NavigateOnUICancel una sola vez (BaseMenuBehaviour.cs:253-261).
            NavigateOnUICancel c = go.AddComponent<NavigateOnUICancel>();
            c.m_DoThisOnUICancel = new UnityEvent();
            c.m_DoThisOnUICancel.AddListener(atras);
            PantallaMenuLan p = go.AddComponent<PantallaMenuLan>();
            p.m_MenuBody = menu.m_MenuBody;
            p.MenuName = Localizacion.Titulo;
            p.m_LegendTextItem = menu.m_LegendTextItem;
            p.m_LegendLocalisationTag = Localizacion.AyudasInicio;
            p.m_LegendIconData = new List<LegendIconData>(); // la usa UpdateLegendText; en un componente nuevo es null
            p.m_bSelectTopElementOnShow = true;
            try
            {
                List<BaseMenuBehaviour> lista = FrontEndFlow.Instance.m_MainMenu.m_FrontEndTabableMenuTypes[FrontendRootMenu.FrontendMenuTypeToOpen.MainMenu].m_Menus;
                if (!lista.Contains(p)) lista.Add(p); // así cuenta como hija abierta (IsChildMenuOpen, botón Atrás del ratón)
            }
            catch (System.Exception)
            {
            }
            return p;
        }
    }
}
