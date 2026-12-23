// Panel de DEPURACIÓN (IMGUI), apagado por defecto: la interfaz del jugador es plugin\EscapistsLAN\Interfaz. Solo lee
// ModeloLan.Vista y manda órdenes; no guarda estado propio salvo lo que se está escribiendo. Teclas (solo con él visible):
//   F9 enseñar/ocultar · F7 crear partida · Mayús+F7 cerrar partida · F8 unirse a la última dirección · Mayús+F8 cancelar
// No pinta los avisos de entrada y salida: el juego ya los dice en su chat (MEDIDO por el coordinador, 27-nov).
using System;
using EscapistsLAN.Logica;
using UnityEngine;

namespace EscapistsLAN.Juego
{
    public sealed class PanelProvisional
    {
        private readonly PluginLan p;
        private bool visible;
        private string direccion;
        private string nombre;
        private Rect zona;
        private GUIStyle estiloTitulo, estiloTexto, estiloCausa;
        private int altoEstilos;

        public PanelProvisional(PluginLan plugin)
        {
            p = plugin;
        }

        private static bool Mayus()
        {
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        /// <summary>
        /// Herramienta de DEPURACIÓN desde que existe la interfaz dentro del juego: apagada al arrancar; F9 la enseña y solo
        /// entonces F7/F8 hacen algo (que un F7 sin querer no encienda una partida).
        /// </summary>
        public void Teclas()
        {
            if (Input.GetKeyDown(KeyCode.F9)) visible = !visible;
            if (!visible) return;
            if (Input.GetKeyDown(KeyCode.F7))
            {
                if (Mayus()) p.Modelo.Ejecutar(TipoAccion.CerrarPartida);
                else p.Modelo.Crear();
            }
            if (Input.GetKeyDown(KeyCode.F8))
            {
                if (Mayus()) p.Modelo.Cancelar();
                else p.Modelo.UnirseUltima();
            }
        }

        private void Estilos()
        {
            int alto = Screen.height;
            if (estiloTitulo != null && alto == altoEstilos) return;
            altoEstilos = alto;
            int base_ = Math.Max(12, alto / 45);
            estiloTitulo = new GUIStyle(GUI.skin.label);
            estiloTitulo.fontSize = base_ + 4;
            estiloTitulo.fontStyle = FontStyle.Bold;
            estiloTitulo.wordWrap = true;
            estiloTexto = new GUIStyle(GUI.skin.label);
            estiloTexto.fontSize = base_;
            estiloTexto.wordWrap = true;
            estiloCausa = new GUIStyle(estiloTexto);
            estiloCausa.fontStyle = FontStyle.Italic;
        }

        public void Dibujar()
        {
            VistaLan v = p.Modelo.Vista;
            if (v == null) return;
            if (!visible) return; // depuración: solo con F9 (antes salía solo con cualquier estado)
            Estilos();
            if (direccion == null) direccion = v.UltimaDireccion ?? "";
            if (nombre == null) nombre = v.Nombre ?? "";
            float ancho = Mathf.Min(Screen.width * 0.42f, 560f);
            zona = new Rect(Screen.width - ancho - 12, 12, ancho, Screen.height * 0.8f);
            GUILayout.BeginArea(zona, GUI.skin.box);
            GUILayout.Label("EscapistsLAN " + v.VersionMod + (v.ModoLanActivo ? " · MODO LAN" : "") + "   (F7 crear · F8 unirse · F9 ocultar)", estiloTexto);
            if (!string.IsNullOrEmpty(v.Titulo)) GUILayout.Label(v.Titulo, estiloTitulo);
            if (!string.IsNullOrEmpty(v.Texto)) GUILayout.Label(v.Texto, estiloTexto);
            if (!string.IsNullOrEmpty(v.Causa) && v.Causa != v.Texto) GUILayout.Label(v.Causa, estiloCausa);
            if (v.Rol == RolLan.Anfitrion && v.Anfitrion == EstadoAnfitrion.Encendida)
            {
                if (v.Direcciones.Count > 0) GUILayout.Label(v.Direcciones[0].Texto, estiloTitulo);
                for (int i = 1; i < v.Direcciones.Count; i++) GUILayout.Label(v.Direcciones[i].Texto + " — " + v.Direcciones[i].Explicacion, estiloTexto);
                if (!string.IsNullOrEmpty(v.PasoTitulo)) GUILayout.Label(v.PasoTitulo, estiloTitulo);
                if (!string.IsNullOrEmpty(v.PasoTexto)) GUILayout.Label(v.PasoTexto, estiloTexto);
                if (GUILayout.Button("Copiar dirección")) p.Modelo.CopiarDireccion(null);
            }
            if (v.Jugadores.Count > 0)
            {
                for (int i = 0; i < v.Maximo; i++)
                {
                    string fila = i < v.Jugadores.Count ? v.Jugadores[i].Nombre + (v.Jugadores[i].EsTu ? " (tú)" : "") + " · " + v.Jugadores[i].EstadoTexto : Textos.Libre;
                    GUILayout.Label(fila, estiloTexto);
                }
            }
            foreach (SalaVista s in v.SalasParaElegir)
            {
                if (GUILayout.Button((s.Prision ?? s.Nombre) + " · " + s.Jugadores + " de " + s.Maximo)) p.Modelo.Elegir(s.Nombre);
            }
            GUILayout.BeginHorizontal();
            foreach (AccionVista a in v.Acciones)
            {
                if (GUILayout.Button(a.Texto)) p.Modelo.Ejecutar(a.Accion);
            }
            GUILayout.EndHorizontal();
            if (v.Rol != RolLan.Anfitrion && v.Invitado != EstadoInvitado.Entrando && v.Invitado != EstadoInvitado.Dentro)
            {
                GUILayout.Label("Dirección del anfitrión", estiloTexto);
                GUILayout.BeginHorizontal();
                direccion = GUILayout.TextField(direccion ?? "", 21);
                if (GUILayout.Button(Textos.BotonUnirse)) p.Modelo.Unirse(direccion);
                GUILayout.EndHorizontal();
                foreach (Reciente r in v.Recientes)
                {
                    if (GUILayout.Button(r.Direccion + (r.NombreAnfitrion != null ? " · " + r.NombreAnfitrion : "") + (r.Prision != null ? " · " + r.Prision : "")))
                    {
                        direccion = r.Direccion;
                        p.Modelo.Unirse(r.Direccion);
                    }
                }
                if (v.Recientes.Count == 0) GUILayout.Label(Textos.RecientesVacio, estiloTexto);
            }
            GUILayout.Label("Tu nombre en la partida" + (v.NombreDeSteam ? " (el de Steam)" : ""), estiloTexto);
            GUILayout.BeginHorizontal();
            nombre = GUILayout.TextField(nombre ?? "", Nombres.Maximo);
            if (GUILayout.Button("Guardar")) p.Modelo.CambiarNombre(nombre);
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(v.Mensaje)) GUILayout.Label(v.Mensaje, estiloCausa);
            GUILayout.EndArea();
        }
    }
}
