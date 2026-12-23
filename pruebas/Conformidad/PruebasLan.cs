// Pruebas de lo que el servidor añade para el plugin (ServidorLan 1.1): clasificación de redes, filtro de direcciones
// al aceptar y la consulta LAN (op 120) con su cliente ConsultaLan.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using ExitGames.Client.Photon;
using ServidorLan;
using ServidorLan.Gp;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Conformidad
{
    internal static class PruebasLan
    {
        public static void Registrar()
        {
            Programa.Registrar("U12 redes LAN: rangos de bucle, privadas, VPN e internet; IPv4 literal", Redes);
            Programa.Registrar("I22 consulta LAN: versión y nombre del anfitrión, salas con su estado", Consulta);
            Programa.Registrar("I23 consulta LAN: nadie escucha, otro programa, servidor sin consulta, internet", ConsultaFallos);
            Programa.Registrar("I24 filtro de direcciones: fuera de red se corta al aceptar; se puede abrir", FiltroDirecciones);
            Programa.Registrar("I25 red simulada (solo para medir): retardo por trama y parones; apagada no retrasa", RedSimulada);
            Programa.Registrar("I26 consulta LAN: el plazo es total (un servidor que charla sin contestar no lo alarga)", ConsultaPlazoTotal);
            Programa.Registrar("I31 consulta LAN: el filtro del anfitrión manda su marca y cierra = Rechazada; un cierre mudo es otro programa (F1/F2)", ConsultaFiltrada);
            Programa.Registrar("I32 consulta LAN: con el tope de conexiones lleno el cierre es mudo (NoEsPartidaLan) y no sale como rechazo (F1)", ConsultaConTopeLleno);
            Programa.Registrar("I33 consulta LAN a la escucha de juego (puerto + 1): contesta que no es ahí; la del maestro, sí (F7)", ConsultaAlPuertoDeJuego);
            Programa.Registrar("I35 filtro de laboratorio: rechaza lo que llega por 127.0.0.2 salvo lo permitido; 127.0.0.1 entra; apagado no cambia", FiltroDeLaboratorio);
        }

        // ------------------------------------------------------------------ I31, I32 e I33

        /// <summary>
        /// La marca de rechazo del filtro de un ServidorLan tal como viaja (F1/F2, 28-nov): ocho bytes ASCII. Se escribe aquí
        /// tal cual a propósito: es parte del protocolo con los invitados que ya la conocen, no un detalle del servidor.
        /// </summary>
        private static readonly byte[] Marca = Encoding.ASCII.GetBytes("E2LAN:NO");

        /// <summary>Lee de un socket crudo hasta que el otro cierra o corta (o pasan 'ms'): lo que llegó antes y cómo acabó.</summary>
        private static byte[] HastaElCierre(Socket s, int ms, out string fin)
        {
            List<byte> l = new List<byte>();
            byte[] b = new byte[256];
            int limite = Environment.TickCount + ms;
            fin = "plazo";
            while (limite - Environment.TickCount > 0)
            {
                try
                {
                    if (!s.Poll(50000, SelectMode.SelectRead)) continue;
                    int n = s.Receive(b);
                    if (n == 0)
                    {
                        fin = "cierre";
                        break;
                    }
                    for (int i = 0; i < n; i++) l.Add(b[i]);
                }
                catch (SocketException e)
                {
                    fin = e.SocketErrorCode.ToString();
                    break;
                }
            }
            return l.ToArray();
        }

        private static string Hex(byte[] b)
        {
            return b.Length == 0 ? "(nada)" : BitConverter.ToString(b);
        }

        /// <summary>
        /// Filtro de laboratorio: rechaza lo que LLEGA POR una dirección local (127.0.0.2), salvo las remotas permitidas a
        /// mano; lo que llega por 127.0.0.1 (el propio anfitrión) sigue entrando; apagado no cambia nada. Así el
        /// laboratorio mide en el juego la cadena del amigo al que el anfitrión no reconoce (todo llega por el bucle local).
        /// </summary>
        private static void FiltroDeLaboratorio()
        {
            System.Net.IPAddress dos = System.Net.IPAddress.Parse("127.0.0.2");
            Servidor s = Entorno.Servidor(o => { o.SoloRedesPrivadas = true; o.RechazarLlegadasPor = dos; });
            RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.2", Entorno.PuertoMaestro, 3000, "Invitado");
            Afirmar.Igual(ResultadoConsulta.Rechazada, r.Resultado, "por 127.0.0.2, rechazada con su marca: " + r.Detalle);
            Afirmar.Cierto(s.ObtenerEstado().RechazadasPorFiltro.Count >= 1, "el anfitrión la ve en RechazadasPorFiltro");
            r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000, "Anfitrion");
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "por 127.0.0.1 (el anfitrión) entra: " + r.Detalle);
            s.PermitirDireccion(System.Net.IPAddress.Loopback); // «Dejarle entrar» (la remota es 127.0.0.1)
            r = ConsultaLan.Consultar("127.0.0.2", Entorno.PuertoMaestro, 3000, "Invitado");
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "permitida a mano, entra por 127.0.0.2: " + r.Detalle);
            s.FijarDireccionesPermitidas(new System.Net.IPAddress[0]);
            s.RechazarLlegadasPor(null);
            r = ConsultaLan.Consultar("127.0.0.2", Entorno.PuertoMaestro, 3000, "Invitado");
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "apagado, por 127.0.0.2 entra como siempre: " + r.Detalle);
            // Solo hace el filtro más estricto: sin SoloRedesPrivadas no abre nada que estuviera cerrado (ni cierra).
            s = Entorno.Servidor(o => { o.SoloRedesPrivadas = true; o.FiltroParaPruebas = ip => false; o.RechazarLlegadasPor = dos; });
            r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000, "Otro");
            Afirmar.Igual(ResultadoConsulta.Rechazada, r.Resultado, "lo que el filtro normal ya rechaza sigue rechazado: " + r.Detalle);
        }

        private static void ConsultaFiltrada()
        {
            // C1 (revisión de las fases 2 y 3, 28-nov): con SoloRedesPrivadas, el Nucleo ACEPTA la conexión de quien no
            // reconoce y la cierra. Si la consulta lo da por «ahí contesta otro programa», el invitado se va a cambiar la
            // dirección justo cuando el anfitrión podía dejarle entrar.
            // CAMBIO DE REQUISITO (F1/F2 de la verificación de los arreglos, 28-nov, decisión del coordinador): antes de
            // cerrar, el filtro manda una marca corta y fija (la de arriba) y SOLO esa marca es Rechazada. Un cierre sin un
            // byte vuelve a ser NoEsPartidaLan: también lo hacen el tope de conexiones lleno (I32) y cualquier programa
            // ajeno que acepta y cierra, y a ninguno de los dos se le arregla nada con «dejarle entrar».
            Afirmar.BytesIguales(Marca, ParConsulta.MarcaRechazo, "la marca del servidor es la del protocolo (los invitados ya la conocen)");
            Entorno.Servidor(o => { o.SoloRedesPrivadas = true; o.FiltroParaPruebas = ip => false; });
            for (int i = 1; i <= 5; i++)
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000, "Invitado");
                Afirmar.Igual(ResultadoConsulta.Rechazada, r.Resultado, "intento " + i + ", cortada por el filtro real: " + r.Detalle);
                Afirmar.Cierto(!r.RespondioPhoton, "no habló Photon (" + i + ")");
                Afirmar.Cierto(r.Milisegundos < 2000, "al momento (" + r.Milisegundos + " ms)");
            }

            // La marca llega entera y detrás un cierre ordenado, llegue el inicio antes (A) o después (B) de que el filtro la
            // mande. MEDIDO el 28-nov en este PC: cerrando sin más, en A el inicio sin leer hace que Windows corte con RST y
            // el invitado pierde la marca (20 de 20), y en B el inicio llega a un socket ya cerrado (20 de 20 perdidas).
            for (int i = 0; i < 20; i++)
            {
                bool tarde = i % 2 == 1;
                ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro);
                if (tarde) Thread.Sleep(150); // B: la marca ya salió cuando llega el inicio
                k.EnviarBytes(ClienteCrudo.TramaInicio());
                if (!tarde) Thread.Sleep(150); // A: el inicio está en el servidor sin leer cuando se mira
                string fin;
                byte[] llego = HastaElCierre(k.S, 3000, out fin);
                string que = (tarde ? "B" : "A") + " " + i + ": llegó " + Hex(llego) + " y luego " + fin;
                Afirmar.BytesIguales(Marca, llego, que);
                Afirmar.Igual("cierre", fin, que + " (un RST puede borrar la marca antes de leerla)");
                k.Dispose();
            }

            // Un cliente de Photon de verdad (el del juego) que recibe la marca solo falla la conexión: son menos bytes que
            // una cabecera (9), así que nunca lee una longitud de ella (SocketTcp.ReceiveLoop) y cae como con un corte.
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Cierto(a.Peer.Connect(a.Maestro, string.Empty), "Connect del cliente real");
            Afirmar.Cierto(a.LlegaEstado(StatusCode.DisconnectByServer, 3000), "el cliente real cae con DisconnectByServer: " + string.Join(",", a.Estados().ConvertAll(x => x.ToString()).ToArray()) + " (" + a.UltimaDepuracion() + ")");
            Afirmar.Cierto(a.LlegaEstado(StatusCode.Disconnect, 3000), "y se desconecta");
            Afirmar.Cierto(!a.Estados().Contains(StatusCode.Connect), "sin llegar nunca a Connect");

            EstadoServidor e = Entorno.Estado();
            Afirmar.Cierto(e.RechazadasPorFiltro.Count == 1 && e.RechazadasPorFiltro[0].Veces >= 26, "el anfitrión lo apunta para dejarle entrar (" + (e.RechazadasPorFiltro.Count > 0 ? e.RechazadasPorFiltro[0].Veces : 0) + " veces)");
            Afirmar.Igual(0L, e.ConexionesAceptadas, "nadie entró");

            // F2 (CAMBIO DE REQUISITO, ver arriba): cualquier programa que conecta y corta sin mandar ni un byte, con cierre
            // ordenado o con RST, es «ahí contesta otro programa… comprueba la dirección y el puerto».
            int p;
            TcpListener l = Falso(s => { }, out p);
            try
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "acepta y cierra: " + r.Detalle);
                Afirmar.Cierto(!r.RespondioPhoton, "acepta y cierra: no habló Photon");
            }
            finally { l.Stop(); }
            l = Falso(s => { LeerAlgo(s, 2000); s.LingerState = new LingerOption(true, 0); }, out p);
            try
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "lee el inicio y corta con RST: " + r.Detalle);
            }
            finally { l.Stop(); }

            // La marca es la marca entera: lo que empieza igual y sigue distinto, o se corta a medias, es otro programa. Y un
            // programa que mande la marca exacta se toma por un filtro (es lo que la consulta sabe leer).
            l = Falso(s => { LeerAlgo(s, 2000); s.Send(Encoding.ASCII.GetBytes("E2LAN:SI")); Thread.Sleep(100); }, out p);
            try
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "casi la marca: " + r.Detalle);
            }
            finally { l.Stop(); }
            l = Falso(s => { LeerAlgo(s, 2000); s.Send(Encoding.ASCII.GetBytes("E2LA")); Thread.Sleep(100); }, out p);
            try
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "media marca y cierra: " + r.Detalle);
            }
            finally { l.Stop(); }
            l = Falso(s => { LeerAlgo(s, 2000); s.Send(Marca); s.Shutdown(SocketShutdown.Send); Thread.Sleep(300); }, out p);
            try
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.Rechazada, r.Resultado, "la marca entera, de quien sea: " + r.Detalle);
            }
            finally { l.Stop(); }

            // Con algún byte antes del corte ya no es un rechazo: contestó algo (otro programa u otra versión).
            l = Falso(s => { LeerAlgo(s, 2000); s.Send(new byte[] { 0xFB, 0, 0 }); Thread.Sleep(100); }, out p);
            try
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "media trama y cierra: " + r.Detalle);
                Afirmar.Cierto(!r.RespondioPhoton, "no llegó a contestar el inicio");
            }
            finally { l.Stop(); }
            l = Falso(delegate (Socket s)
            {
                LeerAlgo(s, 2000); // inicio
                s.Send(ClienteCrudo.Trama(1, new byte[0], 0));
                LeerAlgo(s, 2000); // op 120
                s.LingerState = new LingerOption(true, 0);
            }, out p);
            try
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "contesta al inicio y corta: " + r.Detalle);
                Afirmar.Cierto(r.RespondioPhoton, "sí habló Photon");
            }
            finally { l.Stop(); }
        }

        private static void ConsultaConTopeLleno()
        {
            // F1 (verificación de los arreglos, 28-nov): el anfitrión admite al invitado, pero el tope de conexiones está
            // lleno (MaximoConexiones, el cupo de otros equipos o el de una dirección: Nucleo.Aceptar). Ese cierre es mudo a
            // propósito (decisión del coordinador; caso conocido en SERVIDOR.md): no es «no te deja entrar», porque el
            // anfitrión no tiene a quién dejar entrar ni le sale ninguna fila de rechazo.
            Entorno.Servidor(o => o.MaximoConexiones = 0); // como con las 32 ya abiertas
            for (int i = 1; i <= 3; i++)
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000, "Invitado");
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "intento " + i + " con el tope lleno: " + r.Detalle);
                Afirmar.Cierto(!r.RespondioPhoton, "no habló Photon (" + i + ")");
            }
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro);
            k.EnviarBytes(ClienteCrudo.TramaInicio());
            string fin;
            byte[] llego = HastaElCierre(k.S, 3000, out fin);
            Afirmar.Igual(0, llego.Length, "el tope no manda la marca: llegó " + Hex(llego) + " y luego " + fin);
            Afirmar.Cierto(fin != "plazo", "pero cierra enseguida");
            Afirmar.Cierto(Entorno.Registro.Esperar("tope de 0 conexiones", 2000), "el registro dice por qué");
            EstadoServidor e = Entorno.Estado();
            Afirmar.Igual(0, e.RechazadasPorFiltro.Count, "no sale como «NO SE DEJÓ ENTRAR A …» en el anfitrión");
            Afirmar.Cierto(e.ConexionesRechazadas >= 4, "cuentan como rechazadas: " + e.ConexionesRechazadas);
        }

        private static void ConsultaAlPuertoDeJuego()
        {
            // F7 (verificación de los arreglos, 28-nov): el invitado escribe el puerto de juego (el del anfitrión + 1). Antes
            // la escucha de juego atendía la op 120 como el maestro y el invitado seguía como si fuera la partida.
            Entorno.Servidor(o =>
            {
                o.VersionJuego = "1.0.6";
                o.VersionMod = "0.1.0";
                o.NombreAnfitrion = "Anfitriona";
            });
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("0_anfitriona-R1", OpcionesConEstado(40)).ReturnCode, "una partida en marcha");
            RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoJuego, 3000, "Invitado");
            Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "la escucha de juego: " + r.Detalle);
            Afirmar.Cierto(r.Info == null, "sin datos de la partida");
            Afirmar.Cierto(r.EscuchaDeJuego && r.RespondioPhoton, "se sabe que es la escucha de juego de un ServidorLan, no otra versión del mod");
            r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000, "Invitado");
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "el maestro sí: " + r.Detalle);
            Afirmar.Igual(1, r.Info.Salas.Count, "con su sala");
            // Desde otro equipo: la de juego no se anota como «te está esperando» (no busca la partida donde está).
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego, IPAddress.Parse("127.0.0.2"));
            k.Iniciar();
            k.EnviarOp(ParConsulta.Operacion, new ParametrosGp().Poner(ParConsulta.NombreQuienPregunta, ValorGp.DeString("Bea")));
            RespuestaCruda rc = k.EsperarRespuesta(ParConsulta.Operacion, 3000);
            Afirmar.Igual(ParConsulta.CodigoEscuchaDeJuego, rc.Retorno, "la de juego no contesta Ok a la op 120");
            Afirmar.Igual(0, Entorno.Estado().ConsultasDeOtros.Count, "ni la anota");
        }

        // ------------------------------------------------------------------ I26

        private static void ConsultaPlazoTotal()
        {
            // Contesta al inicio justo antes del plazo y luego manda eventos sin parar, nunca la respuesta a la op 120:
            // con un plazo por lectura, la consulta no acabaría mientras siga hablando (revisión del 27-nov, hallazgo 3).
            int p;
            TcpListener l = Falso(delegate (Socket s)
            {
                LeerAlgo(s, 2000); // inicio
                Thread.Sleep(500);
                s.Send(ClienteCrudo.Trama(1, new byte[0], 0));
                int fin = Environment.TickCount + 5000;
                while (Environment.TickCount < fin)
                {
                    Thread.Sleep(150);
                    try { s.Send(ClienteCrudo.Trama(4, MensajesGp.Evento(200, new ParametrosGp()), 0)); }
                    catch (SocketException) { return; }
                }
            }, out p);
            try
            {
                RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", p, 1000);
                Afirmar.Igual(ResultadoConsulta.SinRespuesta, r.Resultado, "charla sin contestar: " + r.Detalle);
                Afirmar.Cierto(r.RespondioPhoton, "sí contestó al inicio");
                Afirmar.Cierto(r.Milisegundos < 1800, "el plazo de 1000 ms es para toda la consulta (" + r.Milisegundos + " ms)");
            }
            finally { l.Stop(); }
        }

        // ------------------------------------------------------------------ I25

        private static long Latencia(ClientePun emisor, ClientePun receptor, int codigo)
        {
            receptor.OlvidarEventos();
            Stopwatch sw = Stopwatch.StartNew();
            emisor.Evento((byte)codigo, "latencia", new OpcionesEvento());
            receptor.EsperarEvento((byte)codigo, 5000);
            return sw.ElapsedMilliseconds;
        }

        private static void RedSimulada()
        {
            Servidor srv = Entorno.Servidor();
            OpcionesSala os = new OpcionesSala();
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala("sala-I25", os).ReturnCode, "crear");
            ClientePun b = Entorno.Cliente("B");
            Afirmar.Igual((short)0, b.UnirseSala("sala-I25", 0, null).ReturnCode, "b entra");
            long sin = Latencia(a, b, 40);
            Afirmar.Cierto(sin < 120, "apagada: el evento llega enseguida (" + sin + " ms)");
            srv.SimularRed(150, 0);
            long con = Latencia(a, b, 41);
            Afirmar.Cierto(con >= 140 && con < 1500, "con 150 ms de retardo: " + con + " ms");
            srv.SimularRed(0, 1.0);
            long paron = Latencia(a, b, 42);
            Afirmar.Cierto(paron >= 280, "con pérdida 1,0 cada trama espera un parón de 300 ms: " + paron + " ms");
            EstadoServidor e = srv.ObtenerEstado();
            Afirmar.Cierto(e.ParonesSimulados >= 1, "parones contados: " + e.ParonesSimulados);
            Afirmar.Igual(0, e.SimulacionRetardoMs, "retardo vigente");
            Afirmar.Igual(1.0, e.SimulacionPerdida, "pérdida vigente");
            srv.SimularRed(0, 0);
            long otraVez = Latencia(a, b, 43);
            Afirmar.Cierto(otraVez < 400, "apagada otra vez (el primero puede esperar un parón ya empezado): " + otraVez + " ms");
            long ultima = Latencia(a, b, 44);
            Afirmar.Cierto(ultima < 120, "y sin parones: " + ultima + " ms");
        }

        // ------------------------------------------------------------------ U12

        private static void Redes()
        {
            string[,] casos =
            {
                { "127.0.0.1", "BucleLocal" }, { "127.255.255.254", "BucleLocal" },
                { "10.0.0.1", "Privada" }, { "10.147.17.5", "Privada" }, { "172.16.0.1", "Privada" }, { "172.31.255.255", "Privada" },
                { "172.15.0.1", "Publica" }, { "172.32.0.1", "Publica" }, { "192.168.1.20", "Privada" }, { "192.169.0.1", "Publica" },
                { "169.254.10.10", "EnlaceLocal" }, { "100.64.0.1", "Tailscale" }, { "100.127.255.254", "Tailscale" },
                { "100.63.255.255", "Publica" }, { "100.128.0.0", "Publica" }, { "26.12.34.56", "Radmin" }, { "25.1.2.3", "Hamachi" },
                { "8.8.8.8", "Publica" }, { "0.0.0.0", "NoValida" }, { "255.255.255.255", "NoValida" }, { "224.0.0.1", "NoValida" },
            };
            for (int i = 0; i < casos.GetLength(0); i++)
            {
                IPAddress ip;
                Afirmar.Cierto(RedesLan.IntentarLeerIPv4(casos[i, 0], out ip), "lee " + casos[i, 0]);
                Afirmar.Igual(casos[i, 1], RedesLan.Clasificar(ip).ToString(), casos[i, 0]);
                bool permitida = casos[i, 1] != "Publica" && casos[i, 1] != "NoValida";
                Afirmar.Igual(permitida, RedesLan.EsPermitida(ip), "permitida " + casos[i, 0]);
            }
            Afirmar.Igual(TipoRed.BucleLocal, RedesLan.Clasificar(IPAddress.IPv6Loopback), "::1");
            Afirmar.Igual(TipoRed.NoValida, RedesLan.Clasificar(IPAddress.Parse("fe80::1")), "IPv6 de enlace");
            Afirmar.Igual(TipoRed.NoValida, RedesLan.Clasificar(null), "null");
            foreach (string mala in new string[] { "", "1.2.3", "1.2.3.4.5", "256.1.1.1", "1..2.3", "a.b.c.d", "1.2.3.4 ", "localhost", "-1.2.3.4", "1.2.3.0004", "100.64.1.2:5055" })
            {
                IPAddress ip;
                Afirmar.Cierto(!RedesLan.IntentarLeerIPv4(mala, out ip), "no es IPv4 literal: '" + mala + "'");
            }
            Afirmar.Cierto(RedesLan.EsRangoDeVpn(TipoRed.Tailscale) && RedesLan.EsRangoDeVpn(TipoRed.Radmin) && RedesLan.EsRangoDeVpn(TipoRed.Hamachi), "rangos de VPN");
            Afirmar.Cierto(!RedesLan.EsRangoDeVpn(TipoRed.Privada), "ZeroTier no se reconoce por rango");
        }

        // ------------------------------------------------------------------ I22

        private static OpcionesSala OpcionesConEstado(int estado)
        {
            OpcionesSala o = new OpcionesSala();
            o.Propiedades["C0"] = 1;
            o.Propiedades["C1"] = "DesktopCrossplay";
            o.Propiedades["C2"] = estado;
            o.Propiedades["C3"] = 1;
            o.Propiedades["C5"] = "anfitriona";
            o.Propiedades["C7"] = "1.0.6";
            o.Propiedades["2"] = 0;
            o.Propiedades["12"] = "Text.Clave.De.Prueba";
            o.ListadasEnLobby = new string[] { "C0", "C1", "C2", "C3", "C5", "C7", "2", "12" };
            o.Visible = false; // privada: la consulta la enseña igual (D8)
            return o;
        }

        private static RespuestaConsulta Consultar()
        {
            return ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000);
        }

        private static void Consulta()
        {
            Servidor srv = Entorno.Servidor(o =>
            {
                o.VersionJuego = "1.0.6";
                o.VersionMod = "0.1.0";
                o.NombreAnfitrion = "Anfitriona";
            });
            RespuestaConsulta r = Consultar();
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "sin salas: " + r.Detalle);
            Afirmar.Cierto(r.RespondioPhoton, "respondió Photon");
            Afirmar.Igual(ParConsulta.Formato, r.Info.Formato, "formato");
            Afirmar.Igual("1.0.6", r.Info.VersionJuego, "versión del juego del anfitrión");
            Afirmar.Igual("0.1.0", r.Info.VersionMod, "versión del mod del anfitrión");
            Afirmar.Igual("Anfitriona", r.Info.NombreAnfitrion, "nombre del anfitrión");
            Afirmar.Igual(Servidor.Version, r.Info.VersionServidor, "versión del servidor");
            Afirmar.Igual(4, r.Info.TopeJugadores, "tope");
            Afirmar.Igual(0, r.Info.Salas.Count, "aún no hay partida");
            Afirmar.Cierto(r.Milisegundos < 2000, "la consulta en local tarda poco (" + r.Milisegundos + " ms)");

            ClientePun a = Entorno.Cliente("A");
            OpcionesSala os = OpcionesConEstado(13);
            os.MaxJugadores = 2;
            Afirmar.Igual((short)0, a.CrearSala("0_anfitriona-R1", os).ReturnCode, "crear");
            r = Consultar();
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "con sala");
            Afirmar.Igual(1, r.Info.Salas.Count, "una sala");
            SalaConsultada s = r.Info.Salas[0];
            Afirmar.Igual("0_anfitriona-R1", s.Nombre, "nombre");
            Afirmar.Igual("DesktopCrossplayCooperative", s.Lobby, "lobby");
            Afirmar.Igual(1, s.Jugadores, "jugadores");
            Afirmar.Igual(2, s.Maximo, "máximo");
            Afirmar.Igual(true, s.Abierta, "abierta");
            Afirmar.Igual(false, s.Visible, "privada");
            Afirmar.Igual("1.0.6_1.81b1", s.VersionApp, "versión de app de la sala");
            Afirmar.Igual(13, s.EstadoJuego, "C2");
            Afirmar.Igual(1, s.Prision, "C3");
            Afirmar.Igual(0, s.TipoPartida, "«2»");
            Afirmar.Igual("Text.Clave.De.Prueba", s.ClavePrision, "«12»");
            Afirmar.Igual("anfitriona", s.NombreAnfitrionSala, "C5");
            Afirmar.Cierto(!s.Llena, "no llena");

            // El maestro cambia el estado (como GlobalStart al llegar a IN_LEVEL): la consulta ve el valor nuevo.
            Afirmar.Igual((short)0, a.PonerPropiedades(0, new Hashtable { { "C2", 40 } }, null).ReturnCode, "C2 = 40");
            ClientePun b = Entorno.Cliente("B");
            b.VersionApp = "9.9.9_1.81b1";
            r = Consultar();
            Afirmar.Igual(40, r.Info.Salas[0].EstadoJuego, "C2 al día");
            // Otra versión: la consulta enseña la sala igual (decide el invitado), aunque PUN no la vea (S9).
            Afirmar.Igual((short)32758, b.UnirseSala("0_anfitriona-R1", 0, null).ReturnCode, "otra versión no entra");
            ClientePun c = Entorno.Cliente("C");
            Afirmar.Igual((short)0, c.UnirseSala("0_anfitriona-R1", 0, null).ReturnCode, "c entra");
            r = Consultar();
            Afirmar.Igual(2, r.Info.Salas[0].Jugadores, "dos dentro");
            Afirmar.Cierto(r.Info.Salas[0].Llena, "llena (2 de 2)");

            srv.NombreAnfitrion = "Otro nombre";
            r = Consultar();
            Afirmar.Igual("Otro nombre", r.Info.NombreAnfitrion, "nombre cambiado en marcha");
            Afirmar.Cierto(Entorno.Estado().ConsultasAtendidas >= 5, "contador de consultas: " + Entorno.Estado().ConsultasAtendidas);
            // La consulta no deja rastro en las salas ni autentica a nadie.
            Afirmar.Igual(1, Entorno.Estado().Salas.Count, "sigue habiendo una sala");
            Afirmar.Cierto(!Entorno.Registro.Contiene("Text.Clave.De.Prueba"), "el registro no lleva contenidos de propiedades");
        }

        // ------------------------------------------------------------------ I23

        private static int PuertoLibre()
        {
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int p = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return p;
        }

        /// <summary>Un «servidor» que acepta una conexión y hace lo que diga el delegado con ella.</summary>
        private static TcpListener Falso(Action<Socket> conducta, out int puerto)
        {
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            puerto = ((IPEndPoint)l.LocalEndpoint).Port;
            Thread h = new Thread(delegate ()
            {
                try
                {
                    Socket s = l.AcceptSocket();
                    try { conducta(s); }
                    finally { s.Close(); }
                }
                catch (Exception) { }
            });
            h.IsBackground = true;
            h.Start();
            return l;
        }

        private static void LeerAlgo(Socket s, int ms)
        {
            byte[] b = new byte[4096];
            int fin = Environment.TickCount + ms;
            while (Environment.TickCount < fin)
            {
                if (s.Poll(50000, SelectMode.SelectRead))
                {
                    if (s.Receive(b) <= 0) return;
                    return;
                }
            }
        }

        private static void ConsultaFallos()
        {
            // 1) Nadie escucha: rechazada al momento (el PC está, la partida no).
            int libre = PuertoLibre();
            RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", libre, 3000);
            Afirmar.Igual(ResultadoConsulta.Rechazada, r.Resultado, "puerto sin nadie: " + r.Detalle);
            Afirmar.Cierto(r.Milisegundos < 2500, "rechazo rápido (" + r.Milisegundos + " ms)");

            // 2) Otro programa (HTTP): no es una partida LAN.
            int p;
            TcpListener l = Falso(s => { LeerAlgo(s, 2000); s.Send(Encoding.ASCII.GetBytes("HTTP/1.1 400 Bad Request\r\n\r\n")); }, out p);
            try
            {
                r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "HTTP: " + r.Detalle);
                Afirmar.Cierto(!r.RespondioPhoton, "HTTP no es Photon");
            }
            finally { l.Stop(); }

            // 3) Acepta y calla: sin respuesta en el plazo.
            l = Falso(s => Thread.Sleep(3000), out p);
            try
            {
                r = ConsultaLan.Consultar("127.0.0.1", p, 600);
                Afirmar.Igual(ResultadoConsulta.SinRespuesta, r.Resultado, "mudo: " + r.Detalle);
                Afirmar.Cierto(r.Milisegundos < 2000, "respeta el plazo (" + r.Milisegundos + " ms)");
            }
            finally { l.Stop(); }

            // 4) Un Photon que no conoce la op 120 (ServidorLan 1.0, otra versión del mod): contesta -2.
            l = Falso(delegate (Socket s)
            {
                LeerAlgo(s, 2000); // inicio
                s.Send(ClienteCrudo.Trama(1, new byte[0], 0));
                LeerAlgo(s, 2000); // op 120
                s.Send(ClienteCrudo.Trama(3, MensajesGp.Respuesta(120, -2, "operación 120 no soportada por ServidorLan", null), 0));
                Thread.Sleep(200);
            }, out p);
            try
            {
                r = ConsultaLan.Consultar("127.0.0.1", p, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "servidor sin consulta: " + r.Detalle);
                Afirmar.Cierto(r.Detalle.Contains("-2"), "el detalle lleva el código: " + r.Detalle);
                Afirmar.Cierto(r.RespondioPhoton, "contestó Photon: es otra versión, no otro programa");
            }
            finally { l.Stop(); }

            // 5) Lo que no es una IPv4 utilizable (TipoRed.NoValida) ni se intenta conectar.
            // CAMBIO DE REQUISITO (R7, orden del dueño, 27-nov-2026): antes "8.8.8.8" (rango público) también daba
            // DireccionNoValida; ahora una dirección de rango público se consulta como cualquier otra, porque una VPN puede
            // usar cualquier rango. El aviso de «dirección rara» lo pone el plugin.
            foreach (string mala in new string[] { "999.1.1.1", "localhost", "", "0.0.0.0", "224.0.0.1", "255.255.255.255" })
            {
                r = ConsultaLan.Consultar(mala, 5055, 3000);
                Afirmar.Igual(ResultadoConsulta.DireccionNoValida, r.Resultado, "dirección '" + mala + "'");
            }
            r = ConsultaLan.Consultar("127.0.0.1", 0, 3000);
            Afirmar.Igual(ResultadoConsulta.DireccionNoValida, r.Resultado, "puerto 0");
            // 192.0.2.1 es de rango público (TEST-NET-1, RFC 5737: reservado para documentación, nadie contesta): se consulta.
            r = ConsultaLan.Consultar("192.0.2.1", 5055, 500);
            Afirmar.Igual(TipoRed.Publica, RedesLan.Clasificar(IPAddress.Parse("192.0.2.1")), "192.0.2.1 es de rango público");
            Afirmar.Cierto(r.Resultado == ResultadoConsulta.SinRespuesta || r.Resultado == ResultadoConsulta.Rechazada, "rango público: consulta normal, no DireccionNoValida: " + r.Resultado + " (" + r.Detalle + ")");
            Afirmar.Cierto(r.Milisegundos < 2000, "en su plazo (" + r.Milisegundos + " ms)");
        }

        // ------------------------------------------------------------------ I24

        private static void FiltroDirecciones()
        {
            // Por defecto (SoloRedesPrivadas = true con RedesLan.EsPermitida): 127.0.0.1 entra.
            Entorno.Servidor();
            Afirmar.Igual(ResultadoConsulta.Ok, Consultar().Resultado, "bucle local admitido por defecto");
            Afirmar.Igual(0L, Entorno.Estado().ConexionesFueraDeRed, "nadie fuera de red");

            // Con un filtro que no admite nada: la conexión se corta al aceptarla, sin llegar a hablar Photon.
            // CAMBIO DE REQUISITO (C1 de la revisión de las fases 2 y 3, 28-nov, decisión del coordinador): antes esto daba
            // NoEsPartidaLan («ahí contesta otro programa»); ahora es Rechazada, que el invitado ve como «NO TE DEJA ENTRAR»
            // con «Probar otra vez» (DISENO-PANEL.md, fila «No le dejan»). Desde F1/F2 (verificación de los arreglos, 28-nov)
            // lo es porque el filtro manda su marca de rechazo antes de cerrar, ya no por cerrar sin un byte: el cierre mudo
            // volvió a ser NoEsPartidaLan (I31, I32). Aquí el corte es del filtro, así que sigue siendo Rechazada.
            Entorno.Servidor(o => o.FiltroParaPruebas = ip => false);
            RespuestaConsulta r = Consultar();
            Afirmar.Igual(ResultadoConsulta.Rechazada, r.Resultado, "cortada al aceptar: " + r.Detalle);
            Afirmar.Cierto(Entorno.Registro.Esperar("conexión rechazada desde 127.0.0.1", 2000), "el registro dice por qué");
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Lanza<Exception>(delegate { a.IrAlMaestro(); }, "un cliente de PUN tampoco entra");
            EstadoServidor e = Entorno.Estado();
            Afirmar.Cierto(e.ConexionesFueraDeRed >= 2, "fuera de red contadas: " + e.ConexionesFueraDeRed);
            Afirmar.Igual(e.ConexionesFueraDeRed, e.ConexionesRechazadas, "son rechazadas");
            Afirmar.Igual(0L, e.ConexionesAceptadas, "ninguna aceptada");

            // Abierto a propósito: el filtro no se aplica.
            Entorno.Servidor(o => { o.FiltroParaPruebas = ip => false; o.SoloRedesPrivadas = false; });
            Afirmar.Igual(ResultadoConsulta.Ok, Consultar().Resultado, "SoloRedesPrivadas = false acepta");
            Afirmar.Igual(0L, Entorno.Estado().ConexionesFueraDeRed, "sin rechazos");
        }
    }
}
