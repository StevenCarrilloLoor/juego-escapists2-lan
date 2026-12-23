// Diagnóstico de la interfaz para el laboratorio (ApiLan): qué teclas y botones tiene cada acción de Rewired, qué
// fuentes y sprites del juego hay cargados y un volcado a PNG de un sprite para ver sus bordes antes de estirarlo.
// Nada de esto lo usa el jugador y NADA escribe ficheros: el PNG vuelve en base64 y lo guarda quien lo pide.
// TRAMPA (pisada el 27-nov): Application.persistentDataPath NO es el perfil de la instancia del laboratorio para el
// código del mod (el laboratorio solo lo desvía dentro de las clases de guardado del juego): es el LocalLow REAL del dueño.
using System;
using System.Collections.Generic;
using System.Linq;
using Rewired;
using UnityEngine;

namespace EscapistsLAN.Interfaz
{
    public static class Diagnostico
    {
        public static readonly string[] AccionesUi =
        {
            "UI_Submit", "UI_Cancel", "UI_Close", "UI_Save", "UI_Drop", "UI_PutIntoHidden", "UI_CycleLeft", "UI_CycleRight",
            "UI_PrevPage", "UI_NextPage", "UIHorizontal", "UIVertical", "Pause", "SecondaryInteraction",
        };

        /// <summary>Por acción: teclas (teclado), botones de ratón y de mando que tiene el jugador primario.</summary>
        public static Dictionary<string, object> Mapas()
        {
            Dictionary<string, object> r = new Dictionary<string, object>();
            Gamer g = Gamer.GetPrimaryGamer();
            Rewired.Player p = g == null ? null : g.m_RewiredPlayer;
            if (p == null)
            {
                r["error"] = "sin jugador de Rewired";
                return r;
            }
            foreach (string accion in AccionesUi)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                foreach (ControllerType t in new ControllerType[] { ControllerType.Keyboard, ControllerType.Mouse, ControllerType.Joystick })
                {
                    List<string> l = new List<string>();
                    try
                    {
                        foreach (ActionElementMap m in p.controllers.maps.ButtonMapsWithAction(t, accion, false)) l.Add(m.elementIdentifierName);
                        foreach (ActionElementMap m in p.controllers.maps.AxisMapsWithAction(t, accion, false)) l.Add(m.elementIdentifierName + " eje");
                    }
                    catch (Exception e)
                    {
                        l.Add("<" + e.GetType().Name + ">");
                    }
                    d[t.ToString()] = l;
                }
                r[accion] = d;
            }
            List<string> categorias = new List<string>();
            try
            {
                foreach (ControllerMap m in p.controllers.maps.GetAllMaps(ControllerType.Keyboard))
                {
                    InputMapCategory c = ReInput.mapping.GetMapCategory(m.categoryId);
                    categorias.Add((c == null ? m.categoryId.ToString() : c.name) + (m.enabled ? " encendido" : " apagado"));
                }
            }
            catch (Exception e)
            {
                categorias.Add("<" + e.GetType().Name + ">");
            }
            r["mapas_de_teclado"] = categorias;
            r["mandos"] = p.controllers.joystickCount;
            return r;
        }

        public static List<string> Fuentes()
        {
            List<string> l = new List<string>();
            foreach (Font f in Resources.FindObjectsOfTypeAll<Font>()) l.Add(f.name + " (" + f.fontSize + ")");
            l.Sort();
            return l;
        }

        /// <summary>Sprites cargados cuyo nombre contiene el filtro: tamaño, borde de 9 piezas y textura.</summary>
        public static List<string> Sprites(string filtro)
        {
            List<string> l = new List<string>();
            foreach (Sprite s in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (!string.IsNullOrEmpty(filtro) && s.name.IndexOf(filtro, StringComparison.OrdinalIgnoreCase) < 0) continue;
                Vector4 b = s.border;
                l.Add(s.name + "  " + (int)s.rect.width + "x" + (int)s.rect.height + "  borde " + (int)b.x + "," + (int)b.y + "," + (int)b.z + "," + (int)b.w
                      + "  ppu " + s.pixelsPerUnit + "  tex " + (s.texture == null ? "-" : s.texture.name));
            }
            l.Sort();
            return l.Distinct().ToList();
        }

        /// <summary>Rectángulo del sprite en su textura («x y ancho alto», origen abajo a la izquierda) y la textura.</summary>
        public static string RectSprite(string nombre)
        {
            foreach (Sprite x in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (x.name != nombre) continue;
                Rect r = x.textureRect;
                return r.x + " " + r.y + " " + r.width + " " + r.height + " " + (x.texture == null ? "-" : x.texture.name + " " + x.texture.width + "x" + x.texture.height)
                       + " packed=" + x.packed + " rect=" + x.rect.x + "," + x.rect.y;
            }
            return "no está cargado: " + nombre;
        }

        /// <summary>La textura entera del sprite como PNG en base64 (para recortar fuera y ver qué convención de y vale).</summary>
        public static string VolcarTextura(string nombreSprite)
        {
            Sprite s = null;
            foreach (Sprite x in Resources.FindObjectsOfTypeAll<Sprite>()) if (x.name == nombreSprite) { s = x; break; }
            if (s == null || s.texture == null) return "no está cargado: " + nombreSprite;
            Texture2D t = s.texture;
            RenderTexture rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32);
            RenderTexture antes = RenderTexture.active;
            try
            {
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                Texture2D salida = new Texture2D(t.width, t.height, TextureFormat.ARGB32, false);
                salida.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
                salida.Apply();
                string png = Convert.ToBase64String(salida.EncodeToPNG());
                UnityEngine.Object.Destroy(salida);
                return png;
            }
            finally
            {
                RenderTexture.active = antes;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>El sprite como PNG en base64 (por una RenderTexture: las texturas del juego no se pueden leer).</summary>
        public static string VolcarSprite(string nombre)
        {
            Sprite s = null;
            foreach (Sprite x in Resources.FindObjectsOfTypeAll<Sprite>()) if (x.name == nombre) { s = x; break; }
            if (s == null || s.texture == null) return "no está cargado: " + nombre;
            Texture2D t = s.texture;
            RenderTexture rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32);
            RenderTexture antes = RenderTexture.active;
            try
            {
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                Rect r = s.textureRect;
                Texture2D salida = new Texture2D((int)r.width, (int)r.height, TextureFormat.ARGB32, false);
                // ReadPixels lee desde abajo a la izquierda, igual que textureRect.
                salida.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0);
                salida.Apply();
                string png = Convert.ToBase64String(salida.EncodeToPNG());
                UnityEngine.Object.Destroy(salida);
                return png;
            }
            finally
            {
                RenderTexture.active = antes;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
