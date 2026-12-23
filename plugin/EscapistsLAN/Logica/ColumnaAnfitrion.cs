// Reparto de la columna derecha del anfitrión (EN LA PARTIDA): cabecera, filas de jugadores, huecos libres, la caja de
// estado y la fila de quien no se dejó entrar. Sin Unity, para probarlo (P54). Unidades de referencia, y = 0 arriba.
using System;
using System.Collections.Generic;

namespace EscapistsLAN.Logica
{
    public static class ColumnaAnfitrion
    {
        public const float Cabecera = 60, Hueco = 13.5f, Fila = 84, FilaJusta = 57, Caja = 210, CajaMinima = 150, Rechazado = 126;
        /// <summary>Abajo del panel grande de la izquierda (InterfazLan.AltoGrande): ahí acaba la columna.</summary>
        public const float Final = 490.5f;

        public enum Tipo { Cabecera, Jugador, Libre, Caja, Rechazado }

        public struct Pieza
        {
            public Tipo Tipo;
            public int Indice;
            public float Y, Alto;
            public float Abajo { get { return Y + Alto; } }
        }

        /// <summary>
        /// Revisión f2-3, V7: la columna acaba abajo del panel grande. La fila del rechazado va pegada abajo; la caja de
        /// estado se estira hasta ella (o hasta abajo); los jugadores se aprietan (hasta 57, nombre y estado en una línea)
        /// si con la caja o el rechazado no caben de 84; los huecos libres solo si sobra sitio. Antes (27-nov): filas de 84,
        /// caja de 210 sin estirar y el rechazado solo si cabía antes de 513: con cuatro jugadores no salía.
        /// </summary>
        public static List<Pieza> Repartir(int jugadores, int libres, bool caja, bool rechazado)
        {
            List<Pieza> l = new List<Pieza>();
            l.Add(new Pieza { Tipo = Tipo.Cabecera, Y = 0, Alto = Cabecera });
            float y = Cabecera + Hueco;
            // Sitio para las filas (cada una con su hueco detrás) antes de lo que va abajo.
            float abajo = (caja ? CajaMinima : 0) + (caja && rechazado ? Hueco : 0) + (rechazado ? Rechazado : 0);
            float sitio = Final - y - abajo + (caja || rechazado ? 0 : Hueco);
            float alto = Fila;
            if (jugadores > 0 && jugadores * (Fila + Hueco) > sitio) alto = Math.Max(FilaJusta, sitio / jugadores - Hueco);
            float tope = y + sitio;
            for (int i = 0; i < jugadores; i++)
            {
                l.Add(new Pieza { Tipo = Tipo.Jugador, Indice = i, Y = y, Alto = alto });
                y += alto + Hueco;
            }
            for (int i = 0; i < libres && y + alto + Hueco <= tope + 0.01f; i++)
            {
                l.Add(new Pieza { Tipo = Tipo.Libre, Indice = i, Y = y, Alto = alto });
                y += alto + Hueco;
            }
            float fondoRechazado = rechazado ? Rechazado + Hueco : 0;
            if (caja) l.Add(new Pieza { Tipo = Tipo.Caja, Y = y, Alto = Final - fondoRechazado - y });
            if (rechazado) l.Add(new Pieza { Tipo = Tipo.Rechazado, Y = Final - Rechazado, Alto = Rechazado });
            return l;
        }
    }
}
