// Parches de Harmony del modo LAN (SPEC-PLUGIN.md §2, ARQUITECTURA.md D6-D7). TODOS miran EstadoLan.Activo antes de
// actuar: con el modo LAN apagado dejan pasar al original sin tocar nada (el juego queda como sin el mod). Salvo los dos
// del segundo Esc (Pre_PausaSinSegundoEsc, Pre_SinPausaTrasEsc), que miran EstadoLan.EscRecienUsado: sin un Esc en una
// caja LAN hace menos de medio segundo, también dejan pasar al original.
// Cada parche se aplica por separado y apunta si falló: una actualización del juego rompe ese parche, no el plugin.
// Regla (segunda revisión, P3; la comprueba P32 leyendo la DLL): un Pre_/Post_ no nombra NADA del juego en su cuerpo,
// solo la guarda y, dentro de un try, una llamada a un auxiliar [NoInlining]. Mono compila el cuerpo del parche en su
// primera llamada: si nombrara un miembro que una actualización quitó, lanzaría antes de la guarda, también con el modo
// LAN apagado. Y ningún campo de esta clase es de un tipo del juego: sin ese tipo, no cargaría la clase entera.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using ExitGames.Client.Photon;
using HarmonyLib;

namespace EscapistsLAN.Juego
{
    /// <summary>Lo que comparten los parches y el adaptador. Solo se escribe desde el hilo principal.</summary>
    public static class EstadoLan
    {
        /// <summary>AppId que se manda a nuestro servidor (que no lo mira): el real nunca sale del PC en modo LAN.</summary>
        public const string AppIdFicticio = "escapistslan-sin-nube";

        public static volatile bool Activo;
        public static string Ip;
        public static int Puerto;
        public static string Nombre;
        public static string Id;

        /// <summary>Id del jugador local con ese mando: el primario lleva Id; los demás, Id + «-n» (no se confunden entre sí).</summary>
        public static string IdPara(int mando)
        {
            return mando <= 0 ? Id : Id + "-" + mando.ToString(CultureInfo.InvariantCulture);
        }

        // Contadores para el diagnóstico (ApiLan.Estado).
        public static readonly Dictionary<string, int> Veces = new Dictionary<string, int>();

        /// <summary>
        /// LOCAL elegido en el selector de MODO de la pausa con la partida LAN del anfitrión encendida: la cierra el modelo
        /// (con su pregunta si hay gente dentro; DISENO-PANEL.md, «Pausa»). Devuelve si lo hizo; false = que siga el juego.
        /// </summary>
        public static Func<bool> CerrarLanDesdeLaPausa;

        /// <summary>
        /// Esc/B sacó de un diálogo LAN hace menos de medio segundo (InterfazLan.EscRecienUsado). Mientras sea cierto, el
        /// segundo Esc de una doble pulsación no cierra la pausa ni la abre (Pre_PausaSinSegundoEsc, Pre_SinPausaTrasEsc).
        /// </summary>
        public static Func<bool> EscRecienUsado;

        /// <summary>Clave de localización de «La partida es LAN.» (la pone la interfaz en la tabla del juego).</summary>
        public const string ClaveChatLan = "LAN.Chat.PartidaLan";

        public static void Contar(string que)
        {
            int n;
            Veces.TryGetValue(que, out n);
            Veces[que] = n + 1;
        }

        /// <summary>
        /// Con la pausa abierta, el juego escucha `T17NetEncryptionKeys.OnKeysRetrieved` (PauseMenu.cs:152) y, al entrar en
        /// CUALQUIER sesión, aplica el «en línea» que tenga pendiente (OnKeysRetrived → ApplySettingsToCurrentOnlineRoom,
        /// :815-858). Al cerrar la partida LAN desde la pausa (volver a LOCAL) eso dejaba MODO en blanco (MEDIDO 27-nov:
        /// etiqueta «») y contaba una partida cooperativa en línea. VolverALocal lo calla unos segundos.
        /// </summary>
        public static void CallarClavesDeLaPausa(int ms)
        {
            clavesCalladasHasta = Environment.TickCount + ms;
            clavesCalladas = true;
        }

        public static bool ClavesCalladas
        {
            get
            {
                if (!clavesCalladas) return false;
                if (Environment.TickCount - clavesCalladasHasta > 0) clavesCalladas = false;
                return clavesCalladas;
            }
        }

        /// <summary>
        /// Lo elegido en el selector de MODO de la pausa (PauseMenu.OnPlaymodeContextItemClicked). PRIVADA o PÚBLICA (1 o 2)
        /// anulan el silencio: el jugador va a la nube y sus claves tienen que aplicarse (C6 de la revisión del 28-nov; si
        /// no, la sala de la nube se quedaba sin tipo ni contraseña y MODO sin su texto). LOCAL (0) lo deja como está.
        /// </summary>
        public static void AlElegirModo(int indice)
        {
            if (indice == 1 || indice == 2) clavesCalladas = false;
        }

        /// <summary>Enciende el modo LAN (JuegoReal.ActivarLan). Anula el silencio: lo que llegue ya es de la partida nueva (C6).</summary>
        public static void Encender()
        {
            clavesCalladas = false;
            Activo = true;
        }

        private static volatile bool clavesCalladas;
        private static int clavesCalladasHasta;
    }

    public static class Parches
    {
        public static Harmony H;
        public static readonly List<string> Puestos = new List<string>();
        public static readonly List<string> Fallidos = new List<string>();
        private static readonly object cerrojoError = new object();
        private static string ultimoError;
        public static string UltimoErrorVisto;

        public static void Poner(Harmony h)
        {
            H = h;
            Uno(typeof(SteamPlatform), "OnlineCheck", "Pre_Verdadero");
            Uno(typeof(SteamPlatform), "IsReadyForPhoton", "Pre_Verdadero");
            Uno(typeof(SteamPlatform), "OnCB2", "Pre_CallarSteam");
            Uno(typeof(SteamPlatform), "OnCB4", "Pre_CallarSteam");
            Uno(typeof(SteamPlatform), "GetPrimaryUserName", "Pre_Nombre");
            Uno(typeof(SteamPlatform), "GetUserNameByControllerIndex", "Pre_Nombre");
            Uno(typeof(SteamPlatform), "GamerCreatedHandler", "Pre_GamerCreado");
            Uno(typeof(SteamPlatform), "MakePlatformLobby", "Pre_Saltar");
            Uno(typeof(SteamPlatform), "JoinPlatformLobby", "Pre_Saltar");
            Uno(typeof(T17NetConnectAgent), "ConnectToRegion", "Pre_ConectarLan");
            UnoConPostfijo(typeof(T17NetConnectAgent), "Connect", "Pre_SinRegion", "Post_SinRegion");
            Uno(AccessTools.TypeByName("NetworkingPeer"), "ConnectToNameServer", "Pre_SinNube");
            Uno(AccessTools.TypeByName("NetworkingPeer"), "ConnectToRegionMaster", "Pre_SinNube");
            Uno(typeof(SteamMatchmaking), "OnJoinedSession", "Pre_SesionSinSteam");
            Uno(typeof(SteamMatchmaking), "JoinPlatformLobby", "Pre_Saltar");
            Uno(typeof(SteamMatchmaking), "CreatePlatformLobbyForJoinedSession", "Pre_Saltar");
            Uno(typeof(ErrorDialogHandler), "ShowError", "Pre_ApuntarError");
            Uno(typeof(T17NetInvites), "Clear", "Pre_InvitacionLimpia");
            Uno(typeof(ChatFeedManager), "ShowOnlineModeMessage", "Pre_ChatModo");
            Uno(typeof(PauseMenu), "OnPlaymodeContextItemClicked", "Pre_ModoDeLaPausa");
            Uno(typeof(PauseMenu), "OnKeysRetrived", "Pre_ClavesDeLaPausa");
            Uno(typeof(PauseMenu), "Update", "Pre_PausaSinSegundoEsc");
            Uno(typeof(global::Player), "ProcessShowPauseMenu", "Pre_SinPausaTrasEsc");
        }

        private static HarmonyMethod Metodo(string nombre)
        {
            return new HarmonyMethod(typeof(Parches).GetMethod(nombre, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public));
        }

        /// <summary>Parchea todas las sobrecargas declaradas de tipo.metodo con el prefijo dado.</summary>
        private static void Uno(Type t, string metodo, string prefijo)
        {
            UnoConPostfijo(t, metodo, prefijo, null);
        }

        private static void UnoConPostfijo(Type t, string metodo, string prefijo, string postfijo)
        {
            string nombre = (t == null ? "?" : t.Name) + "." + metodo;
            if (t == null)
            {
                Fallidos.Add(nombre + ": no existe el tipo");
                return;
            }
            int n = 0;
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (m.Name != metodo || m.IsAbstract || m.IsGenericMethodDefinition) continue;
                try
                {
                    H.Patch(m, prefix: Metodo(prefijo), postfix: postfijo == null ? null : Metodo(postfijo));
                    n++;
                }
                catch (Exception e)
                {
                    Fallidos.Add(nombre + ": " + e.GetType().Name + ": " + e.Message);
                }
            }
            if (n > 0) Puestos.Add(nombre + (n > 1 ? " (x" + n + ")" : ""));
            else Fallidos.Add(nombre + ": no existe el método");
        }

        // ------------------------------------------------------------------ plataforma (D6)

        /// <summary>OnlineCheck (cubre GetOnlineAccessCode y OnlineAreaEntryCheckRequest, que lo llaman) e IsReadyForPhoton.</summary>
        private static bool Pre_Verdadero(MethodBase __originalMethod, ref bool __result)
        {
            if (!EstadoLan.Activo) return true;
            EstadoLan.Contar(__originalMethod.Name);
            __result = true;
            return false;
        }

        /// <summary>OnCB2/OnCB4: los dos avisos de Steam que expulsan (contraseña, sesión en otro sitio).</summary>
        private static bool Pre_CallarSteam(MethodBase __originalMethod)
        {
            if (!EstadoLan.Activo) return true;
            EstadoLan.Contar(__originalMethod.Name);
            return false;
        }

        /// <summary>
        /// PauseMenu.OnKeysRetrived justo después de volver a LOCAL desde la pausa: no aplica nada (EstadoLan.CallarClavesDeLaPausa).
        /// No mira el modo LAN, que para entonces ya se apagó; el silencio se anula al elegir PRIVADA/PÚBLICA o al volver a
        /// encender el LAN (EstadoLan.AlElegirModo y Encender, C6).
        /// </summary>
        private static bool Pre_ClavesDeLaPausa()
        {
            if (!EstadoLan.ClavesCalladas) return true;
            EstadoLan.Contar("pausa: OnKeysRetrived callado al volver a LOCAL");
            return false;
        }

        private static bool Pre_Saltar(MethodBase __originalMethod)
        {
            if (!EstadoLan.Activo) return true;
            EstadoLan.Contar(__originalMethod.DeclaringType.Name + "." + __originalMethod.Name);
            return false;
        }

        // ------------------------------------------------------------------ identidad (D7; nunca GetUniqueID)

        private static bool Pre_Nombre(MethodBase __originalMethod, ref string __result)
        {
            if (!EstadoLan.Activo || string.IsNullOrEmpty(EstadoLan.Nombre)) return true;
            EstadoLan.Contar(__originalMethod.Name);
            __result = EstadoLan.Nombre;
            return false;
        }

        private static bool Pre_GamerCreado(Gamer gamer)
        {
            if (!EstadoLan.Activo || string.IsNullOrEmpty(EstadoLan.Id)) return true;
            EstadoLan.Contar("GamerCreatedHandler");
            try
            {
                IdentidadDelNuevo(gamer);
            }
            catch (Exception e)
            {
                EstadoLan.Contar("GamerCreatedHandler excepción: " + e.GetType().Name);
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void IdentidadDelNuevo(object o)
        {
            Gamer gamer = o as Gamer;
            if (gamer != null && gamer.IsLocal())
            {
                gamer.UpdateGamer(gamer.m_iControllerIndex, gamer.m_PhotonID, gamer.m_NetViewID, null, null, false, false, EstadoLan.IdPara(gamer.m_iControllerIndex));
            }
        }

        // ------------------------------------------------------------------ conexión (D2, D5)

        /// <summary>
        /// T17NetConnectAgent.ConnectToRegion (privado): en vez de la nube, TCP + ConnectToMaster a la dirección LAN.
        /// El AppId real no sale: va el ficticio. La versión es la del juego, como en ConnectUsingSettings.
        /// </summary>
        private static bool Pre_ConectarLan()
        {
            if (!EstadoLan.Activo) return true;
            EstadoLan.Contar("ConnectToRegion→LAN");
            try
            {
                ConectarALaLan();
            }
            catch (Exception e)
            {
                EstadoLan.Contar("ConnectToMaster excepción: " + e.GetType().Name);
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ConectarALaLan()
        {
            PhotonNetwork.SwitchToProtocol(ConnectionProtocol.Tcp);
            string version = T17NetConnectAndJoinRoom.Instance != null ? T17NetConnectAndJoinRoom.Instance.AppVersion : Platform.m_MatchmakingString;
            bool ok = PhotonNetwork.ConnectToMaster(EstadoLan.Ip, EstadoLan.Puerto, EstadoLan.AppIdFicticio, version);
            if (!ok) EstadoLan.Contar("ConnectToMaster=false");
        }

        // CloudRegionCode guardado como número: un campo de un tipo del juego impediría cargar la clase si ese tipo cambia.
        private static int regionGuardada;
        private static bool regionCambiada;

        /// <summary>
        /// Durante T17NetConnectAgent.Connect, región «none» (la de la invitación también): con una región guardada distinta de
        /// la del par, Connect desconecta en bucle. Se devuelve el valor guardado al salir (no se toca la opción del jugador).
        /// </summary>
        private static void Pre_SinRegion()
        {
            if (!EstadoLan.Activo) return;
            try
            {
                QuitarRegion();
            }
            catch (Exception e)
            {
                EstadoLan.Contar("región excepción: " + e.GetType().Name);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void QuitarRegion()
        {
            T17NetInvites.Region = CloudRegionCode.none;
            if (NetConnectAndJoinRoom.PhotonRegion != CloudRegionCode.none)
            {
                regionGuardada = (int)NetConnectAndJoinRoom.PhotonRegion;
                regionCambiada = true;
                NetConnectAndJoinRoom.PhotonRegion = CloudRegionCode.none;
            }
        }

        private static void Post_SinRegion()
        {
            if (!regionCambiada) return;
            try
            {
                RestaurarRegion();
            }
            catch (Exception e)
            {
                EstadoLan.Contar("región excepción: " + e.GetType().Name);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void RestaurarRegion()
        {
            if (!regionCambiada) return;
            NetConnectAndJoinRoom.PhotonRegion = (CloudRegionCode)regionGuardada;
            regionCambiada = false;
        }

        /// <summary>NetworkingPeer.ConnectToNameServer / ConnectToRegionMaster: la nube, bloqueada en modo LAN.</summary>
        private static bool Pre_SinNube(MethodBase __originalMethod, ref bool __result)
        {
            if (!EstadoLan.Activo) return true;
            EstadoLan.Contar("nube bloqueada: " + __originalMethod.Name);
            __result = false;
            return false;
        }

        // ------------------------------------------------------------------ lobby de Steam

        /// <summary>
        /// SteamMatchmaking.OnJoinedSession: sin Steamworks, pero el invitado sigue registrándose en CrossplayLobbyManager
        /// (IsGamerForMyPlatform depende de ese registro). El maestro no hace nada: es lo que pasa con Steam sin conexión.
        /// </summary>
        private static bool Pre_SesionSinSteam(SteamMatchmaking __instance, bool isMaster)
        {
            if (!EstadoLan.Activo) return true;
            EstadoLan.Contar("OnJoinedSession(" + (isMaster ? "maestro" : "invitado") + ")");
            if (!isMaster)
            {
                try
                {
                    RegistrarInvitado(__instance);
                }
                catch (Exception e)
                {
                    EstadoLan.Contar("RegisterLobbyMemberRPC excepción: " + e.GetType().Name);
                }
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegistrarInvitado(object partida)
        {
            CrossplayLobbyManager c = Traverse.Create(partida).Field("m_CrossplayLobbyManager").GetValue<CrossplayLobbyManager>();
            if (c != null)
            {
                c.RegisterLobbyMemberRPC();
                EstadoLan.Contar("RegisterLobbyMemberRPC");
            }
        }

        // ------------------------------------------------------------------ chat y pausa (fase 3: LAN como cuarto modo)

        /// <summary>
        /// ChatFeedManager.ShowOnlineModeMessage: en una sala privada con el modo LAN encendido (la partida LAN), el chat dice
        /// «La partida es LAN.» en vez de «La partida es privada.» (lámina EnPartida.dc.html). Lo demás, como el juego.
        /// </summary>
        private static bool Pre_ChatModo(ChatFeedManager __instance, T17NetRoomGameView.GameRoomType onlineMode, bool bDisplayToAllPlayers, Gamer target)
        {
            if (!EstadoLan.Activo) return true;
            try
            {
                return !MensajeDeModoLan(__instance, (int)onlineMode, bDisplayToAllPlayers, target);
            }
            catch (Exception e)
            {
                EstadoLan.Contar("chat excepción: " + e.GetType().Name);
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool MensajeDeModoLan(object chat, int modo, bool aTodos, object destino)
        {
            ChatFeedManager c = chat as ChatFeedManager;
            if (c == null || modo != (int)T17NetRoomGameView.GameRoomType.Private) return false;
            if (aTodos) c.SendSystemMessageLocalized_RPC(EstadoLan.ClaveChatLan, ChatFeedManager.MessageTag.System, false);
            else if (destino is Gamer) c.DisplayMessageToUser((Gamer)destino, EstadoLan.ClaveChatLan, ChatFeedManager.MessageTag.System, true);
            else return false;
            EstadoLan.Contar("chat: la partida es LAN");
            return true;
        }

        /// <summary>
        /// PauseMenu.OnPlaymodeContextItemClicked(0) = LOCAL: con la partida LAN del anfitrión, la cierra el modelo. Antes de
        /// la guarda, y también con el modo LAN apagado, avisa a EstadoLan de lo elegido: solo cambia el silencio propio de
        /// OnKeysRetrived (C6), no toca el juego.
        /// </summary>
        private static bool Pre_ModoDeLaPausa(PauseMenu __instance, int playmodeIndex)
        {
            EstadoLan.AlElegirModo(playmodeIndex);
            if (!EstadoLan.Activo || playmodeIndex != 0 || EstadoLan.CerrarLanDesdeLaPausa == null) return true;
            try
            {
                return !LocalCierraLan(__instance);
            }
            catch (Exception e)
            {
                EstadoLan.Contar("pausa excepción: " + e.GetType().Name);
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LocalCierraLan(object pausa)
        {
            if (!EstadoLan.CerrarLanDesdeLaPausa()) return false;
            PauseMenu p = pausa as PauseMenu;
            if (p != null && p.m_PlayModeContextMenu != null) p.m_PlayModeContextMenu.Hide();
            EstadoLan.Contar("pausa: LOCAL cierra la partida LAN");
            return true;
        }

        /// <summary>
        /// PauseMenu.Update: si Esc/B acaba de sacar de un diálogo LAN (EstadoLan.EscRecienUsado) y en este fotograma se
        /// suelta otro Esc, B o Pausa, la pausa no corre este fotograma. Así el segundo Esc de una doble pulsación no la
        /// cierra (su Update la cierra con UI_Cancel o Pause cuando no hay diálogos, PauseMenu.cs:573 del descompilado).
        /// Lo demás de su Update se repite en el fotograma siguiente.
        /// Excepción a «todos miran EstadoLan.Activo» (este y Pre_SinPausaTrasEsc): un diálogo LAN puede salir con el modo
        /// ya apagado (p. ej. «la partida se apagó», ModeloLan.cs: NoSePudo + ApagarLanCuandoSePueda) y su segundo Esc
        /// también debe callarse (segunda revisión del 17-dic, nuevo-pausa-segundo-esc-sin-lan-activo). Sin el LAN nunca
        /// usado, SegundoEsc devuelve false en su primera línea: EscRecienUsado solo es cierto medio segundo después de
        /// que Esc sacara de una caja LAN (TeclaAtras.RecienSalido; nadie más llama a SalioDeUnDialogo).
        /// </summary>
        private static bool Pre_PausaSinSegundoEsc()
        {
            if (EstadoLan.EscRecienUsado == null) return true;
            try
            {
                return !SegundoEsc("pausa: el segundo Esc no la cierra");
            }
            catch (Exception e)
            {
                EstadoLan.Contar("pausa excepción: " + e.GetType().Name);
                return true;
            }
        }

        /// <summary>
        /// Player.ProcessShowPauseMenu: lo mismo en pleno juego. El segundo Esc no abre la pausa (Player.cs:1967 la abre
        /// con Pause cuando no hay diálogos). Devuelve false, como cuando no se pulsa nada, y el jugador sigue a lo suyo.
        /// Sin mirar EstadoLan.Activo, como Pre_PausaSinSegundoEsc (ver allí el porqué).
        /// </summary>
        private static bool Pre_SinPausaTrasEsc(ref bool __result)
        {
            if (EstadoLan.EscRecienUsado == null) return true;
            try
            {
                if (!SegundoEsc("juego: el segundo Esc no abre la pausa")) return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                EstadoLan.Contar("pausa excepción: " + e.GetType().Name);
                return true;
            }
        }

        /// <summary>Esc, B o Pausa soltado en este fotograma justo después de que Esc sacara de un diálogo LAN.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool SegundoEsc(string que)
        {
            if (!EstadoLan.EscRecienUsado()) return false;
            Gamer g = Gamer.GetPrimaryGamer();
            if (g == null || g.m_RewiredPlayer == null) return false;
            if (!g.m_RewiredPlayer.GetButtonUp("UI_Cancel") && !g.m_RewiredPlayer.GetButtonUp("Pause")) return false;
            EstadoLan.Contar(que);
            return true;
        }

        // ------------------------------------------------------------------ avisos de error (para las causas legibles)

        /// <summary>ErrorDialogHandler.ShowError (todas): se apunta el tipo ANTES del filtro del juego. No cambia nada.</summary>
        private static void Pre_ApuntarError(ErrorDialogHandler.Type errorType)
        {
            lock (cerrojoError)
            {
                ultimoError = errorType.ToString();
                UltimoErrorVisto = ultimoError;
            }
        }

        /// <summary>
        /// T17NetInvites.Clear: el juego limpia una invitación. Si la limpia porque el jugador pulsó CANCELAR en su
        /// «CONECTANDO» (m_Result = JoinCancelled; GlobalStart lo hace justo antes de volver al menú sin aviso), se apunta
        /// por el mismo canal que los avisos de error (ModeloLan.InvitacionCancelada). No cambia nada del juego.
        /// </summary>
        private static void Pre_InvitacionLimpia()
        {
            if (!EstadoLan.Activo) return;
            try
            {
                if (!InvitacionCancelada()) return;
                lock (cerrojoError)
                {
                    ultimoError = Logica.ModeloLan.InvitacionCancelada;
                    UltimoErrorVisto = ultimoError;
                }
            }
            catch (Exception e)
            {
                EstadoLan.Contar("invitación excepción: " + e.GetType().Name);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool InvitacionCancelada()
        {
            return T17NetInvites.m_Result == T17NetInvites.InviteResult.JoinCancelled;
        }

        public static string ConsumirError()
        {
            lock (cerrojoError)
            {
                string e = ultimoError;
                ultimoError = null;
                return e;
            }
        }
    }
}
