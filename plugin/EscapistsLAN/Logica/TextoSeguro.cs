// Un solo limpiador para el texto que llega de fuera y que el juego puede pintar en sus diálogos (T17DialogBox): el nombre
// del anfitrión de la consulta LAN, el de la sala (propiedad C5) y los nombres de los jugadores (C2 de la revisión de las
// fases 2 y 3, 28-nov). Ese texto va con bLocalize=false a T17Text.CheckMarkup, que ENCIENDE el texto enriquecido de
// Unity si lleva «<» (T17Text.cs:488-490) y lee marcas de icono que empiezan por «[» ([IN=…], [TICON=…],
// Localization.cs:131-133). Lo que pinta el mod con sus propios Text ya va sin texto enriquecido (Piezas.Texto).
// El nombre propio (Nombres.Limpiar) pasa por aquí también, además sin comas.
using System.Globalization;
using System.Text;

namespace EscapistsLAN.Logica
{
    public static class TextoSeguro
    {
        /// <summary>El juego corta los nombres a 16 caracteres (Gamer.m_GamerName): lo de fuera no pasa de ahí.</summary>
        public const int Maximo = 16;

        /// <summary>
        /// Sin «&lt;», «&gt;», «[» ni «]», sin caracteres de control ni saltos de línea (tampoco U+2028/U+2029), sin caracteres de
        /// formato (cambios de sentido, anchos cero), sin U+FFFD ni medios pares sueltos, con los blancos seguidos en uno solo y
        /// 16 como mucho, sin partir un carácter de dos mitades. Lo quitado separa como un espacio («Ana&lt;3» → «Ana 3»).
        /// null si no queda nada. Recorre el texto una sola vez: uno de varios MB no cuesta más que leerlo.
        /// </summary>
        public static string Limpiar(string texto)
        {
            return Limpiar(texto, false);
        }

        /// <param name="sinComas">También las comas: el nombre propio viaja en un texto separado por comas (NetUserManager.GamerRoomProperty).</param>
        internal static string Limpiar(string texto, bool sinComas)
        {
            return Limpiar(texto, sinComas, Maximo);
        }

        private static string Limpiar(string texto, bool sinComas, int maximo)
        {
            if (texto == null) return null;
            StringBuilder sb = new StringBuilder(maximo);
            bool hueco = false;
            for (int i = 0; i < texto.Length; i++)
            {
                char c = texto[i];
                int largo = 1;
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= texto.Length || !char.IsLowSurrogate(texto[i + 1])) continue; // medio par suelto
                    largo = 2;
                }
                else if (char.IsLowSurrogate(c) || c == (char)0xFFFD || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format)
                {
                    continue;
                }
                else if (Separa(c, sinComas))
                {
                    if (sb.Length > 0) hueco = true;
                    continue;
                }
                int falta = largo + (hueco ? 1 : 0);
                if (sb.Length + falta > maximo) break;
                if (hueco) sb.Append(' ');
                hueco = false;
                sb.Append(c);
                if (largo == 2) sb.Append(texto[++i]);
            }
            return sb.Length == 0 ? null : sb.ToString();
        }

        private static bool Separa(char c, bool sinComas)
        {
            if (c == '<' || c == '>' || c == '[' || c == ']') return true;
            if (sinComas && c == ',') return true;
            // Controles (también \r, \n, \t), espacios de cualquier tipo y los separadores de línea y párrafo.
            return char.IsControl(c) || char.IsWhiteSpace(c);
        }

        private static bool LetraOCifra(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
        }

        /// <summary>
        /// F8: tope de una versión que llega de fuera. Las de verdad: la del juego, 45 caracteres
        /// («Escapists2_Desktop_Crossplay_Final_1.0.666175») y la VersionApp de una sala, 52 (la misma con «_1.81b1»; MEDIDO,
        /// OpcionesServidor.MaximoBytesCadena). Con 32 se cortarían y toda partida sería «otra versión del juego».
        /// </summary>
        public const int MaximoVersion = 64;

        /// <summary>
        /// F8: una versión que manda el otro lado (la del mod, la del juego o la VersionApp de una sala), que acaba en el
        /// diálogo «TENÉIS VERSIONES DISTINTAS…» y en su clave, rehecha en cada fotograma: solo letras y cifras ASCII, «.», «_»
        /// y «-» (lo demás se quita) y MaximoVersion como mucho. null si no queda nada. Recorre el texto una sola vez. Las
        /// propias se pasan por aquí también antes de comparar, para que lo quitado no haga distintas dos iguales.
        /// </summary>
        public static string Version(string texto)
        {
            if (texto == null) return null;
            StringBuilder sb = new StringBuilder(MaximoVersion);
            for (int i = 0; i < texto.Length && sb.Length < MaximoVersion; i++)
            {
                char c = texto[i];
                if (LetraOCifra(c) || c == '.' || c == '_' || c == '-') sb.Append(c);
            }
            return sb.Length == 0 ? null : sb.ToString();
        }

        /// <summary>Prisiones del editor: largo máximo de su título libre tal como se enseña.</summary>
        public const int MaximoTituloPrision = 32;

        /// <summary>
        /// El título libre de una prisión del editor («Prisiones personalizadas» ponen su título en la propiedad «12» de la
        /// sala, no una clave): limpio como un nombre (sin «&lt; &gt; [ ]», controles ni saltos de línea) y 32 como mucho. NUNCA pasa
        /// por la tabla de textos del juego (eso es lo que F9 protege). null si no queda nada.
        /// </summary>
        public static string TituloDePrision(string texto)
        {
            return Limpiar(texto, false, MaximoTituloPrision);
        }

        /// <summary>F9: largo máximo de una clave de prisión que llega de fuera (de todas las claves del juego, la más larga tiene 59).</summary>
        public const int MaximoClavePrision = 64;

        /// <summary>F9: con qué empiezan las claves de nombre de prisión del juego.</summary>
        public const string PrefijoClavePrision = "Text.Prison.";

        /// <summary>
        /// F9: ¿tiene la forma de la clave del nombre de una prisión del juego? «Text.Prison.» y detrás letras y cifras ASCII,
        /// «_» o «.», MaximoClavePrision como mucho. Solo esas llegan a la tabla de textos del juego (Localization.Get), que
        /// guarda para siempre cada clave que no conoce (Localization.cs:433-441, listas estáticas). MEDIDO en resources.assets
        /// del juego (28-nov): 4 283 claves, la más larga de 59 caracteres; las 31 de prisiones son «Text.Prison.<nombre>»
        /// (p. ej. «Text.Prison.Centre_Perks», la que guarda CenterPerks_FrontendLevelData como m_NameLocalizationKey, que es
        /// lo que el juego pone en la propiedad «12» de la sala, NetCreateRoomHelper.cs:102). Una prisión del editor pone ahí
        /// su título libre: no es una clave, no se traduciría, y se enseña sin nombre de prisión.
        /// </summary>
        public static bool EsClaveDePrision(string clave)
        {
            if (clave == null || clave.Length <= PrefijoClavePrision.Length || clave.Length > MaximoClavePrision) return false;
            if (string.CompareOrdinal(clave, 0, PrefijoClavePrision, 0, PrefijoClavePrision.Length) != 0) return false;
            for (int i = PrefijoClavePrision.Length; i < clave.Length; i++)
            {
                char c = clave[i];
                if (!LetraOCifra(c) && c != '_' && c != '.') return false;
            }
            return true;
        }
    }
}
