// API estática para manejar el modo LAN sin interfaz (el laboratorio, por reflexion.llamar):
//   lab.orden("reflexion.llamar", ref="tipo:EscapistsLAN.Juego.ApiLan", metodo="Unirse", args=["127.0.0.1"])
// Cada orden devuelve Estado(): un JSON con la vista, el modo LAN, los parches, el servidor y la red.
// Solo para depurar y medir; la interfaz del jugador usa el ModeloLan directamente.
using System;
using System.Collections.Generic;
using EscapistsLAN.Logica;
using ServidorLan;

namespace EscapistsLAN.Juego
{
    public static class ApiLan
    {
        private static PluginLan P
        {
            get
            {
                if (PluginLan.Instancia == null) throw new InvalidOperationException("EscapistsLAN no está cargado");
                return PluginLan.Instancia;
            }
        }

        public static string Crear() { P.Modelo.Crear(); return Estado(); }

        /// <summary>Cierra la partida LAN sin pedir confirmación.</summary>
        public static string Cerrar() { P.Modelo.CerrarPartida(true); return Estado(); }

        public static string Unirse(string direccion) { P.Modelo.Unirse(direccion); return Estado(); }

        public static string UnirseUltima() { P.Modelo.UnirseUltima(); return Estado(); }

        public static string Cancelar() { P.Modelo.Cancelar(); return Estado(); }

        public static string Elegir(string sala) { P.Modelo.Elegir(sala); return Estado(); }

        public static string CambiarNombre(string nombre) { P.Modelo.CambiarNombre(nombre); return Estado(); }

        public static string CambiarPuerto(int puerto) { P.Modelo.CambiarPuerto(puerto); return Estado(); }

        public static string Copiar(string direccion) { P.Modelo.CopiarDireccion(direccion); return Estado(); }

        /// <summary>Lo mismo que pulsar un botón: el nombre de TipoAccion («Crear», «CerrarPartida», «VolverAEntrar»…).</summary>
        public static string Ejecutar(string accion)
        {
            P.Modelo.Ejecutar((TipoAccion)Enum.Parse(typeof(TipoAccion), accion, true));
            return Estado();
        }

        /// <summary>false = no pasar sola a en línea la prisión local del anfitrión (para medir PAUSA → MODO → PRIVADA a mano).</summary>
        public static string SubidaAutomatica(bool activa)
        {
            P.Modelo.SubidaAutomatica = activa;
            return Estado();
        }

        /// <summary>
        /// SOLO PARA MEDIR (anfitrión): red simulada en el servidor, hacia los invitados: retardo por trama y probabilidad de
        /// un parón de 300 ms (como un reenvío de TCP). (0, 0) la apaga. El simulador de Photon no actúa sobre TCP.
        /// </summary>
        public static string SimularRed(int retardoMs, double perdida)
        {
            P.Servidor.SimularRed(retardoMs, perdida);
            return Estado();
        }

        /// <summary>
        /// Solo laboratorio (lan.py caso=rechazado): el servidor encendido rechaza lo que llega por esa dirección local
        /// (p. ej. «127.0.0.2»), salvo lo permitido a mano, como haría con un amigo que llega por un camino que no reconoce;
        /// el propio anfitrión sigue entrando por 127.0.0.1. Vacío lo apaga; cada Crear arranca sin él.
        /// </summary>
        public static string RechazarLlegadasPor(string local)
        {
            if (!P.Servidor.RechazarLlegadasPor(local)) throw new InvalidOperationException("el servidor no está encendido: primero Crear");
            return Estado();
        }

        /// <summary>Solo laboratorio: quita una dirección de las permitidas a mano (en la configuración y en el servidor encendido).</summary>
        public static string OlvidarPermitida(string ip)
        {
            P.Configuracion.Olvidar(ip);
            P.Servidor.FijarPermitidas(P.Configuracion.Permitidas());
            return Estado();
        }

        public static string RegistroDetallado(bool activo)
        {
            P.Configuracion.RegistroDetallado = activo;
            P.Servidor.RegistroProtocolo = activo;
            return Estado();
        }

        public static string Estado()
        {
            PluginLan p = P;
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["vista"] = Json.DeVista(p.Modelo.Vista);
            d["lan"] = new Dictionary<string, object>
            {
                { "activo", EstadoLan.Activo }, { "destino", EstadoLan.Ip + ":" + EstadoLan.Puerto }, { "nombre", EstadoLan.Nombre },
                { "id", EstadoLan.Id }, { "servidor_photon", JuegoReal.ServidorActual() }, { "ultimo_error_visto", Parches.UltimoErrorVisto },
                { "subida_automatica", p.Modelo.SubidaAutomatica }, { "ultima_subida", JuegoReal.UltimaSubida },
                { "estado_por_defecto", EstadoPorDefecto() },
            };
            d["parches"] = new Dictionary<string, object>
            {
                { "puestos", Parches.Puestos }, { "fallidos", Parches.Fallidos }, { "veces", new Dictionary<string, int>(EstadoLan.Veces) },
            };
            EstadoServidor e = p.Servidor.Estado();
            if (e != null)
            {
                List<object> salas = new List<object>();
                foreach (EstadoSala s in e.Salas) salas.Add(s.ToString());
                d["servidor"] = new Dictionary<string, object>
                {
                    { "resumen", e.ToString() }, { "salas", salas }, { "conexiones_maestro", e.ConexionesMaestro }, { "conexiones_juego", e.ConexionesJuego },
                    { "eventos", e.EventosReenviados }, { "errores", e.ErroresProtocolo }, { "bytes_in", e.BytesRecibidos }, { "bytes_out", e.BytesEnviados },
                    { "fuera_de_red", e.ConexionesFueraDeRed }, { "consultas", e.ConsultasAtendidas },
                    { "sim_retardo_ms", e.SimulacionRetardoMs }, { "sim_perdida", e.SimulacionPerdida }, { "parones_simulados", e.ParonesSimulados },
                };
            }
            else
            {
                d["servidor"] = null;
            }
            d["registro_servidor"] = p.UltimasDelServidor();
            d["consultas_pedidas"] = p.Consultor.Pedidas;
            d["red_local"] = new Dictionary<string, object> { { "fuente", p.Red.Fuente }, { "fallo", p.Red.UltimoFallo } };
            d["fallos_de_lectura"] = new Dictionary<string, string>(p.JuegoAdaptador.Fallos);
            d["memoria_mono_bytes"] = GC.GetTotalMemory(false);
            return Json.Escribir(d);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string EstadoPorDefecto()
        {
            try { return T17NetManager.m_DefaultConnectionState.ToString(); }
            catch (Exception e) { return "<" + e.GetType().Name + ">"; }
        }

        // ------------------------------------------------------------------ interfaz dentro del juego (para medirla)

        /// <summary>
        /// La interfaz vista desde dentro: si existen la ficha y la pantalla, qué vista está, qué hay seleccionado, la
        /// leyenda, y por cada botón si se puede pulsar y a quién lleva cada dirección (para buscar callejones sin salida).
        /// </summary>
        public static string Interfaz()
        {
            EscapistsLAN.Interfaz.InterfazLan i = P.Interfaz;
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["ficha"] = i.FichaCreada;
            d["pantalla_abierta"] = i.PantallaAbierta;
            d["vista"] = i.Actual.ToString();
            UnityEngine.GameObject sel = EscapistsLAN.Interfaz.Piezas.Seleccionado();
            d["seleccionado"] = sel == null ? null : sel.name;
            d["leyenda"] = i.Pantalla == null ? null : i.Pantalla.m_LegendLocalisationTag;
            List<object> bs = new List<object>();
            foreach (KeyValuePair<string, T17Button> kv in i.Botones)
            {
                if (kv.Value == null) continue;  // destruido con el menú al entrar en la prisión
                UnityEngine.UI.Navigation n = kv.Value.navigation;
                bs.Add(new Dictionary<string, object>
                {
                    { "id", kv.Key }, { "pulsable", kv.Value.IsInteractable() }, { "activo", kv.Value.gameObject.activeInHierarchy },
                    { "arriba", n.selectOnUp == null ? null : n.selectOnUp.name }, { "abajo", n.selectOnDown == null ? null : n.selectOnDown.name },
                    { "izquierda", n.selectOnLeft == null ? null : n.selectOnLeft.name }, { "derecha", n.selectOnRight == null ? null : n.selectOnRight.name },
                });
            }
            d["botones"] = bs;
            d["campo_direccion"] = i.CampoDireccion.Texto;
            d["campo_nombre"] = i.CampoNombre.Texto;
            d["dialogo_abierto"] = T17DialogBoxManager.HasAnyOpenDialogs();
            d["dialogo_clave"] = i.DialogoClave;
            d["dialogo_esperando"] = i.DialogoEsperando;
            d["pausa_ficha"] = P.Pausa != null && P.Pausa.FichaPuesta;
            if (i.Ficha != null)
            {
                UnityEngine.UI.Navigation n = i.Ficha.navigation;
                d["ficha_nav"] = new Dictionary<string, object>
                {
                    { "arriba", n.selectOnUp == null ? null : n.selectOnUp.name }, { "abajo", n.selectOnDown == null ? null : n.selectOnDown.name },
                    { "izquierda", n.selectOnLeft == null ? null : n.selectOnLeft.name }, { "derecha", n.selectOnRight == null ? null : n.selectOnRight.name },
                };
            }
            return Json.Escribir(d);
        }

        // ------------------------------------------------------------------ diagnóstico de la interfaz (solo laboratorio)

        /// <summary>Pone una dirección en las casillas de «Unirse» (como un reciente o lo pegado), para preparar capturas.</summary>
        public static string Campo(string direccion)
        {
            P.Interfaz.CampoDireccion.Poner(direccion);
            return Interfaz();
        }

        /// <summary>Abre «¿DEJAR ENTRAR A …?» como si se pulsara la fila del rechazado (para medirla).</summary>
        public static string PedirDejarEntrar(string ip)
        {
            P.Modelo.PedirDejarEntrar(ip);
            return Estado();
        }

        /// <summary>
        /// Selecciona un control activo por su nombre en el sistema de eventos DEL JUGADOR (el que mueven el teclado y el
        /// mando). En la prisión no es `EventSystem.current` («EventSystem_DontRemove», el que usa la sonda ui_pulsar):
        /// MEDIDO 27-nov, las flechas mueven el del jugador y el selector de MODO guarda y devuelve la selección de este.
        /// </summary>
        public static string Seleccionar(string nombre)
        {
            UnityEngine.UI.Selectable s = BuscarControl(nombre);
            if (s == null) throw new ArgumentException("no hay ningún control activo llamado '" + nombre + "'");
            EscapistsLAN.Interfaz.Piezas.SeleccionarSiempre(s.gameObject);
            return Interfaz();
        }

        /// <summary>Como pulsar A / Intro sobre ese control, con el sistema de eventos del jugador.</summary>
        public static string Pulsar(string nombre)
        {
            UnityEngine.UI.Selectable s = BuscarControl(nombre);
            if (s == null) throw new ArgumentException("no hay ningún control activo llamado '" + nombre + "'");
            EscapistsLAN.Interfaz.Piezas.SeleccionarSiempre(s.gameObject);
            UnityEngine.EventSystems.EventSystem es = T17EventSystemsManager.Instance.GetEventSystemForGamer(Gamer.GetPrimaryGamer());
            // Los guiones pulsan por aquí más deprisa que una persona: no son el rebote de una pulsación (Piezas.Rebote).
            EscapistsLAN.Interfaz.Piezas.PulsandoDesdeElLaboratorio = true;
            try
            {
                UnityEngine.EventSystems.ExecuteEvents.Execute(s.gameObject, new UnityEngine.EventSystems.BaseEventData(es), UnityEngine.EventSystems.ExecuteEvents.submitHandler);
            }
            finally
            {
                EscapistsLAN.Interfaz.Piezas.PulsandoDesdeElLaboratorio = false;
            }
            return Interfaz();
        }

        private static T17DialogBox dialogoDePrueba;

        /// <summary>
        /// Solo laboratorio: el diálogo del juego con 1-3 botones (Confirm, Decline, Cancel) y los textos de «NO SE PUDO
        /// ENCENDER», para ver si reparte tres (hallazgo C3). Devuelve el rectángulo de cada botón.
        /// </summary>
        public static string DialogoDePrueba(int botones)
        {
            CerrarDialogoDePrueba();
            T17DialogBox caja = T17DialogBoxManager.GetDialog(true);
            caja.Initialize(true, botones >= 2, botones >= 3, Textos.NoSePudoTitulo, "Otro programa está usando el puerto 5055. Ciérralo y prueba otra vez.",
                            EscapistsLAN.Interfaz.Localizacion.Boton("ProbarOtraVez", Textos.BotonProbarOtraVez),
                            EscapistsLAN.Interfaz.Localizacion.Boton("UsarOtroPuerto", Textos.BotonOtroPuerto),
                            EscapistsLAN.Interfaz.Localizacion.Boton("Cancelar", Textos.BotonCancelar),
                            T17DialogBox.Symbols.Error, false, false);
            caja.Show();
            dialogoDePrueba = caja;
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["confirm"] = Rect(caja.m_ConfirmButton == null ? null : caja.m_ConfirmButton.transform);
            d["decline"] = Rect(caja.m_DeclineButton == null ? null : caja.m_DeclineButton.transform);
            d["cancel"] = Rect(caja.m_CancelButton == null ? null : caja.m_CancelButton.transform);
            d["padre"] = caja.m_ConfirmButton == null || caja.m_ConfirmButton.transform.parent == null ? null : caja.m_ConfirmButton.transform.parent.name
                         + " " + string.Join(",", Array.ConvertAll(caja.m_ConfirmButton.transform.parent.GetComponents<UnityEngine.Component>(), c => c.GetType().Name));
            return Json.Escribir(d);
        }

        public static string CerrarDialogoDePrueba()
        {
            if (dialogoDePrueba != null) dialogoDePrueba.Hide();
            dialogoDePrueba = null;
            return "{}";
        }

        private static UnityEngine.UI.Selectable BuscarControl(string nombre)
        {
            foreach (UnityEngine.UI.Selectable s in UnityEngine.UI.Selectable.allSelectables)
                if (s != null && s.name == nombre && s.gameObject.activeInHierarchy) return s;
            return null;
        }

        /// <summary>
        /// Piezas de la pausa abierta para medirlas (fase 3): rectángulos en píxeles de la lista de amigos (SIN sus hijos:
        /// llevan nombres de Steam), del botón MODO y su texto, y de las opciones del selector de modo con su texto.
        /// </summary>
        public static string PausaPiezas()
        {
            PauseMenu p = UnityEngine.Object.FindObjectOfType<PauseMenu>();
            Dictionary<string, object> d = new Dictionary<string, object>();
            if (p == null) return Json.Escribir(d);
            d["activa"] = p.isActiveAndEnabled;
            d["amigos"] = Rect(p.m_FriendsCarousel == null ? null : p.m_FriendsCarousel.transform);
            d["amigos_padre"] = p.m_FriendsCarousel == null || p.m_FriendsCarousel.transform.parent == null ? null : p.m_FriendsCarousel.transform.parent.name;
            d["modo"] = Rect(p.m_SessionModeButton == null ? null : p.m_SessionModeButton.transform);
            d["modo_texto"] = p.m_PlaymodeText == null ? null : p.m_PlaymodeText.text;
            d["modo_hijos"] = Hijos(p.m_SessionModeButton == null ? null : p.m_SessionModeButton.transform);
            d["ficha"] = P.Pausa == null ? null : Rect(P.Pausa.FichaRt);
            List<object> items = new List<object>();
            if (p.m_PlayModeContextMenu != null && p.m_PlayModeContextMenu.m_Items != null)
            {
                d["selector"] = Rect(p.m_PlayModeContextMenu.transform);
                d["selector_abierto"] = p.m_PlayModeContextMenu.isContextMenuOpen;
                foreach (T17Button b in p.m_PlayModeContextMenu.m_Items) items.Add(new Dictionary<string, object> { { "rect", Rect(b == null ? null : b.transform) }, { "hijos", Hijos(b == null ? null : b.transform) } });
            }
            d["opciones"] = items;
            // Grafo de navegación de lo que se puede seleccionar en la pausa (para buscar callejones): botones del juego,
            // los de la ficha LAN y las opciones del selector. «x» tras un nombre = destino apagado (no se llega).
            List<T17Button> nav = new List<T17Button> { p.m_ResumeButton, p.m_SettingsButton, p.m_QuitButton, p.m_SessionModeButton };
            if (P.Pausa != null) nav.AddRange(P.Pausa.BotonesFicha);
            if (p.m_PlayModeContextMenu != null && p.m_PlayModeContextMenu.m_Items != null) nav.AddRange(p.m_PlayModeContextMenu.m_Items);
            List<object> grafo = new List<object>();
            foreach (T17Button b in nav)
            {
                if (b == null) continue;
                UnityEngine.UI.Navigation n = b.navigation;
                grafo.Add(new Dictionary<string, object>
                {
                    { "id", b.name }, { "pulsable", b.IsInteractable() }, { "activo", b.gameObject.activeInHierarchy }, { "modo", n.mode.ToString() },
                    { "arriba", Destino(n.selectOnUp) }, { "abajo", Destino(n.selectOnDown) }, { "izquierda", Destino(n.selectOnLeft) }, { "derecha", Destino(n.selectOnRight) },
                });
            }
            d["navegacion"] = grafo;
            return Json.Escribir(d);
        }

        private static string Destino(UnityEngine.UI.Selectable s)
        {
            return s == null ? null : s.name + (s.gameObject.activeInHierarchy ? "" : " x");
        }

        private static string Rect(UnityEngine.Transform t)
        {
            UnityEngine.RectTransform rt = t as UnityEngine.RectTransform;
            if (rt == null) return null;
            UnityEngine.Vector3[] w = new UnityEngine.Vector3[4];
            rt.GetWorldCorners(w);
            UnityEngine.Canvas c = rt.GetComponentInParent<UnityEngine.Canvas>();
            UnityEngine.Camera cam = c == null || c.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
            UnityEngine.Vector2 a = UnityEngine.RectTransformUtility.WorldToScreenPoint(cam, w[1]), b = UnityEngine.RectTransformUtility.WorldToScreenPoint(cam, w[3]);
            return t.name + " px=" + (int)a.x + "," + (int)(UnityEngine.Screen.height - a.y) + " " + (int)(b.x - a.x) + "x" + (int)(a.y - b.y)
                   + " ref=" + rt.rect.width + "x" + rt.rect.height + " activo=" + t.gameObject.activeInHierarchy;
        }

        /// <summary>Hijos directos con su rectángulo y su texto si lo tienen (solo de piezas sin datos personales).</summary>
        private static List<object> Hijos(UnityEngine.Transform t)
        {
            List<object> l = new List<object>();
            if (t == null) return l;
            for (int i = 0; i < t.childCount; i++)
            {
                UnityEngine.Transform h = t.GetChild(i);
                UnityEngine.UI.Text tx = h.GetComponent<UnityEngine.UI.Text>();
                l.Add(Rect(h) + (tx == null ? "" : " texto=«" + tx.text + "» tam=" + tx.fontSize));
            }
            return l;
        }

        public static string Mapas() { return Json.Escribir(EscapistsLAN.Interfaz.Diagnostico.Mapas()); }

        public static string Fuentes() { return Json.Escribir(EscapistsLAN.Interfaz.Diagnostico.Fuentes()); }

        public static string Sprites(string filtro) { return Json.Escribir(EscapistsLAN.Interfaz.Diagnostico.Sprites(filtro)); }

        public static string VolcarSprite(string nombre) { return EscapistsLAN.Interfaz.Diagnostico.VolcarSprite(nombre); }

        public static string RectSprite(string nombre) { return EscapistsLAN.Interfaz.Diagnostico.RectSprite(nombre); }

        public static string VolcarTextura(string nombreSprite) { return EscapistsLAN.Interfaz.Diagnostico.VolcarTextura(nombreSprite); }

        /// <summary>Interfaces de red tal como las da el Mono del juego (para medir RedLocalReal).</summary>
        public static string Interfaces()
        {
            List<object> l = new List<object>();
            foreach (InterfazLocal i in PluginLan.Instancia.Red.Interfaces())
                l.Add(new Dictionary<string, object> { { "nombre", i.Nombre }, { "descripcion", i.Descripcion }, { "tipo", i.Tipo }, { "ip", i.Ip }, { "activa", i.Activa } });
            return Json.Escribir(l);
        }
    }
}
