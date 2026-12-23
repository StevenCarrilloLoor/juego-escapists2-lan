// Las ilustraciones propias (recursos\*.png, arte de píxeles que dibuja herramientas\dibujar_ilustraciones.py) van
// incrustadas en la DLL (plugin\compilar.ps1) y se cargan aquí como texturas con filtro de punto, sin mipmaps: cada PNG
// mide un tercio de su rectángulo de referencia, así cada píxel de dibujo sale de 2×2, 3×3 o 4×4 píxeles de pantalla
// exactos a 720p, 1080p y 1440p. La versión gris (deshabilitado) se saca en memoria de la misma textura.
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace EscapistsLAN.Interfaz
{
    public static class Recursos
    {
        /// <summary>Ficha del menú: va en un rectángulo de 228×171 de referencia (FichaMenu).</summary>
        public const string FichaLan = "ficha-lan-76x57.png";
        /// <summary>Fichas grandes del inicio: van en un rectángulo de 807×315 de referencia (InterfazLan.FichaGrande).</summary>
        public const string CrearPartida = "crear-partida-269x105.png";
        public const string Unirse = "unirse-269x105.png";
        public const string Esperando = "esperando-148x34.png";

        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> grises = new Dictionary<string, Texture2D>();

        /// <summary>null si no está (la interfaz sigue sin la ilustración).</summary>
        public static Texture2D Textura(string nombre)
        {
            Texture2D t;
            if (cache.TryGetValue(nombre, out t) && t != null) return t;
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("EscapistsLAN." + nombre);
            if (s == null) return null;
            byte[] b;
            using (s)
            {
                b = new byte[s.Length];
                int leidos = 0;
                while (leidos < b.Length)
                {
                    int n = s.Read(b, leidos, b.Length - leidos);
                    if (n <= 0) break;
                    leidos += n;
                }
            }
            t = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            t.LoadImage(b, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.anisoLevel = 0;
            t.name = "EscapistsLAN-" + nombre;
            cache[nombre] = t;
            return t;
        }

        /// <summary>La misma ilustración en escala de grises (para el deshabilitado del juego); null si no está.</summary>
        public static Texture2D Gris(string nombre)
        {
            Texture2D g;
            if (grises.TryGetValue(nombre, out g) && g != null) return g;
            Texture2D t = Textura(nombre);
            if (t == null) return null;
            Color32[] px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                // Luminancia, un poco aclarada hacia el gris del cuerpo deshabilitado (como la ilustración de CONTINUAR).
                int l = (299 * px[i].r + 587 * px[i].g + 114 * px[i].b) / 1000;
                byte v = (byte)(l + (224 - l) / 4);
                px[i] = new Color32(v, v, v, px[i].a);
            }
            g = new Texture2D(t.width, t.height, TextureFormat.ARGB32, false);
            g.SetPixels32(px);
            g.Apply(false, false);
            g.filterMode = FilterMode.Point;
            g.wrapMode = TextureWrapMode.Clamp;
            g.name = t.name + "-gris";
            grises[nombre] = g;
            return g;
        }
    }
}
