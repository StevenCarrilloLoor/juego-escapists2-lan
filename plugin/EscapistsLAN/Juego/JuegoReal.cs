// El juego visto por el modelo (IJuegoLan). Cada lectura va en su método NoInlining dentro de un try: si una
// actualización quita un miembro, falla ese dato, no el plugin (patrón de Escapists Laboratorio\puente\EscLab\Juego.cs).
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using EscapistsLAN.Logica;
using ExitGames.Client.Photon;

namespace EscapistsLAN.Juego
{
    public sealed class JuegoReal : IJuegoLan
    {
        private ConnectionProtocol? protocoloAntes;
        // Estado de red al que vuelve el juego (T17NetManager.m_DefaultConnectionState). Con Steam sin conexión es
        // OfflineMode; en modo LAN el «en línea» del juego lo pasa a OnlineMode_Idle (NetGoOnlineHelper.cs:105). Al apagar
        // se devuelve el de antes: si no, el juego intentaría la nube al volver al menú (revisión del 27-nov, hallazgo 6).
        private NetConnectionState? defectoAntes;
        private string nombreSteam;
        public readonly Dictionary<string, string> Fallos = new Dictionary<string, string>();

        private T Dato<T>(string clave, Func<T> f, T porDefecto)
        {
            try
            {
                T r = f();
                Fallos.Remove(clave);
                return r;
            }
            catch (Exception e)
            {
                Fallos[clave] = e.GetType().Name + ": " + e.Message;
                return porDefecto;
            }
        }

        // ------------------------------------------------------------------ lectura

        public InstantaneaJuego Leer()
        {
            InstantaneaJuego f = new InstantaneaJuego();
            f.Modo = Dato<string>("modo", Modo, null);
            f.Conectado = Dato("conectado", Conectado, false);
            string sala = Dato<string>("sala", SalaReal, null);
            f.EnSala = sala != null;
            f.Sala = sala;
            f.SoyMaestro = Dato("maestro", EsMaestro, false);
            f.Jugando = Dato("jugando", Jugando_, false);
            if (f.EnSala) f.Prision = Dato<string>("prision", PrisionDeLaSala, null);
            if (f.EnSala) f.Jugadores = Dato("jugadores", Jugadores, new List<JugadorJuego>());
            f.TipoPartida = Dato("tipo_partida", TipoDePartida, -1);
            f.UltimoError = Parches.ConsumirError();
            Dato("carga", MirarCarga, false);
            return f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string Modo()
        {
            GlobalStart g = GlobalStart.GetInstance();
            return g == null ? null : g.GetModeAsString();
        }

        /// <summary>Conectado o conectando a un servidor de verdad: a media conexión tampoco se puede apagar el modo LAN.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Conectado()
        {
            return (PhotonNetwork.connected || PhotonNetwork.connecting) && !PhotonNetwork.offlineMode;
        }

        /// <summary>Nombre de la sala de verdad; null en la «offline room» o fuera de sala.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string SalaReal()
        {
            if (PhotonNetwork.offlineMode || !PhotonNetwork.inRoom) return null;
            Room r = PhotonNetwork.room;
            if (r == null || r.Name == T17NetConfig.OFFLINE_ROOM_NAME) return null;
            return r.Name;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Jugando_()
        {
            Gamer g = Gamer.GetPrimaryGamer();
            return g != null && g.m_eCharacterSelectionStage == Gamer.CharacterSelectionStage.EnabledInGame;
        }

        /// <summary>PrisonConfig.ConfigType de la partida en curso (0 cooperativa, 1 versus, 2 un jugador); -1 sin ConfigManager.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int TipoDePartida()
        {
            ConfigManager c = ConfigManager.GetInstance();
            return c == null ? -1 : (int)c.gameType;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool EsMaestro()
        {
            return PhotonNetwork.isMasterClient;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private string PrisionDeLaSala()
        {
            Room r = PhotonNetwork.room;
            if (r == null || r.CustomProperties == null) return null;
            // La clave llega de otro equipo: solo se traduce si tiene la forma de una clave real del juego (el juego guarda
            // para siempre cada clave que no conoce; verificación f2-3, F9).
            string k = r.CustomProperties["12"] as string;
            return TextoSeguro.EsClaveDePrision(k) ? TraducirPrision(k) : TextoSeguro.TituloDePrision(k); // del editor: su título limpio
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static List<JugadorJuego> Jugadores()
        {
            List<JugadorJuego> l = new List<JugadorJuego>();
            PhotonPlayer[] ps = PhotonNetwork.playerList;
            if (ps == null) return l;
            Gamer[] gs = Gamer.GetAllGamers();
            foreach (PhotonPlayer p in ps)
            {
                if (p == null) continue;
                JugadorJuego j = new JugadorJuego();
                j.Actor = p.ID;
                j.Local = p.IsLocal;
                Gamer g = null;
                if (gs != null)
                {
                    foreach (Gamer x in gs)
                    {
                        if (x == null || x.m_PhotonID != p.ID) continue;
                        if (g == null || x.m_bPrimaryLocal) g = x;
                    }
                }
                if (g != null)
                {
                    j.Nombre = g.m_GamerName;
                    j.ConPersonaje = g.m_PlayerObject != null;
                }
                l.Add(j);
            }
            return l;
        }

        public string VersionJuego()
        {
            return Dato<string>("version", VersionDelJuego, null);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string VersionDelJuego()
        {
            T17NetConnectAndJoinRoom c = T17NetConnectAndJoinRoom.Instance;
            return c != null && !string.IsNullOrEmpty(c.AppVersion) ? c.AppVersion : Platform.m_MatchmakingString;
        }

        public string NombreSteam()
        {
            if (nombreSteam == null) nombreSteam = Dato<string>("nombre_steam", NombreDeSteam, null);
            return nombreSteam;
        }

        /// <summary>Directo a Steamworks: GetPrimaryUserName está parchado en modo LAN.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string NombreDeSteam()
        {
            return Steamworks.SteamFriends.GetPersonaName();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string IdDeSteam()
        {
            return Steamworks.SteamUser.GetSteamID().ToString();
        }

        public string NombreModo(int modo)
        {
            if (!Enum.IsDefined(typeof(GlobalStart.GLOBALSTART_MODE), modo)) return null;
            return ((GlobalStart.GLOBALSTART_MODE)modo).ToString();
        }

        public string TraducirPrision(string clave)
        {
            if (string.IsNullOrEmpty(clave)) return null;
            return Dato<string>("traducir", delegate { return Traducir(clave); }, null);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string Traducir(string clave)
        {
            string s;
            return Localization.Get(clave, out s) && !string.IsNullOrEmpty(s) ? s : null;
        }

        // ------------------------------------------------------------------ órdenes

        public void ActivarLan(string ip, int puerto, string nombre, string id)
        {
            bool yaEstaba = EstadoLan.Activo;
            bool otroDestino = yaEstaba && (EstadoLan.Ip != ip || EstadoLan.Puerto != puerto);
            if (!yaEstaba)
            {
                protocoloAntes = Dato<ConnectionProtocol?>("protocolo", ProtocoloActual, null);
                defectoAntes = Dato<NetConnectionState?>("estado_por_defecto", EstadoPorDefecto, null);
            }
            EstadoLan.Ip = ip;
            EstadoLan.Puerto = puerto;
            EstadoLan.Nombre = nombre;
            EstadoLan.Id = id;
            EstadoLan.Encender();
            // Si el juego sigue conectado a otro sitio (la nube, u otro anfitrión), se desconecta: el siguiente GoOnline
            // pasará por ConnectToRegion → LAN. Si no, crearía la sala en la nube con «ya estoy en línea».
            if (!yaEstaba || otroDestino)
            {
                if (Dato("conectado_fuera", delegate { return ConectadoFueraDe(ip, puerto); }, false))
                {
                    EstadoLan.Contar("desconectar de la nube al encender");
                    Dato("offline", PedirSinConexion, false);
                }
            }
            AplicarIdentidad(nombre, id, true);
        }

        public void CambiarIdentidad(string nombre, string id)
        {
            EstadoLan.Nombre = nombre;
            EstadoLan.Id = id;
            if (EstadoLan.Activo) AplicarIdentidad(nombre, id, true);
        }

        public void DesactivarLan()
        {
            if (!EstadoLan.Activo) return;
            bool enLan = Dato("conectado_lan", delegate { return ConectadoA(EstadoLan.Ip, EstadoLan.Puerto); }, false);
            EstadoLan.Activo = false;
            if (enLan) Dato("offline", PedirSinConexion, false);
            if (protocoloAntes.HasValue)
            {
                ConnectionProtocol p = protocoloAntes.Value;
                Dato("protocolo_restaurar", delegate { PhotonNetwork.SwitchToProtocol(p); return true; }, false);
            }
            protocoloAntes = null;
            if (defectoAntes.HasValue)
            {
                NetConnectionState d = defectoAntes.Value;
                Dato("estado_por_defecto_restaurar", delegate { T17NetManager.m_DefaultConnectionState = d; return true; }, false);
            }
            defectoAntes = null;
            Dato("region_restaurar", delegate { Parches.RestaurarRegion(); return true; }, false);
            // Identidad de Steam otra vez. No se pide ninguna conexión: pedir la de por defecto (OnlineMode_Idle) con el
            // par aún en el maestro LAN lo dejaría conectado a él sin modo LAN; el siguiente «en línea» va a la nube.
            AplicarIdentidad(NombreSteam(), Dato<string>("id_steam", IdDeSteam, null), false);
        }

        public bool Unirse(string sala)
        {
            return Dato("unirse", delegate { return EmpezarAUnirse(sala); }, false);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool EmpezarAUnirse(string sala)
        {
            T17NetInvites.Region = CloudRegionCode.none;
            return T17NetInvites.StartJoiningRoom(sala);
        }

        public bool SalirDeLaPartida()
        {
            return Dato("salir", Salir, false);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Salir()
        {
            GlobalStart g = GlobalStart.GetInstance();
            string modo = g == null ? null : g.GetModeAsString();
            if (modo == "IN_LEVEL" && g.IsWithinLevel() && CargaQuietaDeSobra())
            {
                g.DisconnectAndEndLevel();
                EstadoLan.Contar("Salir: DisconnectAndEndLevel");
                return true;
            }
            // Cargando la prisión (o dentro, con la pantalla de carga aún quitándose): el INVITADO no sale todavía; se
            // contesta false y el modelo lo vuelve a pedir en cada lectura (estado «Saliendo»). Dos caminos MEDIDOS que
            // no valen: pedir «sin conexión» ya deja que la carga acabe en una copia LOCAL de la prisión del anfitrión
            // (224711), y DisconnectAndEndLevel mientras el juego oculta la pantalla de carga lo cuelga en
            // LOADING_FLOW_DUMMY_STATE (230320, 231344): el ShowLoadingScreen de END_LEVEL, con una transición en curso,
            // ni arranca otra ni llama a su retorno (LoadingFlow.cs:48-99; GlobalStart.cs:1602-1611). Por eso arriba se
            // exige CargaQuietaDeSobra. El anfitrión (maestro) sí pasa ya a «sin conexión»: la prisión que carga es la suya.
            bool enElFrontal = modo == "SHOW_FRONTEND" || modo == "CHECK_INVITES" || modo == "WAIT_FOR_INVITES_ONLINE_CHECK" || modo == "PROCESSING_INVITE";
            if (g != null && !enElFrontal && PhotonNetwork.inRoom && !PhotonNetwork.offlineMode && !PhotonNetwork.isMasterClient)
            {
                EstadoLan.Contar("Salir: aplazado (cargando)");
                return false;
            }
            // Una entrada por invitación a medias (Cancelar en «Entrando»): en PROCESSING_INVITE se anula (AnularEntrada);
            // antes de ese estado basta con olvidarla (GlobalStart.cs:681-689). Sin esto, entraría igual.
            if (modo == "PROCESSING_INVITE")
            {
                AnularEntrada();
                EstadoLan.Contar("Salir: invitación anulada");
            }
            else if (T17NetInvites.HasInvite())
            {
                T17NetEncryptionKeys.OnKeysRetrieved -= T17NetInvites.OnKeysRetrived;
                T17NetInvites.Clear();
                EstadoLan.Contar("Salir: invitación olvidada");
            }
            NetConnectAndJoinRoom.RequestConnectionState(NetConnectionState.OfflineMode, true);
            return true;
        }

        // ---------------------------------------------------------------- pantalla de carga quieta
        private static LoadingFlow flujoDeCarga;
        private static float cargaQuietaDesde = -1f;
        /// <summary>Tiempo que la pantalla de carga debe llevar quitada del todo antes de salir de la prisión.</summary>
        public const float SegundosCargaQuieta = 1f;

        /// <summary>
        /// Apunta desde cuándo la pantalla de carga está quitada del todo: lienzo apagado y sin transición de cortina
        /// (LoadingFlow.cs:113-153; el lienzo se apaga a MITAD de la transición, por eso no basta con mirarlo). Se llama
        /// en cada lectura para que una salida normal, con el jugador ya dentro, no espere nada.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool MirarCarga()
        {
            if (flujoDeCarga == null) flujoDeCarga = UnityEngine.Object.FindObjectOfType<LoadingFlow>();
            bool quieta = flujoDeCarga != null && !flujoDeCarga.IsTransitionInProgress
                && (flujoDeCarga.m_LoadingCanvas == null || !flujoDeCarga.m_LoadingCanvas.gameObject.activeSelf);
            if (!quieta) cargaQuietaDesde = -1f;
            else if (cargaQuietaDesde < 0f) cargaQuietaDesde = UnityEngine.Time.realtimeSinceStartup;
            return quieta;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool CargaQuietaDeSobra()
        {
            return MirarCarga() && UnityEngine.Time.realtimeSinceStartup - cargaQuietaDesde >= SegundosCargaQuieta;
        }

        /// <summary>
        /// Anula la entrada por invitación que el juego tiene a medias sin que enseñe ningún aviso. Cuatro pasos, cada
        /// uno por una causa MEDIDA con traza el 27-nov (docs\evidencia\20261127\dos-pausa-desconectado-20261127-222049):
        /// 1. El juego deja puesto el oyente OnKeysRetrived desde la entrada anterior y lo dispara al entrar en CUALQUIER
        ///    sesión, también la sala local a la que se vuelve al cancelar (T17NetEncryptionKeys.cs:42-49). Con la
        ///    invitación aún viva la daba por buena (JoinSucceeded, T17NetInvites.cs:218-224) y, sin sala, GlobalStart
        ///    enseñaba «No se puede acceder al servidor… EF100003» (GlobalStart.cs:699-761). Se quita; JoinInvitedRoom
        ///    lo vuelve a poner en la entrada siguiente (T17NetInvites.cs:180-181).
        /// 2. «Conectando» (primeros ~2 s): se cierra por el camino de su propio botón Cancelar. Abierto, bloquea las
        ///    invitaciones siguientes (GlobalStart.cs:670; MEDIDO 222719: la vuelta se quedó 170 s en CHECK_INVITES).
        /// 3. «Uniéndose» (los ~2 s siguientes): al perder la conexión enseñaría su aviso de fallo
        ///    (NetJoinRoomHelper.cs:181-221); se le quita el aviso y se cierra su diálogo.
        /// 4. Resultado que los avisos tardíos no pisan (T17NetInvites.cs:198-216) y que GlobalStart trata igual que
        ///    un Cancelar: olvida la invitación y vuelve al menú sin aviso (GlobalStart.cs:746-752).
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AnularEntrada()
        {
            T17NetEncryptionKeys.OnKeysRetrieved -= T17NetInvites.OnKeysRetrived;
            if (NetGoOnlineHelper.IsActive) EstadoLan.Contar("Salir: «conectando» cerrado");
            NetGoOnlineHelper.Cancel();
            if (SilenciarUnionEnCurso() > 0) EstadoLan.Contar("Salir: «uniéndose» cerrado");
            T17NetInvites.m_Result = T17NetInvites.InviteResult.JoinFailedNoPhotonConnectionError;
        }

        /// <summary>
        /// Los NetJoinRoomHelper en curso no tienen referencia pública: se llega a ellos por los oyentes de
        /// T17NetManager.OnJoinedRoomEvent (NetJoinRoomHelper.cs:92). Si una actualización cambia esos nombres, no se
        /// silencia nada y el juego enseñaría su aviso de «no se pudo unir»: molesto, no roto.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int SilenciarUnionEnCurso()
        {
            int n = 0;
            try
            {
                const BindingFlags Todo = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                FieldInfo evento = typeof(T17NetManager).GetField("OnJoinedRoomEvent", Todo);
                Delegate oyentes = evento == null ? null : evento.GetValue(null) as Delegate;
                if (oyentes == null) return 0;
                Type t = typeof(NetJoinRoomHelper);
                FieldInfo reintentar = t.GetField("m_ShowReconnectPrompt", Todo);
                FieldInfo avisar = t.GetField("m_ShowConnectionFailedPrompts", Todo);
                FieldInfo dialogo = t.GetField("m_ConnectingDialog", Todo);
                foreach (Delegate d in oyentes.GetInvocationList())
                {
                    NetJoinRoomHelper union = d.Target as NetJoinRoomHelper;
                    if (union == null) continue;
                    if (reintentar != null) reintentar.SetValue(union, false);
                    if (avisar != null) avisar.SetValue(union, false);
                    T17DialogBox abierto = dialogo == null ? null : dialogo.GetValue(union) as T17DialogBox;
                    if (abierto != null)
                    {
                        abierto.Hide();
                        dialogo.SetValue(union, null);
                    }
                    n++;
                }
            }
            catch (Exception)
            {
                // Sin silenciar: sale el aviso del juego y se sigue (ver el resumen).
            }
            return n;
        }

        public void VolverALocal()
        {
            Dato("volver_a_local", ALocal, false);
        }

        /// <summary>
        /// Lo mismo que la pausa con MODO → LOCAL (PauseMenu.OnPlaymodeContextItemClicked caso 0 + OnOfflineRequest,
        /// PauseMenu.cs:707-731 y 934-961), sin congelar el tiempo: el anfitrión sigue en su prisión, en local.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ALocal()
        {
            EstadoLan.CallarClavesDeLaPausa(5000);
            T17NetManager.CanDisplayDisconnectionDialog = false;
            if (T17NetRoomGameView.Instance != null && ConfigManager.GetInstance() != null)
            {
                T17NetRoomGameView.Instance.SetCustomProperty(T17NetRoomGameView.CustomProperty.ConfigType, (int)ConfigManager.GetInstance().gameType);
                T17NetRoomGameView.Instance.SetCustomProperty(T17NetRoomGameView.CustomProperty.RoomType, (int)T17NetRoomGameView.GameRoomType.Offline);
            }
            NetConnectAndJoinRoom.RequestConnectionState(NetConnectionState.OfflineMode, true);
            List<Player> ps = Player.GetAllPlayers();
            if (ps != null)
            {
                // T17NetView.TransferOwnership es interno del juego: por reflexión.
                MethodInfo traspasar = typeof(T17NetView).GetMethod("TransferOwnership", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                                                                    null, new Type[] { typeof(int) }, null);
                foreach (Player p in ps)
                {
                    if (p != null && p.m_NetView != null && !p.m_NetView.isMine && p.m_NetView.ownerId != 0 && traspasar != null)
                        traspasar.Invoke(p.m_NetView, new object[] { 0 });
                }
            }
            Platform.GetInstance().ExitOnlineArea();
            T17NetRoomManager r = T17NetRoomManager.Instance;
            if (r != null)
            {
                r.SetPropertiesForGameroomType(T17NetRoomGameView.GameRoomType.Offline);
                SaveManager s = SaveManager.GetInstance();
                if (s != null && s.CurrentSaveMode != SaveManager.SaveMode.Manual) s.SaveGame(null);
            }
            EstadoLan.Contar("VolverALocal");
            return true;
        }

        /// <summary>Resultado del último PasarAEnLinea: null = en curso o nunca; si no, «sala creada» o el fallo.</summary>
        public static string UltimaSubida;
        // «Cerrar partida LAN» con la subida en vuelo (segunda revisión, P5): lo que aún llegue de ella no enseña avisos.
        private static bool subidaAnulada;

        public bool PasarAEnLinea()
        {
            return Dato("subir", SubirALinea, false);
        }

        public void CancelarSubida()
        {
            Dato("cancelar_subida", AnularSubida, false);
        }

        /// <summary>
        /// Como el botón Cancelar del diálogo «Conectando» (NetGoOnlineHelper.Cancel, NetGoOnlineHelper.cs:53-76): llama al
        /// retorno de cancelación de SubirALinea, que deja la prisión en local. Si ya iba por la sala, sus retornos de abajo
        /// la vuelven a local sin el aviso OnFailedToConnectToPhoton.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool AnularSubida()
        {
            subidaAnulada = true;
            T17NetManager.CanDisplayDisconnectionDialog = false;
            NetGoOnlineHelper.Cancel();
            EstadoLan.Contar("PasarAEnLinea: anulada");
            return true;
        }

        public void DescartarAviso()
        {
            string viejo = Parches.ConsumirError();
            if (viejo != null) EstadoLan.Contar("aviso descartado al entrar: " + viejo);
        }

        /// <summary>
        /// Lo mismo que la pausa con MODO → PRIVADA tras aceptar el aviso de clasificaciones (PauseMenu.OnAcceptedGoingOnline
        /// → OnOnlineRequest, PauseMenu.cs:800-895): GoOnline + RequestCreateRoom(Privada) + BroadcastCustomLevelData. Sin
        /// congelar el tiempo (la pausa lo hace porque está abierta; aquí no lo está).
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool SubirALinea()
        {
            GlobalStart g = GlobalStart.GetInstance();
            if (g == null || !g.IsWithinLevel() || ConfigManager.GetInstance() == null) return false;
            UltimaSubida = null;
            subidaAnulada = false;
            PrisonSnapshotIO.SetCurrentPrisonSPLeaderboardNotAllowed();
            Platform.GetInstance().EnterOnlineArea(false, null);
            NetGoOnlineHelper.GoOnline(true, false, delegate (bool conectado)
            {
                if (!conectado || subidaAnulada)
                {
                    FalloAlSubir(subidaAnulada ? "anulada" : "GoOnline no conectó");
                    return;
                }
                NetCreateRoomHelper.RequestCreateRoom(T17NetRoomGameView.GameRoomType.Private, ConfigManager.GetInstance().gameType, delegate (bool salaOk)
                {
                    if (subidaAnulada)
                    {
                        // Se cerró la partida LAN mientras se creaba la sala: de vuelta a local, sin aviso.
                        if (salaOk)
                        {
                            try { ALocal(); }
                            catch (Exception) { }
                        }
                        FalloAlSubir("anulada");
                        return;
                    }
                    if (!salaOk)
                    {
                        ErrorDialogHandler.ShowError(ErrorDialogHandler.Type.OnFailedToConnectToPhoton);
                        FalloAlSubir("RequestCreateRoom falló");
                        return;
                    }
                    GlobalStart.GetInstance().BroadcastCustomLevelData();
                    if (T17NetRoomManager.Instance != null) T17NetRoomManager.Instance.SetPropertiesForGameroomType(T17NetRoomGameView.GameRoomType.Private);
                    UltimaSubida = "sala creada";
                    EstadoLan.Contar("PasarAEnLinea: sala creada");
                }, true, "");
            }, delegate { FalloAlSubir("cancelado"); });
            EstadoLan.Contar("PasarAEnLinea: pedido");
            return true;
        }

        /// <summary>Como PauseMenu.FailedToGoOnline, sin tocar el tiempo: vuelta a local.</summary>
        private static void FalloAlSubir(string motivo)
        {
            UltimaSubida = motivo;
            EstadoLan.Contar("PasarAEnLinea: " + motivo);
            try
            {
                T17NetManager.CanDisplayDisconnectionDialog = false;
                NetConnectAndJoinRoom.RequestConnectionState(NetConnectionState.OfflineMode, true);
                Platform.GetInstance().ExitOnlineArea();
                if (T17NetRoomManager.Instance != null) T17NetRoomManager.Instance.SetPropertiesForGameroomType(T17NetRoomGameView.GameRoomType.Offline);
            }
            catch (Exception)
            {
            }
        }

        // ------------------------------------------------------------------ ayudas

        private static FieldInfo campoPeer;

        /// <summary>PhotonNetwork.networkingPeer es interno de PUN: se lee por reflexión (trampa 4 del laboratorio).</summary>
        public static PhotonPeer Peer()
        {
            if (campoPeer == null) campoPeer = typeof(PhotonNetwork).GetField("networkingPeer", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
            return campoPeer == null ? null : campoPeer.GetValue(null) as PhotonPeer;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static NetConnectionState? EstadoPorDefecto()
        {
            return T17NetManager.m_DefaultConnectionState;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ConnectionProtocol? ProtocoloActual()
        {
            PhotonPeer p = Peer();
            return p == null ? (ConnectionProtocol?)null : p.TransportProtocol;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string ServidorActual()
        {
            PhotonPeer p = Peer();
            return p == null ? null : p.ServerAddress;
        }

        private static bool ConectadoA(string ip, int puerto)
        {
            if (!Conectado()) return false;
            string s = ServidorActual() ?? string.Empty;
            return s.StartsWith(ip + ":", StringComparison.Ordinal);
        }

        private static bool ConectadoFueraDe(string ip, int puerto)
        {
            return (PhotonNetwork.connected || PhotonNetwork.connecting) && !PhotonNetwork.offlineMode && !ConectadoA(ip, puerto);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PedirSinConexion()
        {
            return NetConnectAndJoinRoom.RequestConnectionState(NetConnectionState.OfflineMode, true);
        }

        /// <summary>Nombre (del primario) e id de los Gamer locales que ya existen (GamerCreatedHandler solo cubre los nuevos).</summary>
        private void AplicarIdentidad(string nombre, string id, bool lan)
        {
            Dato("identidad", delegate
            {
                Gamer[] gs = Gamer.GetAllGamers();
                if (gs == null) return 0;
                int n = 0;
                foreach (Gamer g in gs)
                {
                    if (g == null || !g.IsLocal()) continue;
                    string suId = lan ? EstadoLan.IdPara(g.m_iControllerIndex) : id;
                    g.UpdateGamer(g.m_iControllerIndex, g.m_PhotonID, g.m_NetViewID, g.m_bPrimaryLocal ? nombre : null, null, false, false, suId);
                    n++;
                }
                return n;
            }, 0);
        }
    }
}
