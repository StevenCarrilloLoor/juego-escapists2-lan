// Conformidad contra el cliente REAL de Photon (PhotonPeer de Photon3Unity3D.dll por TCP), con las operaciones y
// parámetros que manda PUN. Lo que PUN exige al servidor está citado en PROTOCOLO-PHOTON.md (§ entre paréntesis).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using ExitGames.Client.Photon;
using ServidorLan;
using ServidorLan.Gp;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Conformidad
{
    internal static class PruebasConformidad
    {
        public static void Registrar()
        {
            Programa.Registrar("I01 conectar + claves + autenticar + hora del servidor", ConectarYAutenticar);
            Programa.Registrar("I02 crear sala (maestro -> juego) y evento Join propio", CrearSala);
            Programa.Registrar("I03 segundo cliente entra: respuesta y Join en los dos", SegundoEntra);
            Programa.Registrar("I04 RaiseEvent: Others/All/MasterClient/destinos, cifrado y en claro", Receptores);
            Programa.Registrar("I05 grupos de interés y ChangeGroups", Grupos);
            Programa.Registrar("I06 cargas con tipos propios llegan byte a byte iguales", TiposPropiosByteAByte);
            Programa.Registrar("I07 caché: añadir, global, quitar con filtros, orden al que llega tarde", Cache);
            Programa.Registrar("I08 caché: limpieza al salir el autor (y sin limpieza)", CacheLimpieza);
            Programa.Registrar("I09 propiedades de sala y de actor, CAS y bien conocidas", Propiedades);
            Programa.Registrar("I10 lista de salas (op 217): lobby, ocultas y claves listadas", ListaSalas);
            Programa.Registrar("I11 salir y caer: evento Leave y cliente maestro", SalirYMaestro);
            Programa.Registrar("I12 sala llena, cerrada, inexistente, duplicada, sin aleatoria", Errores);
            Programa.Registrar("I13 tercer y cuarto cliente; el quinto no cabe; estado", CuatroJugadores);
            Programa.Registrar("I14 reconexión: números de actor sin reutilizar", Reconexion);
            Programa.Registrar("I15 mensajes grandes (propiedades de 300-400 KB, evento de 600 KB)", MensajesGrandes);
            Programa.Registrar("I16 JoinRandom, JoinOrCreate y FindFriends", AleatoriaYAmigos);
            Programa.Registrar("I17 varias salas a la vez, aisladas", VariasSalas);
            Programa.Registrar("I18 versiones de app separadas", VersionesSeparadas);
            Programa.Registrar("I19 detener libera los puertos; arrancar y parar seguido", DetenerLiberaPuertos);
            Programa.Registrar("I20 registro de protocolo activable y sin el AppId", RegistroProtocolo);
            Programa.Registrar("I21 caché global: pertenece al actor 0 (objetos de escena de PUN)", CacheGlobalDelActor0);
        }

        private static void CacheGlobalDelActor0()
        {
            Entorno.Servidor(o => o.TopeJugadoresPorSala = 8);
            OpcionesSala os = Opciones();
            os.MaxJugadores = 0;
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-I21", os).ReturnCode, "crear");
            ClientePun b = Entorno.Cliente("B");
            Afirmar.Igual((short)0, b.UnirseSala("sala-I21", 0, null).ReturnCode, "b entra");
            // InstantiateSceneObject: 202 global; Destroy de un objeto de escena: 202 {7: id} + RemoveFromRoomCache + TargetActors {0}.
            a.Evento(202, new Hashtable { { (byte)7, 88 }, { (byte)0, "escena" } }, new OpcionesEvento { Cache = 5 });
            a.Evento(202, new Hashtable { { (byte)7, 89 }, { (byte)0, "escena" } }, new OpcionesEvento { Cache = 5 });
            Barrera(a, a);
            b.Evento(23, "global de B", new OpcionesEvento { Cache = 5 });
            Barrera(b, b);
            a.Evento(202, new Hashtable { { (byte)7, 88 } }, new OpcionesEvento { Cache = 6, Destinos = new int[] { 0 } });
            // OpRemoveCompleteCacheOfPlayer(2): código 0 + destinos {2}: no toca lo global de B.
            a.Evento(0, null, new OpcionesEvento { Cache = 6, Destinos = new int[] { 2 } });
            // Con destinos {1} el global 89 de A tampoco se borra: es de la sala.
            a.Evento(202, new Hashtable { { (byte)7, 89 } }, new OpcionesEvento { Cache = 6, Destinos = new int[] { 1 } });
            Barrera(a, a);
            ClientePun c = Entorno.Cliente("C");
            Afirmar.Igual((short)0, c.UnirseSala("sala-I21", 0, null).ReturnCode, "c entra");
            Barrera(a, c);
            List<EventData> l = c.Eventos(e => e.Code != 99);
            List<string> s = new List<string>();
            foreach (EventData e in l) s.Add(e.Code + (e.Code == 202 ? ":" + ((Hashtable)e[245])[(byte)7] : "") + "@" + e[254]);
            Afirmar.Igual("202:89@1 23@2", string.Join(" ", s.ToArray()), "caché: el 88 borrado por el actor 0; el 89 y el 23 siguen");
        }

        private static int contadorBarrera;

        /// <summary>
        /// Evento «All» del emisor que esperan todos los indicados. Como el servidor atiende las operaciones de una conexión
        /// en orden y TCP no reordena, lo que el emisor mandó antes ya ha llegado (o no llegará) cuando llega la barrera.
        /// </summary>
        private static void Barrera(ClientePun emisor, params ClientePun[] todos)
        {
            int id = Interlocked.Increment(ref contadorBarrera);
            emisor.Evento(99, id, new OpcionesEvento { Receptores = 1 });
            foreach (ClientePun c in todos)
            {
                c.EsperarEvento(e => e.Code == 99 && e[245] is int && (int)e[245] == id, 5000, "la barrera " + id);
            }
        }

        private static int Cuenta(ClientePun c, byte codigo)
        {
            return c.Eventos(e => e.Code == codigo).Count;
        }

        private static OpcionesSala Opciones()
        {
            OpcionesSala o = new OpcionesSala();
            o.Propiedades["C0"] = 1;
            o.Propiedades["C1"] = "DesktopCrossplay";
            o.Propiedades["C7"] = "1.0.6";
            o.Propiedades["14"] = 0;
            o.Propiedades["no-listada"] = "secreto de sala";
            o.ListadasEnLobby = new string[] { "C0", "C1", "C7", "14" };
            return o;
        }

        private static ClientePun[] Sala(string nombre, int jugadores)
        {
            ClientePun[] c = new ClientePun[jugadores];
            for (int i = 0; i < jugadores; i++)
            {
                c[i] = Entorno.Cliente(((char)('A' + i)).ToString());
                OperationResponse r = i == 0 ? c[i].CrearSala(nombre, Opciones()) : c[i].UnirseSala(nombre, 0, null);
                Afirmar.Igual((short)0, r.ReturnCode, c[i].Nombre + " entra en " + nombre);
                Afirmar.Igual(i + 1, c[i].ActorNr, "número de actor de " + c[i].Nombre);
            }
            // Cada uno recibe el Join de los que entran después: se descartan para empezar limpio.
            foreach (ClientePun x in c) x.OlvidarEventos();
            return c;
        }

        // ------------------------------------------------------------------ I01

        private static void ConectarYAutenticar()
        {
            Entorno.Servidor();
            ClientePun a = Entorno.Cliente("A");
            a.Conectar(a.Maestro, true);
            OperationResponse r = a.Autenticar();
            Afirmar.Igual((short)0, r.ReturnCode, "Authenticate cifrada");
            Afirmar.Cierto(!string.IsNullOrEmpty(a.UserId), "el servidor debe devolver un userId (225) si el cliente no manda");
            Afirmar.Cierto(Entorno.Registro.Contiene("-> resp 230 rc 0") && Entorno.Registro.Contiene(", cifrada)"), "la respuesta a una petición cifrada va cifrada y el cliente la descifra");

            // Hora: el cliente toma el desfase del primer ping (TPeer.ReadPingResult). Mismo PC, mismo reloj.
            Thread.Sleep(1500);
            int hora = a.Peer.ServerTimeInMilliSeconds;
            int ahora = Environment.TickCount;
            Afirmar.Cierto(hora != 0, "sin hora del servidor (no llegó la respuesta al ping)");
            Afirmar.Cierto(Math.Abs(hora - ahora) < 300, "hora del servidor desfasada: " + (hora - ahora) + " ms");
            Afirmar.Cierto(a.Peer.RoundTripTime < 200, "RTT medido " + a.Peer.RoundTripTime + " ms");
            Console.WriteLine("     I01: RTT " + a.Peer.RoundTripTime + " ms, desfase de hora " + (hora - ahora) + " ms");

            // También sin intercambio de claves: autentica en claro (el cliente no lo exige).
            ClientePun b = Entorno.Cliente("B");
            b.Conectar(b.Maestro, false);
            Afirmar.Igual((short)0, b.Autenticar().ReturnCode, "Authenticate sin cifrado");
            Afirmar.Cierto(!b.Peer.IsEncryptionAvailable, "b no debería tener claves");

            // Antes de autenticar, las demás operaciones se rechazan con -3.
            ClientePun c = Entorno.Cliente("C");
            c.Conectar(c.Maestro, true);
            Afirmar.Igual((short)-3, c.Op(227, new Dictionary<byte, object> { { 255, "x" } }, false).ReturnCode, "CreateGame sin autenticar");
        }

        // ------------------------------------------------------------------ I02

        private static void CrearSala()
        {
            Entorno.Servidor();
            ClientePun a = Entorno.Cliente("A");
            OperationResponse r = a.CrearSala("0_anfitrion-R12345", Opciones());
            Afirmar.Igual((short)0, r.ReturnCode, "CreateGame en el servidor de juego");
            Afirmar.Igual("127.0.0.1:" + Entorno.PuertoJuego, a.DireccionJuego, "230 = IP local de la conexión + puerto de juego (D5)");
            Afirmar.Igual(1, (int)r[254], "254 actorNr");
            Afirmar.IntsIguales(new int[] { 1 }, (int[])r[252], "252 actores");
            Hashtable actores = (Hashtable)r[249];
            Hashtable p1 = (Hashtable)actores[1];
            Afirmar.Igual("", (string)p1[(byte)255], "apodo del actor 1");
            Afirmar.Igual(a.UserId, (string)p1[(byte)253], "PublishUserId: 253 = userId de la autenticación");
            Hashtable sala = (Hashtable)r[248];
            Afirmar.Igual(1, (int)sala["C0"], "C0");
            Afirmar.Igual((byte)4, (byte)sala[(byte)255], "255 MaxPlayers (byte)");
            Afirmar.Igual(true, (bool)sala[(byte)253], "253 abierta");
            Afirmar.Igual(true, (bool)sala[(byte)254], "254 visible");
            Afirmar.Igual(true, (bool)sala[(byte)249], "249 limpieza");
            Afirmar.Cierto(!sala.ContainsKey((byte)248), "el servidor no manda 248: el maestro lo calcula el cliente (§8.1)");

            EventData j = a.UltimoJoinPropio;
            Afirmar.Cierto(j[252] is int[], "Join propio con 252 int[] (sin él, UpdatedActorList(null) revienta)");
            Afirmar.IntsIguales(new int[] { 1 }, (int[])j[252], "252 del Join");
            Afirmar.Cierto(j[249] is Hashtable, "249 del Join");

            EstadoServidor e = Entorno.Estado();
            Afirmar.Igual(1, e.Salas.Count, "una sala en el estado");
            Afirmar.Igual("0_anfitrion-R12345", e.Salas[0].Nombre, "nombre en el estado");
            Afirmar.Igual("DesktopCrossplayCooperative", e.Salas[0].Lobby, "lobby SQL del juego");
            Afirmar.Igual(1, e.Salas[0].Maestro, "maestro 1");
        }

        // ------------------------------------------------------------------ I03

        private static void SegundoEntra()
        {
            Entorno.Servidor();
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-I03", Opciones()).ReturnCode, "crear");
            ClientePun b = Entorno.Cliente("B");
            OperationResponse r = b.UnirseSala("sala-I03", 0, null);
            Afirmar.Igual((short)0, r.ReturnCode, "JoinGame");
            Afirmar.Igual(2, (int)r[254], "254");
            Afirmar.IntsIguales(new int[] { 1, 2 }, (int[])r[252], "252");
            Hashtable actores = (Hashtable)r[249];
            Afirmar.Cierto(actores.ContainsKey(1) && actores.ContainsKey(2), "249 con los dos actores (clave int)");
            Afirmar.Igual(a.UserId, (string)((Hashtable)actores[1])[(byte)253], "userId de A publicado a B");
            Afirmar.Igual("DesktopCrossplay", (string)((Hashtable)r[248])["C1"], "propiedades de sala para el que entra");
            Afirmar.IntsIguales(new int[] { 1, 2 }, (int[])b.UltimoJoinPropio[252], "Join propio de B con la lista");

            EventData ja = a.EsperarEvento(e => e.Code == 255 && (int)e[254] == 2, 3000, "el Join de B en A");
            Afirmar.IntsIguales(new int[] { 1, 2 }, (int[])ja[252], "252 en el Join que recibe A");
            Afirmar.Igual(b.UserId, (string)((Hashtable)ja[249])[(byte)253], "props de B en el Join");
            Afirmar.Cierto(b.UserId != a.UserId, "userIds distintos");
        }

        // ------------------------------------------------------------------ I04

        private static void Receptores()
        {
            Entorno.Servidor();
            ClientePun[] s = Sala("sala-I04", 3);
            ClientePun a = s[0], b = s[1], c = s[2];
            foreach (bool cif in new bool[] { false, true })
            {
                // Others (por defecto): todos menos el emisor.
                a.Evento(10, "hola", new OpcionesEvento { Cifrar = cif });
                EventData e = b.EsperarEvento(10, 3000);
                Afirmar.Igual("hola", (string)e[245], "245");
                Afirmar.Igual(1, (int)e[254], "254 = emisor");
                c.EsperarEvento(10, 3000);
                Barrera(a, a, b, c);
                Afirmar.Igual(0, Cuenta(a, 10), "Others no vuelve al emisor");

                // All: incluye al emisor (§8.2).
                b.Evento(11, 42, new OpcionesEvento { Receptores = 1, Cifrar = cif });
                foreach (ClientePun x in s) Afirmar.Igual(2, (int)x.EsperarEvento(11, 3000)[254], "All a " + x.Nombre);

                // MasterClient: solo el actor más bajo (1), sin datos.
                c.Evento(12, null, new OpcionesEvento { Receptores = 2, Cifrar = cif });
                EventData m = a.EsperarEvento(12, 3000);
                Afirmar.Cierto(!m.Parameters.ContainsKey(245), "sin datos no va 245");
                Barrera(c, a, b, c);
                Afirmar.Igual(0, Cuenta(b, 12) + Cuenta(c, 12), "MasterClient solo al maestro");

                // MasterClient enviado por el propio maestro: le llega a él.
                a.Evento(13, 1, new OpcionesEvento { Receptores = 2, Cifrar = cif });
                a.EsperarEvento(13, 3000);
                Barrera(a, a, b, c);
                Afirmar.Igual(0, Cuenta(b, 13) + Cuenta(c, 13), "MasterClient del maestro solo a él");

                // Destinos: mandan sobre Receivers; el emisor recibe si se incluye; sin duplicados ni inexistentes.
                a.Evento(14, 1, new OpcionesEvento { Destinos = new int[] { 3 }, Cifrar = cif });
                c.EsperarEvento(14, 3000);
                a.Evento(15, 1, new OpcionesEvento { Destinos = new int[] { 1, 3 }, Receptores = 1, Cifrar = cif });
                a.EsperarEvento(15, 3000);
                c.EsperarEvento(15, 3000);
                c.Evento(16, 1, new OpcionesEvento { Destinos = new int[] { 2, 2, 9 }, Cifrar = cif });
                b.EsperarEvento(16, 3000);
                Barrera(a, a, b, c);
                Barrera(c, a, b, c);
                Afirmar.Igual(0, Cuenta(b, 14) + Cuenta(a, 14) + Cuenta(b, 15) + Cuenta(b, 16) + Cuenta(a, 16) + Cuenta(c, 16), "destinos exactos");
            }
            // Canal de secuencia alto como el del juego (18) y no fiable: llega igual por TCP.
            a.Evento(18, new Vector3Falso(1, 2, 3), new OpcionesEvento { Canal = 18, Fiable = false, Cifrar = true });
            EventData ev18 = b.EsperarEvento(18, 3000);
            Afirmar.Cierto(ev18[245] is Vector3Falso, "tipo propio en el evento 18");
        }

        // ------------------------------------------------------------------ I05

        private static void Grupos()
        {
            Entorno.Servidor();
            ClientePun[] s = Sala("sala-I05", 2);
            ClientePun a = s[0], b = s[1];
            a.Evento(18, 1, new OpcionesEvento { Grupo = 5 });
            Barrera(a, a, b);
            Afirmar.Igual(0, Cuenta(b, 18), "grupo 5 sin suscripción no llega");

            b.CambiarGrupos(null, new byte[] { 5 });
            Barrera(b, b); // el servidor ya atendió el ChangeGroups de b
            a.Evento(18, 2, new OpcionesEvento { Grupo = 5 });
            Afirmar.Igual(2, (int)b.EsperarEvento(18, 3000)[245], "grupo 5 con suscripción");
            a.Evento(18, 3, new OpcionesEvento { Grupo = 6 });
            Barrera(a, a, b);
            Afirmar.Igual(0, Cuenta(b, 18), "grupo 6 sin suscripción");

            // All + grupo: intersección (el emisor suscrito sí, el otro no).
            b.CambiarGrupos(new byte[] { 5 }, null);
            a.CambiarGrupos(null, new byte[] { 5 });
            Barrera(b, b);
            Barrera(a, a);
            a.Evento(19, 4, new OpcionesEvento { Grupo = 5, Receptores = 1 });
            a.EsperarEvento(19, 3000);
            Barrera(a, a, b);
            Afirmar.Igual(0, Cuenta(b, 19), "All + grupo 5: b ya no está suscrito");

            // Arreglo vacío: añadir = todos los grupos; quitar = ninguno.
            b.CambiarGrupos(null, new byte[0]);
            Barrera(b, b);
            a.Evento(18, 7, new OpcionesEvento { Grupo = 7 });
            Afirmar.Igual(7, (int)b.EsperarEvento(18, 3000)[245], "suscrito a todos");
            b.CambiarGrupos(new byte[0], null);
            Barrera(b, b);
            a.Evento(18, 8, new OpcionesEvento { Grupo = 7 });
            Barrera(a, a, b);
            Afirmar.Igual(0, Cuenta(b, 18), "quitar todos");
            Afirmar.Cierto(!b.LlegaRespuesta(248, 200), "ChangeGroups no tiene respuesta");
        }

        // ------------------------------------------------------------------ I06

        private static void TiposPropiosByteAByte()
        {
            Entorno.Servidor();
            ClientePun[] s = Sala("sala-I06", 2);
            ClientePun a = s[0], b = s[1];
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego);
            int actorK = k.EntrarEnSala("sala-I06", a.VersionApp);
            Afirmar.Igual(3, actorK, "el cliente crudo es el actor 3");
            a.OlvidarEventos();
            b.OlvidarEventos();
            List<object> cargas = new List<object>();
            cargas.Add(TiposPropios.CargaRpc(3001, 11));
            cargas.Add(TiposPropios.CargaRpc(6001, 12));
            // Todas las muestras en un object[], menos Dictionary<string,string[]>: el cliente lo deserializa como
            // Dictionary<string,Array> y ya no sabe volver a serializarlo (limitación suya, no del servidor).
            List<object> todas = PruebasUnitarias.Muestras();
            todas.RemoveAll(x => x is Dictionary<string, string[]>);
            cargas.Add(todas.ToArray());
            int n = 0;
            foreach (bool cif in new bool[] { false, true })
            {
                foreach (object carga in cargas)
                {
                    n++;
                    byte[] esperado = TiposPropios.Serializar(carga);
                    a.Evento(200, carga, new OpcionesEvento { Cifrar = cif });
                    // Cliente real: lo deserializa con sus tipos y, al volver a serializarlo, salen los mismos bytes.
                    EventData e = b.EsperarEvento(200, 5000);
                    Afirmar.BytesIguales(esperado, TiposPropios.Serializar(e[245]), "carga " + n + " en el cliente real" + (cif ? " (cifrada)" : ""));
                    // Cliente crudo: los bytes del valor 245 tal cual salen del servidor.
                    EventoCrudo ec = k.EsperarEvento(200, 5000);
                    Afirmar.BytesIguales(esperado, ec.Parametros[245].Copiar(), "carga " + n + " en el cable" + (cif ? " (llegó cifrada; al crudo va en claro)" : ""));
                    Afirmar.Igual(1, ec.Parametros[254].ComoInt(), "254 en el cable");
                    Afirmar.Igual(2, ec.Parametros.Count, "el reenvío lleva solo 245 y 254");
                }
            }
            Console.WriteLine("     I06: " + n + " cargas (hasta " + TiposPropios.Serializar(cargas[2]).Length + " B) idénticas en el cliente real y en el cable");
        }

        // ------------------------------------------------------------------ I07

        private static Hashtable Rpc(int viewId, string metodo)
        {
            Hashtable h = new Hashtable();
            h[(byte)0] = viewId;
            h[(byte)2] = 123;
            h[(byte)3] = metodo;
            return h;
        }

        private static void Cache()
        {
            Entorno.Servidor(o => o.TopeJugadoresPorSala = 8);
            OpcionesSala os = Opciones();
            os.MaxJugadores = 0;
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-I07", os).ReturnCode, "crear");
            ClientePun b = Entorno.Cliente("B");
            Afirmar.Igual((short)0, b.UnirseSala("sala-I07", 0, null).ReturnCode, "b entra");
            a.OlvidarEventos();

            // Entre conexiones distintas el orden de llegada al servidor no está garantizado: barreras entre emisores.
            a.Evento(200, Rpc(1001, "Uno"), new OpcionesEvento { Cache = 4, Cifrar = true });
            a.Evento(200, Rpc(1002, "Dos"), new OpcionesEvento { Cache = 4 });
            Barrera(a, a, b);
            b.Evento(23, "datos de nivel", new OpcionesEvento { Cache = 5, Receptores = 1, Cifrar = true });
            Barrera(b, a, b);
            Hashtable inst = new Hashtable();
            inst[(byte)7] = 77;
            inst[(byte)0] = "prefab";
            a.Evento(202, inst, new OpcionesEvento { Cache = 4 });
            b.EsperarEvento(e => e.Code == 200 && (int)((Hashtable)e[245])[(byte)0] == 1001, 3000, "RPC 1001");
            // Quitar por contenido: OpCleanRpcBuffer(view) = 200 + {0: viewID} + RemoveFromRoomCache (NetworkingPeer.cs:2676-2684).
            a.Evento(200, new Hashtable { { (byte)0, 1001 } }, new OpcionesEvento { Cache = 6 });
            Barrera(a, a, b);
            Afirmar.Igual(0, b.Eventos(e => e.Code == 200 && ((Hashtable)e[245]).Count == 1).Count, "RemoveFromRoomCache no se reenvía");

            ClientePun c = Entorno.Cliente("C");
            Afirmar.Igual((short)0, c.UnirseSala("sala-I07", 0, null).ReturnCode, "c entra");
            Barrera(a, c);
            List<EventData> llegados = c.Eventos(e => e.Code != 99);
            string orden = Describir(llegados);
            Afirmar.Igual("200@1:1002 23@2 202@1", orden, "caché que recibe C (orden de llegada, emisor original, sin la 1001)");
            Afirmar.Igual("datos de nivel", (string)llegados[1][245], "datos del evento global");

            // Quitar por emisor: OpRemoveFromServerInstantiationsOfPlayer = 202 + null + destinos [actor].
            a.Evento(202, null, new OpcionesEvento { Cache = 6, Destinos = new int[] { 1 } });
            // Quitar con código 0 y emisor: todo lo de b (no hay nada más que el 23 global).
            ClientePun d = Entorno.Cliente("D");
            Barrera(a, a);
            Afirmar.Igual((short)0, d.UnirseSala("sala-I07", 0, null).ReturnCode, "d entra");
            Barrera(a, d);
            Afirmar.Igual("200@1:1002 23@2", Describir(d.Eventos(e => e.Code != 99 && e.Code != 255)), "caché que recibe D");

            // OpRemoveCompleteCache: código 0 + RemoveFromRoomCache + Receivers MasterClient = todo.
            a.Evento(0, null, new OpcionesEvento { Cache = 6, Receptores = 2 });
            Barrera(a, a);
            ClientePun e2 = Entorno.Cliente("E");
            Afirmar.Igual((short)0, e2.UnirseSala("sala-I07", 0, null).ReturnCode, "e entra");
            Barrera(a, e2);
            Afirmar.Igual("", Describir(e2.Eventos(e => e.Code != 99 && e.Code != 255)), "caché vacía tras quitar todo");
            Afirmar.Igual(0, Entorno.Estado().Salas[0].EventosEnCache, "estado: caché vacía");
        }

        private static string Describir(List<EventData> l)
        {
            List<string> s = new List<string>();
            foreach (EventData e in l)
            {
                string extra = "";
                if (e.Code == 200 && e[245] is Hashtable) extra = ":" + ((Hashtable)e[245])[(byte)0];
                s.Add(e.Code + "@" + e[254] + extra);
            }
            return string.Join(" ", s.ToArray());
        }

        // ------------------------------------------------------------------ I08

        private static void CacheLimpieza()
        {
            foreach (bool limpiar in new bool[] { true, false })
            {
                Entorno.Servidor();
                OpcionesSala os = Opciones();
                os.LimpiarCache = limpiar;
                string nombre = "sala-I08-" + limpiar;
                ClientePun a = Entorno.Cliente("A");
                Afirmar.Igual((short)0, a.CrearSala(nombre, os).ReturnCode, "crear");
                ClientePun b = Entorno.Cliente("B");
                Afirmar.Igual((short)0, b.UnirseSala(nombre, 0, null).ReturnCode, "b entra");
                b.Evento(200, Rpc(2001, "DeB"), new OpcionesEvento { Cache = 4 });
                b.Evento(23, "global de B", new OpcionesEvento { Cache = 5 });
                Barrera(b, a, b); // el orden de la caché es el de llegada al servidor: lo de B, antes que lo de A
                a.Evento(200, Rpc(1001, "DeA"), new OpcionesEvento { Cache = 4 });
                Barrera(a, a, b);
                b.Salir();
                a.EsperarEvento(254, 3000);
                ClientePun c = Entorno.Cliente("C");
                Afirmar.Igual((short)0, c.UnirseSala(nombre, 0, null).ReturnCode, "c entra");
                Afirmar.Igual(3, c.ActorNr, "c es el 3 (el 2 no se reutiliza)");
                Barrera(a, c);
                string esperado = limpiar ? "23@2 200@1:1001" : "200@2:2001 23@2 200@1:1001";
                Afirmar.Igual(esperado, Describir(c.Eventos(e => e.Code != 99)), "caché tras salir B (limpieza " + limpiar + ")");
                Entorno.CerrarTodo();
            }
        }

        // ------------------------------------------------------------------ I09

        private static void Propiedades()
        {
            Entorno.Servidor();
            ClientePun[] s = Sala("sala-I09", 2);
            ClientePun a = s[0], b = s[1];

            // Sin CAS: va a los demás, no al emisor (que ya lo aplicó en local).
            Hashtable cambio = new Hashtable { { "C0", 2 }, { "nuevo", new int[] { 1, 2, 3 } } };
            Afirmar.Igual((short)0, a.PonerPropiedades(0, cambio, null).ReturnCode, "SetProperties de sala");
            EventData e = b.EsperarEvento(253, 3000);
            Afirmar.Igual(0, (int)e[253], "253 = 0 (sala)");
            Afirmar.Igual(2, (int)((Hashtable)e[251])["C0"], "251 con el cambio");
            Afirmar.Igual(1, (int)e[254], "254 emisor");
            Barrera(a, a, b);
            Afirmar.Igual(0, Cuenta(a, 253), "sin CAS el emisor no recibe el evento");

            // Con CAS que casa: a todos, también al emisor.
            Afirmar.Igual((short)0, b.PonerPropiedades(0, new Hashtable { { "C0", 3 } }, new Hashtable { { "C0", 2 } }).ReturnCode, "CAS bien");
            a.EsperarEvento(253, 3000);
            b.EsperarEvento(253, 3000);
            // Con CAS que no casa: error y sin evento.
            Afirmar.Cierto(a.PonerPropiedades(0, new Hashtable { { "C0", 4 } }, new Hashtable { { "C0", 99 } }).ReturnCode != 0, "CAS que no casa debe fallar");
            Barrera(a, a, b);
            Afirmar.Igual(0, Cuenta(a, 253) + Cuenta(b, 253), "sin evento si el CAS falla");

            // null borra; propiedades de actor; el que llega después lo ve todo.
            a.PonerPropiedades(0, new Hashtable { { "nuevo", null } }, null);
            Afirmar.Cierto(((Hashtable)b.EsperarEvento(253, 3000)[251]).ContainsKey("nuevo"), "el borrado viaja con null");
            Afirmar.Igual((short)0, b.PonerPropiedades(2, new Hashtable { { "listo", true } }, null).ReturnCode, "SetProperties de actor");
            EventData ea = a.EsperarEvento(253, 3000);
            Afirmar.Igual(2, (int)ea[253], "253 = actor 2");
            Afirmar.Cierto(a.PonerPropiedades(9, new Hashtable { { "x", 1 } }, null).ReturnCode != 0, "actor inexistente");
            ClientePun c = Entorno.Cliente("C");
            OperationResponse rc = c.UnirseSala("sala-I09", 0, null);
            Hashtable sala = (Hashtable)rc[248];
            Afirmar.Igual(3, (int)sala["C0"], "C0 final para el que entra");
            Afirmar.Cierto(!sala.ContainsKey("nuevo"), "la clave borrada no está");
            Afirmar.Igual(true, (bool)((Hashtable)((Hashtable)rc[249])[2])["listo"], "props de actor para el que entra");

            // Bien conocidas con tipo equivocado: se rechazan (el cliente haría (bool) y reventaría).
            Afirmar.Cierto(a.PonerPropiedades(0, new Hashtable { { (byte)253, 1 } }, null).ReturnCode != 0, "253 de tipo int");
            Afirmar.Cierto(a.PonerPropiedades(0, new Hashtable { { (byte)255, 4 } }, null).ReturnCode != 0, "255 de tipo int");

            // Cerrar la sala: nadie más entra (32764), ni por el maestro ni por el servidor de juego.
            Afirmar.Igual((short)0, a.PonerPropiedades(0, new Hashtable { { (byte)253, false } }, null).ReturnCode, "cerrar");
            Barrera(a, a);
            ClientePun d = Entorno.Cliente("D");
            Afirmar.Igual((short)32764, d.UnirseSala("sala-I09", 0, null).ReturnCode, "cerrada en el maestro");
            d.Desconectar();
            d.DireccionJuego = null;
            Afirmar.Igual((short)32764, d.UnirseEnJuego("sala-I09", 0, null).ReturnCode, "cerrada en el juego");
            d.Desconectar();
            // Abierta otra vez pero con MaxPlayers 3 (hay 3): llena.
            Afirmar.Igual((short)0, a.PonerPropiedades(0, new Hashtable { { (byte)253, true }, { (byte)255, (byte)3 } }, null).ReturnCode, "reabrir con 3");
            Barrera(a, a);
            Afirmar.Igual((short)32765, d.UnirseSala("sala-I09", 0, null).ReturnCode, "llena con MaxPlayers 3");
            EstadoServidor est = Entorno.Estado();
            Afirmar.Igual(3, est.Salas[0].MaxJugadores, "estado: máximo 3");
        }

        // ------------------------------------------------------------------ I10

        private static void ListaSalas()
        {
            Entorno.Servidor();
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("s1", Opciones()).ReturnCode, "s1");
            ClientePun b = Entorno.Cliente("B");
            OpcionesSala oculta = Opciones();
            oculta.Visible = false;
            oculta.Propiedades["C8"] = 2;
            Afirmar.Igual((short)0, b.CrearSala("s2-privada", oculta).ReturnCode, "s2");
            ClientePun c = Entorno.Cliente("C");
            OpcionesSala otra = Opciones();
            otra.Lobby = "DesktopCrossplayVersus";
            Afirmar.Igual((short)0, c.CrearSala("s3-versus", otra).ReturnCode, "s3");

            ClientePun d = Entorno.Cliente("D");
            d.IrAlMaestro();
            Afirmar.Igual((short)0, d.Op(229, new Dictionary<byte, object> { { 213, "DesktopCrossplayCooperative" }, { 212, (byte)2 } }, false).ReturnCode, "JoinLobby");
            Dictionary<byte, object> q = new Dictionary<byte, object>();
            q[213] = "DesktopCrossplayCooperative";
            q[212] = (byte)2;
            q[245] = "C1 = \"DesktopCrossplay\" AND C7 = \"1.0.6\" AND C8 = 1";
            OperationResponse r = d.Op(217, q, false);
            Afirmar.Igual((short)0, r.ReturnCode, "GetGameList");
            Hashtable lista = (Hashtable)r[222];
            Afirmar.Igual(2, lista.Count, "dos salas en el lobby cooperativo (también la oculta)");
            Hashtable s1 = (Hashtable)lista["s1"];
            Afirmar.Igual((byte)4, (byte)s1[(byte)255], "255 byte");
            Afirmar.Igual((byte)1, (byte)s1[(byte)252], "252 byte (jugadores)");
            Afirmar.Igual(true, (bool)s1[(byte)253], "253");
            Afirmar.Igual(true, (bool)s1[(byte)254], "254");
            Afirmar.Igual(1, (int)s1["C0"], "C0 listada");
            Afirmar.Igual("1.0.6", (string)s1["C7"], "C7 listada");
            Afirmar.Cierto(!s1.ContainsKey("no-listada"), "la propiedad no listada no sale");
            Afirmar.Cierto(!s1.ContainsKey((byte)250), "250 no sale en la lista");
            Hashtable s2 = (Hashtable)lista["s2-privada"];
            Afirmar.Igual(false, (bool)s2[(byte)254], "la oculta sale con 254 = false");
            Afirmar.Cierto(!s2.ContainsKey("C8"), "C8 no estaba en las listadas de s2");
            Afirmar.Igual((short)0, d.Op(228, null, false).ReturnCode, "LeaveLobby");

            // La oculta se puede unir por nombre (D8): así entra el invitado por IP.
            d.Desconectar();
            Afirmar.Igual((short)0, d.UnirseSala("s2-privada", 0, null).ReturnCode, "unirse a la oculta por nombre");
        }

        // ------------------------------------------------------------------ I11

        private static void SalirYMaestro()
        {
            Entorno.Servidor();
            ClientePun[] s = Sala("sala-I11", 3);
            ClientePun a = s[0], b = s[1], c = s[2];
            c.Evento(30, null, new OpcionesEvento { Receptores = 2 });
            a.EsperarEvento(30, 3000);

            a.Salir();
            EventData lb = b.EsperarEvento(254, 3000);
            Afirmar.Igual(1, (int)lb[254], "Leave del actor 1");
            Afirmar.Cierto(!lb.Parameters.ContainsKey(203), "sin 203: el cliente recalcula el maestro (§8.1)");
            c.EsperarEvento(254, 3000);
            c.Evento(31, null, new OpcionesEvento { Receptores = 2 });
            b.EsperarEvento(31, 3000);
            Barrera(c, b, c);
            Afirmar.Igual(0, Cuenta(c, 31), "el nuevo maestro es el 2");
            Afirmar.Igual(2, Entorno.Estado().Salas[0].Maestro, "estado: maestro 2");

            // Caída sin Leave: el servidor ve el cierre y avisa.
            b.Peer.StopThread();
            EventData lc = c.EsperarEvento(254, 5000);
            Afirmar.Igual(2, (int)lc[254], "Leave del actor 2 al caerse");
            c.Evento(32, null, new OpcionesEvento { Receptores = 2 });
            c.EsperarEvento(32, 3000);
            c.Salir();
            Thread.Sleep(100);
            Afirmar.Igual(0, Entorno.Estado().Salas.Count, "la sala vacía se borra");
        }

        // ------------------------------------------------------------------ I12

        private static void Errores()
        {
            Entorno.Servidor();
            OpcionesSala dos = Opciones();
            dos.MaxJugadores = 2;
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-I12", dos).ReturnCode, "crear de 2");
            ClientePun b = Entorno.Cliente("B");
            Afirmar.Igual((short)0, b.UnirseSala("sala-I12", 0, null).ReturnCode, "b cabe");
            ClientePun c = Entorno.Cliente("C");
            Afirmar.Igual((short)32765, c.UnirseSala("sala-I12", 0, null).ReturnCode, "llena en el maestro (GameFull)");
            c.Desconectar();
            Afirmar.Igual((short)32765, c.UnirseEnJuego("sala-I12", 0, null).ReturnCode, "llena en el servidor de juego");
            c.Desconectar();
            Afirmar.Igual((short)32758, c.UnirseSala("no-existe", 0, null).ReturnCode, "inexistente en el maestro (GameDoesNotExist)");
            c.Desconectar();
            Afirmar.Igual((short)32758, c.UnirseEnJuego("no-existe", 0, null).ReturnCode, "inexistente en el juego");
            c.Desconectar();
            Afirmar.Igual((short)32766, c.CrearSala("sala-I12", Opciones()).ReturnCode, "nombre repetido (GameIdAlreadyExists)");
            Afirmar.Igual((short)32760, c.Op(225, new Dictionary<byte, object> { { 213, "otro-lobby" }, { 212, (byte)2 } }, false).ReturnCode, "JoinRandom sin salas (NoRandomMatchFound)");
            OperationResponse desconocida = c.Op(219, new Dictionary<byte, object> { { 209, "ruta" } }, false);
            Afirmar.Igual((short)-2, desconocida.ReturnCode, "operación no soportada");
            Afirmar.Cierto(!string.IsNullOrEmpty(desconocida.DebugMessage), "con mensaje de depuración legible");
            // RaiseEvent fuera de sala: -3.
            Afirmar.Igual((short)-3, c.Op(253, new Dictionary<byte, object> { { 244, (byte)1 } }, false).ReturnCode, "RaiseEvent en el maestro");
        }

        // ------------------------------------------------------------------ I13

        private static void CuatroJugadores()
        {
            Entorno.Servidor();
            ClientePun[] s = Sala("sala-I13", 4);
            Afirmar.IntsIguales(new int[] { 1, 2, 3, 4 }, (int[])s[3].UltimoJoinPropio[252], "el cuarto ve a los cuatro");
            s[3].Evento(40, "a todos", new OpcionesEvento { Receptores = 1, Cifrar = true });
            foreach (ClientePun x in s) x.EsperarEvento(40, 3000);
            ClientePun e = Entorno.Cliente("E");
            Afirmar.Igual((short)32765, e.UnirseSala("sala-I13", 0, null).ReturnCode, "el quinto no cabe (MaxPlayers 4)");
            EstadoServidor est = Entorno.Estado();
            Afirmar.Igual(4, est.Salas[0].Jugadores, "estado: 4 jugadores");
            Afirmar.Igual(4, est.ConexionesJuego, "estado: 4 conexiones de juego");
            // 4 clientes × (230 + 227/226 en el maestro + 230 + 227/226 en el juego) + 1 RaiseEvent + 230 y 226 del quinto = 19.
            Afirmar.Igual(19L, est.OperacionesAtendidas, "operaciones contadas");
            Afirmar.Cierto(est.EventosReenviados >= 4 && est.BytesRecibidos > 0 && est.BytesEnviados > 0, "contadores: " + est);
            Console.WriteLine("     I13: " + est);
        }

        // ------------------------------------------------------------------ I14

        private static void Reconexion()
        {
            Entorno.Servidor();
            ClientePun[] s = Sala("sala-I14", 2);
            ClientePun a = s[0], b = s[1];
            b.Salir();
            Afirmar.Igual(2, (int)a.EsperarEvento(254, 3000)[254], "Leave del 2");
            Afirmar.Igual((short)0, b.UnirseSala("sala-I14", 0, null).ReturnCode, "b vuelve");
            Afirmar.Igual(3, b.ActorNr, "número nuevo, sin reutilizar el 2");
            Afirmar.Igual(3, (int)a.EsperarEvento(255, 3000)[254], "Join del 3 en A");
            // Corte brusco y vuelta.
            b.Peer.StopThread();
            Afirmar.Igual(3, (int)a.EsperarEvento(254, 5000)[254], "Leave del 3");
            ClientePun b2 = Entorno.Cliente("B2");
            Afirmar.Igual((short)0, b2.UnirseSala("sala-I14", 0, null).ReturnCode, "otro cliente entra");
            Afirmar.Igual(4, b2.ActorNr, "actor 4");
            b2.Evento(41, 1, new OpcionesEvento { Cifrar = true });
            a.EsperarEvento(41, 3000);
        }

        // ------------------------------------------------------------------ I15

        private static void MensajesGrandes()
        {
            Entorno.Servidor();
            Random r = new Random(15);
            byte[] plano = new byte[300 * 1024];
            r.NextBytes(plano);
            string json = "{\"celdas\":[" + new string('1', 30000) + "]}";
            OpcionesSala os = Opciones();
            os.Propiedades["17"] = plano;
            os.Propiedades["18"] = json;
            Stopwatch sw = Stopwatch.StartNew();
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-I15", os).ReturnCode, "crear con 300 KB de propiedades");
            ClientePun b = Entorno.Cliente("B");
            OperationResponse rb = b.UnirseSala("sala-I15", 0, null);
            Afirmar.Igual((short)0, rb.ReturnCode, "entrar");
            Afirmar.BytesIguales(plano, (byte[])((Hashtable)rb[248])["17"], "propiedad de 300 KB para el que entra");
            Afirmar.Igual(json, (string)((Hashtable)rb[248])["18"], "JSON de 30 KB");
            long tEntrar = sw.ElapsedMilliseconds;

            byte[] grande = new byte[600 * 1024];
            r.NextBytes(grande);
            sw = Stopwatch.StartNew();
            a.Evento(19, grande, new OpcionesEvento { Cifrar = true, Receptores = 1 });
            Afirmar.BytesIguales(grande, (byte[])b.EsperarEvento(19, 10000)[245], "evento de 600 KB cifrado en B");
            Afirmar.BytesIguales(grande, (byte[])a.EsperarEvento(19, 10000)[245], "evento de 600 KB de vuelta al emisor");
            long tEvento = sw.ElapsedMilliseconds;

            byte[] otro = new byte[400 * 1024];
            r.NextBytes(otro);
            Afirmar.Igual((short)0, a.PonerPropiedades(0, new Hashtable { { "20", otro } }, null).ReturnCode, "SetProperties de 400 KB");
            Afirmar.BytesIguales(otro, (byte[])((Hashtable)b.EsperarEvento(253, 10000)[251])["20"], "propiedad de 400 KB en el evento");
            Console.WriteLine("     I15: crear+entrar con 330 KB de propiedades " + tEntrar + " ms; evento de 600 KB cifrado ida y vuelta " + tEvento + " ms");
        }

        // ------------------------------------------------------------------ I16

        private static void AleatoriaYAmigos()
        {
            Entorno.Servidor();
            ClientePun a = Entorno.Cliente("A");
            OpcionesSala os = Opciones();
            os.Propiedades["C0"] = 5;
            Afirmar.Igual((short)0, a.CrearSala("visible", os).ReturnCode, "crear visible");
            ClientePun b = Entorno.Cliente("B");
            OpcionesSala oc = Opciones();
            oc.Visible = false;
            oc.Propiedades["C0"] = 5;
            Afirmar.Igual((short)0, b.CrearSala("oculta", oc).ReturnCode, "crear oculta");

            ClientePun c = Entorno.Cliente("C");
            c.IrAlMaestro();
            Dictionary<byte, object> q = new Dictionary<byte, object>();
            q[248] = new Hashtable { { "C0", 5 }, { (byte)255, (byte)4 } };
            q[213] = "DesktopCrossplayCooperative";
            q[212] = (byte)2;
            q[245] = "C0 = 5";
            OperationResponse r = c.Op(225, q, false);
            Afirmar.Igual((short)0, r.ReturnCode, "JoinRandom");
            Afirmar.Igual("visible", (string)r[255], "elige la visible (Photon no empareja ocultas)");
            Afirmar.Igual("127.0.0.1:" + Entorno.PuertoJuego, (string)r[230], "230");
            q[248] = new Hashtable { { "C0", 6 } };
            Afirmar.Igual((short)32760, c.Op(225, q, false).ReturnCode, "sin coincidencia");
            // Tras JoinRandom, PUN manda 226 al servidor de juego con el nombre recibido.
            c.Desconectar();
            c.DireccionJuego = (string)r[230];
            Afirmar.Igual((short)0, c.UnirseEnJuego("visible", 0, null).ReturnCode, "226 en el juego tras la aleatoria");

            // JoinOrCreate (215 = 1): crea si no existe, entra si existe.
            ClientePun d = Entorno.Cliente("D");
            Afirmar.Igual((short)0, d.UnirseSala("joc", 1, Opciones()).ReturnCode, "JoinOrCreate crea");
            Afirmar.Igual(1, d.ActorNr, "actor 1");
            ClientePun e = Entorno.Cliente("E");
            Afirmar.Igual((short)0, e.UnirseSala("joc", 1, Opciones()).ReturnCode, "JoinOrCreate entra");
            Afirmar.Igual(2, e.ActorNr, "actor 2");

            ClientePun f = Entorno.Cliente("F");
            f.IrAlMaestro();
            OperationResponse ff = f.Op(222, new Dictionary<byte, object> { { 1, new string[] { "amigo1", "amigo2" } } }, false);
            Afirmar.Igual((short)0, ff.ReturnCode, "FindFriends");
            bool[] enLinea = ff[1] as bool[];
            string[] salas = ff[2] as string[];
            Afirmar.Cierto(enLinea != null && salas != null && enLinea.Length == 2 && salas.Length == 2, "bool[] y string[] de la misma longitud (NetworkingPeer.cs:1366-1368)");
            Afirmar.Cierto(!enLinea[0] && !enLinea[1] && salas[0] == "" && salas[1] == "", "«no encontrado»");
        }

        // ------------------------------------------------------------------ I17

        private static void VariasSalas()
        {
            Entorno.Servidor();
            ClientePun[] s1 = Sala("uno", 2);
            ClientePun c = Entorno.Cliente("C");
            Afirmar.Igual((short)0, c.CrearSala("dos", Opciones()).ReturnCode, "dos");
            ClientePun d = Entorno.Cliente("D");
            Afirmar.Igual((short)0, d.UnirseSala("dos", 0, null).ReturnCode, "d en dos");
            Afirmar.Igual(2, d.ActorNr, "la numeración es por sala");
            c.OlvidarEventos();
            s1[0].Evento(42, "sala uno", new OpcionesEvento { Receptores = 1 });
            s1[0].EsperarEvento(42, 3000);
            s1[1].EsperarEvento(42, 3000);
            c.Evento(43, "sala dos", new OpcionesEvento { Receptores = 1 });
            c.EsperarEvento(43, 3000);
            d.EsperarEvento(43, 3000);
            Barrera(c, c, d);
            Barrera(s1[0], s1[0], s1[1]);
            Afirmar.Igual(0, Cuenta(c, 42) + Cuenta(d, 42) + Cuenta(s1[0], 43) + Cuenta(s1[1], 43), "los eventos no cruzan de sala");
            Afirmar.Igual(2, Entorno.Estado().Salas.Count, "dos salas");
        }

        // ------------------------------------------------------------------ I18

        private static void VersionesSeparadas()
        {
            Entorno.Servidor();
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-v1", Opciones()).ReturnCode, "crear con 1.0.6");
            ClientePun b = Entorno.Cliente("B");
            b.VersionApp = "9.9.9_1.81b1";
            b.IrAlMaestro();
            OperationResponse r = b.Op(217, new Dictionary<byte, object> { { 213, "DesktopCrossplayCooperative" }, { 212, (byte)2 }, { 245, "" } }, false);
            Afirmar.Igual(0, ((Hashtable)r[222]).Count, "otra versión no ve la sala");
            b.Desconectar();
            Afirmar.Igual((short)32758, b.UnirseSala("sala-v1", 0, null).ReturnCode, "otra versión no entra");
            ClientePun c = Entorno.Cliente("C");
            Afirmar.Igual((short)0, c.UnirseSala("sala-v1", 0, null).ReturnCode, "la misma versión sí");
        }

        // ------------------------------------------------------------------ I19

        private static void PuertoLibre(int puerto)
        {
            Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                s.Bind(new IPEndPoint(IPAddress.Any, puerto));
                s.Listen(1);
            }
            catch (SocketException e)
            {
                throw new FalloPrueba("el puerto " + puerto + " sigue ocupado tras Detener: " + e.SocketErrorCode);
            }
            finally
            {
                s.Close();
            }
        }

        private static void DetenerLiberaPuertos()
        {
            Servidor srv = Entorno.Servidor();
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-I19", Opciones()).ReturnCode, "crear");
            Stopwatch sw = Stopwatch.StartNew();
            srv.Detener();
            long tDetener = sw.ElapsedMilliseconds;
            Afirmar.Cierto(a.LlegaEstado(StatusCode.Disconnect, 3000), "el cliente debe enterarse del cierre");
            Afirmar.Cierto(!srv.EnMarcha, "EnMarcha = false");
            PuertoLibre(Entorno.PuertoMaestro);
            PuertoLibre(Entorno.PuertoJuego);
            Afirmar.Cierto(tDetener < 3000, "Detener tardó " + tDetener + " ms");
            // Arrancar y parar seguido, con conexiones cada vez (el anfitrión puede rehacer la partida).
            for (int i = 0; i < 5; i++)
            {
                srv = Entorno.Servidor();
                ClientePun x = Entorno.Cliente("X" + i);
                Afirmar.Igual((short)0, x.CrearSala("vuelta-" + i, Opciones()).ReturnCode, "vuelta " + i);
                srv.Detener();
            }
            PuertoLibre(Entorno.PuertoMaestro);
            PuertoLibre(Entorno.PuertoJuego);
            // Puerto ocupado: Iniciar lanza y no deja nada abierto.
            Socket ocupa = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            ocupa.Bind(new IPEndPoint(IPAddress.Any, Entorno.PuertoJuego));
            ocupa.Listen(1);
            try
            {
                Afirmar.Lanza<SocketException>(delegate { Entorno.Servidor(); }, "Iniciar con el puerto de juego ocupado");
            }
            finally
            {
                ocupa.Close();
            }
            PuertoLibre(Entorno.PuertoMaestro);
            // Puerto de juego fuera de rango (65535 + 1): error claro y el maestro no queda abierto.
            Afirmar.Lanza<ArgumentOutOfRangeException>(delegate { Entorno.Servidor(o => { o.PuertoMaestro = 65535; o.PuertoJuego = 0; }); }, "puerto de juego 65536");
            Console.WriteLine("     I19: Detener con una sala abierta tardó " + tDetener + " ms");
        }

        // ------------------------------------------------------------------ I20

        private static void RegistroProtocolo()
        {
            Servidor srv = Entorno.Servidor(o => o.RegistroProtocolo = false);
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-I20", Opciones()).ReturnCode, "crear");
            Afirmar.Igual(0, Entorno.Registro.Cuenta("[protocolo]"), "con el registro de protocolo apagado no hay líneas de protocolo");
            Afirmar.Cierto(Entorno.Registro.Contiene("entra en 'sala-I20'"), "el registro normal sí está");
            srv.RegistroProtocolo = true;
            a.Evento(50, 1, new OpcionesEvento { Receptores = 1 });
            a.EsperarEvento(50, 3000);
            Afirmar.Cierto(Entorno.Registro.Cuenta("[protocolo]") > 0, "encendido en caliente");
            a.Autenticar();
            Afirmar.Cierto(!Entorno.Registro.Contiene(Entorno.AppIdDePrueba), "el AppId nunca aparece en el registro");
            Afirmar.Cierto(Entorno.Registro.Contiene("224=(oculto)"), "el 224 se registra como oculto");
        }
    }
}
