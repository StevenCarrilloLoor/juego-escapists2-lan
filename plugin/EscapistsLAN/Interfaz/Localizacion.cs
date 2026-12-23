// Claves propias en la tabla de localización del juego (Localization.m_StringTable, privada: Localization.cs:107). Así
// los textos que el juego pinta por clave (cabecera de la ficha, título de la pantalla, barra de ayudas con iconos
// [IN=…], botones de sus diálogos) funcionan igual que los suyos. Una fila por clave con las 10 columnas de idioma
// (GameSupportedLanguages, Unset..Korean) rellenas con el mismo texto: el mod está en español. La tabla solo se recarga
// con LoadDictionarys(true), que el juego no llama; aun así se comprueba antes de usar cada clave.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace EscapistsLAN.Interfaz
{
    public static class Localizacion
    {
        public const string Ficha = "LAN.Ficha";
        public const string Titulo = "LAN.Titulo";
        public const string AyudasInicio = "LAN.Ayudas.Inicio";
        public const string AyudasAnfitrion = "LAN.Ayudas.Anfitrion";
        private const int Idiomas = 10;

        private static FieldInfo campoTabla;

        private static Dictionary<string, string[]> Tabla()
        {
            if (campoTabla == null)
                campoTabla = typeof(Localization).GetField("m_StringTable", BindingFlags.NonPublic | BindingFlags.Static);
            return campoTabla == null ? null : campoTabla.GetValue(null) as Dictionary<string, string[]>;
        }

        /// <summary>Pone (o cambia) la clave. false si la tabla no está.</summary>
        public static bool Poner(string clave, string texto)
        {
            Dictionary<string, string[]> t = Tabla();
            if (t == null) return false;
            string[] fila;
            if (t.TryGetValue(clave, out fila) && fila != null && fila.Length > 4 && fila[4] == texto) return true;
            fila = new string[Idiomas];
            for (int i = 0; i < Idiomas; i++) fila[i] = texto;
            t[clave] = fila;
            return true;
        }

        /// <summary>Clave de un botón de diálogo con texto propio («LAN.Boton.ProbarOtraVez»).</summary>
        public static string Boton(string id, string texto)
        {
            string clave = "LAN.Boton." + id;
            Poner(clave, texto.ToUpperInvariant());
            return clave;
        }

        public static void PonerFijas()
        {
            Poner(Ficha, Logica.Textos.FichaMenu);
            Poner(Titulo, Logica.Textos.TituloPantalla);
            Poner(AyudasInicio, Logica.Textos.AyudasInicio);
            Poner(AyudasAnfitrion, Logica.Textos.AyudasAnfitrion);
            Poner(AyudasPropias, Logica.Textos.AyudasAtrasSeleccionar);
            Poner(Juego.EstadoLan.ClaveChatLan, Logica.Textos.ChatPartidaLan);
            Poner(Modo, Logica.Textos.ModoLan);
            Poner(ModoTexto, Logica.Textos.ModoLanTexto);
        }

        public const string ModoTexto = "LAN.Modo.Texto";

        /// <summary>Lo que dice el botón MODO de la pausa con la partida LAN («LAN»).</summary>
        public const string Modo = "LAN.Modo";

        /// <summary>«[ESC] ATRÁS [BIR] SELECCIONAR» propio, por si no se encuentra la clave del juego.</summary>
        public const string AyudasPropias = "LAN.Ayudas.AtrasSeleccionar";
        private static string leyendaDelJuego;

        /// <summary>
        /// La barra de ayudas como la del juego en JUGAR y en la pausa: primero volver y después seleccionar, con sus
        /// palabras y SU clave de localización (sale bien en todos los idiomas; revisión visual F12). Se busca entre los
        /// menús del frontal la que tenga exactamente [IN=UI_Cancel] y después [IN=UI_Submit] (la de JUGAR antes que otras);
        /// si no hay, la propia con el mismo texto en español.
        /// </summary>
        public static string LeyendaAtrasSeleccionar()
        {
            if (leyendaDelJuego != null) return leyendaDelJuego;
            FrontEndFlow f = FrontEndFlow.Instance;
            if (f == null) return AyudasPropias;
            string encontrada = null;
            foreach (BaseMenuBehaviour m in f.GetComponentsInChildren<BaseMenuBehaviour>(true))
            {
                string clave = m == null ? null : m.m_LegendLocalisationTag;
                if (string.IsNullOrEmpty(clave) || clave.StartsWith("LAN.", StringComparison.Ordinal)) continue;
                string texto;
                if (!Localization.Get(clave, out texto) || texto == null) continue;
                int c = texto.IndexOf("[IN=UI_Cancel]", StringComparison.Ordinal), s = texto.IndexOf("[IN=UI_Submit]", StringComparison.Ordinal);
                if (c < 0 || s < c || Contar(texto, "[IN=") != 2) continue;
                if (encontrada == null || m.GetType().Name.IndexOf("Campaign", StringComparison.Ordinal) >= 0) encontrada = clave;
            }
            leyendaDelJuego = encontrada ?? AyudasPropias;
            return leyendaDelJuego;
        }

        private static int Contar(string s, string trozo)
        {
            int n = 0;
            for (int i = s.IndexOf(trozo, StringComparison.Ordinal); i >= 0; i = s.IndexOf(trozo, i + trozo.Length, StringComparison.Ordinal)) n++;
            return n;
        }
    }
}
