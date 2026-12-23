// Firma de un fallo para apuntarlo una sola vez (la interfaz no llena el registro en cada fotograma). Sin Unity: P61.
using System;

namespace EscapistsLAN.Logica
{
    public static class Fallos
    {
        /// <summary>
        /// Tipo, mensaje y DÓNDE falló: el método que lanzó o, si no se sabe, el primer marco de la pila. Todas las
        /// NullReferenceException traen el mismo mensaje: comparando solo tipo y mensaje, el fallo de otra parte no se
        /// apuntaba (verificación f2-3, F10).
        /// </summary>
        public static string Firma(Exception e)
        {
            string donde = null;
            try
            {
                if (e.TargetSite != null)
                    donde = (e.TargetSite.DeclaringType == null ? "" : e.TargetSite.DeclaringType.Name + ".") + e.TargetSite.Name;
            }
            catch (Exception)
            {
                // TargetSite puede fallar si el método ya no se puede cargar: queda la pila.
            }
            if (donde == null && e.StackTrace != null)
            {
                string pila = e.StackTrace.TrimStart();
                int fin = pila.IndexOf('\n');
                donde = (fin < 0 ? pila : pila.Substring(0, fin)).TrimEnd();
            }
            return e.GetType().Name + ": " + e.Message + " @ " + (donde ?? "?");
        }
    }
}
