// Esc y B (UI_Cancel) con los diálogos LAN, sin Unity (se prueba en pruebas\Plugin, P71-P72). Lo usa Interfaz\InterfazLan.cs.
namespace EscapistsLAN.Logica
{
    /// <summary>
    /// Entre dos diálogos LAN hay un respiro de 0,6 s sin caja (InterfazLan.Dialogos), porque el juego devuelve la misma
    /// caja mientras aún se oculta. En ese hueco la pantalla de detrás volvía a responder: Submit y el teclado del PC ya
    /// se callaban, pero Esc no, y cortaba al invitado sin que llegara a salir el diálogo del resultado (revisión del
    /// 17-dic, teclado-esc-en-el-hueco).
    /// Con un diálogo LAN a la vista, Esc/B pulsa su botón de salida (DialogoLan.Salida; decisión del 17-dic con la
    /// opción recomendada de DISENO-PANEL.md, «Navegación»). Un Esc es una sola acción: el segundo de una doble
    /// pulsación no saca además de la pantalla de detrás.
    /// </summary>
    public sealed class TeclaAtras
    {
        private double salioEn = double.NegativeInfinity;

        /// <summary>
        /// El diálogo pedido aún no se ve: hay uno pedido (<paramref name="pedido"/>), su caja no está a la vista y no ha
        /// pasado <paramref name="callarHasta"/>. Ese tope es un segundo más que el respiro: si el juego no diera caja, la
        /// pantalla no se queda muda.
        /// </summary>
        public static bool EnCamino(bool pedido, bool cajaALaVista, double ahora, double callarHasta)
        {
            return pedido && !cajaALaVista && ahora < callarHasta;
        }

        /// <summary>
        /// ¿Esc/B pulsa el botón de salida? Solo con una caja LAN propia a la vista (los diálogos del juego se quedan como
        /// son), fuera del hueco y si el diálogo tiene salida.
        /// </summary>
        public static bool PulsaLaSalida(bool cajaPropiaALaVista, bool enCamino, int salida)
        {
            return cajaPropiaALaVista && !enCamino && salida >= 0;
        }

        /// <summary>
        /// ¿Es la caja LAN la de arriba cuando se suelta Esc/B? Lo es si la selección está en uno de sus botones (el juego
        /// enfoca la última caja que sale: T17DialogBox.OnAllowedToShow → Focus) o si no hay ninguna otra caja del juego
        /// abierta. Si un aviso del juego salió encima, el Esc es para él y la caja LAN de debajo no se toca (segunda
        /// revisión del 17-dic, nuevo-esc-actua-bajo-dialogo-del-juego).
        /// </summary>
        public static bool CajaArriba(bool seleccionEnLaCaja, int otrasCajasAbiertas)
        {
            return seleccionEnLaCaja || otrasCajasAbiertas <= 0;
        }

        /// <summary>Esc acaba de sacar de un diálogo LAN, en <paramref name="ahora"/> segundos.</summary>
        public void SalioDeUnDialogo(double ahora)
        {
            salioEn = ahora;
        }

        /// <summary>
        /// Esc en la pantalla de detrás (InterfazLan.Atras): nada mientras el diálogo pedido está en camino, ni durante
        /// <see cref="DobleClic.Ventana"/> después de que Esc sacara de un diálogo. Así el segundo Esc de una doble
        /// pulsación no saca además de la pantalla.
        /// </summary>
        public bool AtrasPermitido(bool enCamino, double ahora)
        {
            if (enCamino) return false;
            return !RecienSalido(ahora);
        }

        /// <summary>
        /// ¿Sacó Esc de un diálogo LAN hace menos de <see cref="DobleClic.Ventana"/>? Mientras tanto, otro Esc, B o Pausa
        /// no actúa: ni en la pantalla LAN (AtrasPermitido) ni en la prisión. En la prisión, la pausa del juego no se
        /// cierra ni se abre con él (Juego\Parches, Pre_PausaSinSegundoEsc y Pre_SinPausaTrasEsc). MEDIDO 17-dic con la
        /// DLL 9303a034: dos Esc a 0,12 s sobre «¿DEJAR ENTRAR?» cerraban la pausa, o la abrían en pleno juego.
        /// </summary>
        public bool RecienSalido(double ahora)
        {
            return ahora - salioEn < DobleClic.Ventana && ahora >= salioEn;
        }
    }
}
