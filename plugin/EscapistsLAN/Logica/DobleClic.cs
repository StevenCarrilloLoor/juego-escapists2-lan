// El segundo clic de un doble clic, sin Unity (se prueba en pruebas\Plugin, P64-P65). Lo usa Interfaz\Piezas.cs.
using System;

namespace EscapistsLAN.Logica
{
    /// <summary>
    /// Un clic que cambia la pantalla deja otro botón debajo del puntero, y el segundo clic de un doble clic lo pulsaba:
    /// JUGAR POR LAN abría UNIRSE, y cada diálogo que se cerraba pulsaba lo que hubiera detrás (MEDIDO 16-dic,
    /// docs\revision\20261216-botones-barrido.md). Se ignora el clic que llega poco después del anterior, en el mismo
    /// sitio y con la pantalla ya cambiada. Dos clics seguidos sin cambio de pantalla (dos cifras en el teclado de la
    /// dirección) cuentan los dos, y moverse antes del segundo también lo deja pasar: eso ya es un clic pensado.
    /// </summary>
    public sealed class DobleClic
    {
        /// <summary>Segundos: el tiempo de doble clic de Windows por defecto (500 ms).</summary>
        public const double Ventana = 0.5;

        /// <summary>Píxeles de pantalla: lo que se mueve la mano sin querer entre los dos clics de un doble clic.</summary>
        public const float Radio = 6f;

        private double clicEn = double.NegativeInfinity;
        private float clicX, clicY;
        private int generacionDelClic = -1;

        /// <summary>Sube cada vez que cambia lo que hay debajo del puntero: otra vista, la pantalla que se abre o se cierra, un diálogo que sale o se va.</summary>
        public int Generacion { get; private set; }

        public void Cambio()
        {
            Generacion++;
        }

        /// <summary>
        /// ¿La vista rehecha deja otra cosa bajo el foco o el puntero? Pasa con otra pantalla. También pasa cuando la
        /// pulsación pide llevar el foco a otro botón de la misma vista (<paramref name="saltoPedido"/>) y el seleccionado
        /// ya no es el de antes (por nombre: la vista rehecha tiene botones nuevos con los mismos nombres). Una fila de
        /// RECIENTES pone la dirección y lleva el foco a UNIRSE. Sin esto, la segunda pulsación rápida llamaba (revisión del
        /// 17-dic, teclado-reciente-doble-intro-llama).
        /// </summary>
        public static bool CambiaLoDeDebajo(bool otraPantalla, bool saltoPedido, string seleccionAntes, string seleccionDespues)
        {
            return otraPantalla || (saltoPedido && seleccionAntes != seleccionDespues);
        }

        /// <summary>
        /// Un clic de ratón que va a hacer algo, en <paramref name="ahora"/> segundos y en (x, y). Devuelve cierto si es el
        /// rebote de un doble clic y no debe hacer nada. Si no lo es, lo apunta como el último clic.
        /// </summary>
        public bool Rebote(double ahora, float x, float y)
        {
            float dx = x - clicX, dy = y - clicY;
            bool rebote = ahora - clicEn < Ventana && ahora >= clicEn && generacionDelClic != Generacion && dx * dx + dy * dy <= Radio * Radio;
            if (rebote) return true;
            clicEn = ahora;
            clicX = x;
            clicY = y;
            generacionDelClic = Generacion;
            return false;
        }

        private double teclaEn = double.NegativeInfinity;
        private int generacionDeLaTecla = -1;

        /// <summary>
        /// Lo mismo con el teclado o el mando (Intro, Espacio, A), sin posición: la segunda pulsación que llega menos de
        /// <see cref="Ventana"/> después de la anterior, con la pantalla ya cambiada, caía en el botón que la vista nueva
        /// selecciona solo (CERRAR PARTIDA dos veces la volvía a crear; auditoría estado-doble-pulsacion-salta-a-otra-accion).
        /// Pulsaciones seguidas en la misma vista (cifras del teclado de la dirección) cuentan todas. Lleva su propio
        /// registro: un clic de ratón no cuenta como la tecla anterior ni al revés.
        /// </summary>
        public bool ReboteDeTecla(double ahora)
        {
            bool rebote = ahora - teclaEn < Ventana && ahora >= teclaEn && generacionDeLaTecla != Generacion;
            if (rebote) return true;
            teclaEn = ahora;
            generacionDeLaTecla = Generacion;
            return false;
        }
    }
}
