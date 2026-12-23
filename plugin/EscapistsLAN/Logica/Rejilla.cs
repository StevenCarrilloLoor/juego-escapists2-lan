// Navegación explícita por geometría, sin Unity: para cada control, quién está arriba, abajo, a la izquierda y a la
// derecha. Así cada pantalla propia tiene navegación explícita (la automática de Unity salta a controles de otras
// pantallas) sin escribir a mano cada vecino. Coordenadas de pantalla: x a la derecha, y hacia ABAJO.
using System;
using System.Collections.Generic;

namespace EscapistsLAN.Logica
{
    public sealed class Celda
    {
        public string Id;
        public float X, Y, Ancho, Alto;
        public bool Activa = true;

        public Celda() { }

        public Celda(string id, float x, float y, float ancho, float alto)
        {
            Id = id;
            X = x;
            Y = y;
            Ancho = ancho;
            Alto = alto;
        }
    }

    public sealed class Vecinos
    {
        public string Arriba, Abajo, Izquierda, Derecha;
    }

    public static class Rejilla
    {
        private const float Margen = 0.5f;
        /// <summary>Un vecino que no se solapa en el otro eje cuesta mucho más: solo se elige si no hay otro.</summary>
        private const float SinSolape = 100000f;

        /// <summary>Vecinos de cada celda activa. Las inactivas ni tienen vecinos ni lo son de nadie.</summary>
        public static Dictionary<string, Vecinos> Calcular(IList<Celda> celdas)
        {
            Dictionary<string, Vecinos> r = new Dictionary<string, Vecinos>();
            foreach (Celda a in celdas)
            {
                if (!a.Activa) continue;
                Vecinos v = new Vecinos();
                v.Derecha = Mejor(a, celdas, 1, 0);
                v.Izquierda = Mejor(a, celdas, -1, 0);
                v.Abajo = Mejor(a, celdas, 0, 1);
                v.Arriba = Mejor(a, celdas, 0, -1);
                r[a.Id] = v;
            }
            return r;
        }

        private static string Mejor(Celda a, IList<Celda> celdas, int dx, int dy)
        {
            Celda mejor = null;
            float costeMejor = float.MaxValue, solapeMejor = 0;
            foreach (Celda b in celdas)
            {
                if (b == a || !b.Activa) continue;
                float avance, solape, separacion;
                if (dx != 0)
                {
                    avance = dx > 0 ? b.X - (a.X + a.Ancho) : a.X - (b.X + b.Ancho);
                    solape = Math.Min(a.Y + a.Alto, b.Y + b.Alto) - Math.Max(a.Y, b.Y);
                    separacion = Math.Abs((b.Y + b.Alto / 2) - (a.Y + a.Alto / 2));
                }
                else
                {
                    avance = dy > 0 ? b.Y - (a.Y + a.Alto) : a.Y - (b.Y + b.Alto);
                    solape = Math.Min(a.X + a.Ancho, b.X + b.Ancho) - Math.Max(a.X, b.X);
                    separacion = Math.Abs((b.X + b.Ancho / 2) - (a.X + a.Ancho / 2));
                }
                if (avance < -Margen) continue; // no está en esa dirección
                float coste = solape > Margen ? avance : SinSolape + avance + separacion;
                bool gana = mejor == null || coste < costeMejor - Margen
                            || (Math.Abs(coste - costeMejor) <= Margen && solape > solapeMejor + Margen);
                if (gana)
                {
                    mejor = b;
                    costeMejor = coste;
                    solapeMejor = solape;
                }
            }
            return mejor == null ? null : mejor.Id;
        }
    }
}
