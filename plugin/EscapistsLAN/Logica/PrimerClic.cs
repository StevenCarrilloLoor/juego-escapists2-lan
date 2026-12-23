// A qué clics se adelanta el cambio de teclado a ratón, sin Unity (se prueba en pruebas\Plugin, P74). Lo usa Interfaz\RatonLan.cs.
namespace EscapistsLAN.Logica
{
    /// <summary>
    /// El juego pasa del teclado al ratón después de procesar el clic, así que el primer clic tras el teclado se pierde,
    /// también en sus propios botones (MEDIDO 16-dic sin el mod). RatonLan adelanta ese cambio solo para lo del mod.
    /// </summary>
    public static class PrimerClic
    {
        /// <summary>
        /// ¿Se adelanta el cambio para este clic? Con la pantalla LAN abierta, siempre. Fuera de ella, solo si cae en algo
        /// del mod: la ficha del menú, la opción LAN del selector de MODO, un botón propio (los de la ficha de la pausa) o
        /// un botón de una caja de diálogo LAN. Esto último se añadió porque, en la prisión, el primer clic en «¿DEJAR
        /// ENTRAR?» o «¿CERRAR LA PARTIDA LAN?» se perdía (revisión del 17-dic, raton-dialogos-lan-prision-primer-clic).
        /// Los botones del juego se quedan como son.
        /// </summary>
        public static bool SeAdelanta(bool pantallaLanAbierta, bool hayDestino, bool ficha, bool opcionLan, bool botonPropio, bool botonDeCajaLan)
        {
            if (pantallaLanAbierta) return true;
            return hayDestino && (ficha || opcionLan || botonPropio || botonDeCajaLan);
        }
    }
}
