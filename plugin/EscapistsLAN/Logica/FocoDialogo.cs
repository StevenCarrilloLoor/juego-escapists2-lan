// Dónde va el foco de un diálogo LAN, sin Unity (se prueba en pruebas\Plugin, P69). Lo usa Interfaz\InterfazLan.cs.
namespace EscapistsLAN.Logica
{
    /// <summary>
    /// Cada diálogo LAN dice qué botón lleva el foco con el teclado o el mando (DialogoLan.Foco: el de la acción principal;
    /// en «¿CERRAR LA PARTIDA LAN?», SEGUIR JUGANDO). Con el ratón no hay selección (regla del juego): se espera a que mande
    /// el teclado, y si para entonces la selección está en el botón que tocó el puntero, se respeta (B2, 16-dic). Lo que
    /// no se respeta es el Decline que pone el propio juego al mostrar la caja (T17DialogBox.Focus): desde B2 se tomaba por
    /// «lo tocó el puntero» y, con el teclado, todos los diálogos abrían en el segundo botón (MEDIDO 17-dic,
    /// docs\revision\20261216-botones-barrido.md, «teclado-dialogo-foco-por-defecto»).
    /// Los botones van como object: en el juego son GameObject; aquí basta compararlos.
    /// </summary>
    public sealed class FocoDialogo
    {
        private object tocado;

        /// <summary>¿Hay un diálogo esperando su foco?</summary>
        public bool Pendiente { get; private set; }

        /// <summary>Sale un diálogo nuevo: el foco está por poner y nadie ha tocado sus botones.</summary>
        public void Mostrado()
        {
            Pendiente = true;
            tocado = null;
        }

        /// <summary>Un fotograma con el ratón mandando: el botón del diálogo que está bajo el puntero (null si ninguno).</summary>
        public void ConRaton(object bajoElPuntero)
        {
            if (Pendiente && bajoElPuntero != null) tocado = bajoElPuntero;
        }

        /// <summary>
        /// Manda el teclado o el mando y la selección está en <paramref name="seleccion"/>. Devuelve cierto si hay que
        /// poner el foco en el botón del diseño; falso si se respeta la selección porque es el botón que tocó el puntero.
        /// Después el diálogo ya no espera foco.
        /// </summary>
        public bool PonerElDelDiseno(object seleccion)
        {
            bool respetar = seleccion != null && tocado != null && ReferenceEquals(seleccion, tocado);
            Pendiente = false;
            tocado = null;
            return !respetar;
        }

        /// <summary>El diálogo se fue sin llegar a poner el foco.</summary>
        public void Olvidar()
        {
            Pendiente = false;
            tocado = null;
        }
    }
}
