// Maltrato: basura, tramas enormes, tramas a medias, cortes, clientes que no leen, demasiadas conexiones.
// En cada caso el servidor corta solo a ese cliente y los demás siguen jugando.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using ExitGames.Client.Photon;
using ServidorLan;
using ServidorLan.Cripto;
using ServidorLan.Gp;

namespace Conformidad
{
    internal static class PruebasMaltrato
    {
        public static void Registrar()
        {
            Programa.Registrar("M01 basura (HTTP, bytes al azar): se corta solo a ese cliente", Basura);
            Programa.Registrar("M02 trama enorme o con longitud imposible: corte inmediato", TramaEnorme);
            Programa.Registrar("M03 trama a medias y silencio: corte por plazo, sin bloquear a nadie", TramaAMedias);
            Programa.Registrar("M04 corte brusco (RST) a mitad de trama dentro de una sala", CorteBrusco);
            Programa.Registrar("M05 inactividad: corte por plazo; quien hace ping sigue", Inactividad);
            Programa.Registrar("M06 tope de conexiones", TopeConexiones);
            Programa.Registrar("M07 operación mal formada: error -2 y la conexión sigue", OperacionMalFormada);
            Programa.Registrar("M08 cifrado sin claves o roto; DH a mano", CifradoRoto);
            Programa.Registrar("M09 cliente que no lee: se le corta y los demás siguen", ClienteQueNoLee);
            Programa.Registrar("M10 operación antes del inicio; ping crudo con hora", AntesDelInicio);
            Programa.Registrar("M11 propiedades y eventos hostiles: rechazados sin bloquear a nadie", PropiedadesHostiles);
            Programa.Registrar("M12 cabeceras de 10 MB sin datos no reservan 10 MB cada una", CabecerasSinDatos);
        }

        private static void PropiedadesHostiles()
        {
            Entorno.Servidor();
            ClientePun[] par = ParVivo("sala-M11");
            ClientePun a = par[0], b = par[1];
            // 30000 claves en un SetProperties: antes, ~10^9 comparaciones con el cerrojo global tomado.
            ExitGames.Client.Photon.Hashtable muchas = new ExitGames.Client.Photon.Hashtable();
            for (int i = 0; i < 30000; i++) muchas["k" + i] = i;
            Stopwatch sw = Stopwatch.StartNew();
            Afirmar.Igual((short)-2, a.PonerPropiedades(0, muchas, null).ReturnCode, "30000 claves se rechazan");
            Afirmar.Cierto(sw.ElapsedMilliseconds < 2000, "rechazo en " + sw.ElapsedMilliseconds + " ms");
            SiguenVivos(par);
            // Bien conocidas a null (el cliente haría (byte)null) y de actor con tipo equivocado.
            Afirmar.Igual((short)-2, a.PonerPropiedades(0, new ExitGames.Client.Photon.Hashtable { { (byte)255, null } }, null).ReturnCode, "255 = null");
            Afirmar.Igual((short)-2, a.PonerPropiedades(0, new ExitGames.Client.Photon.Hashtable { { (byte)253, null } }, null).ReturnCode, "253 = null");
            Afirmar.Igual((short)-2, b.PonerPropiedades(2, new ExitGames.Client.Photon.Hashtable { { (byte)254, 1 } }, null).ReturnCode, "actor 254 = int");
            Afirmar.Igual((short)-2, b.PonerPropiedades(2, new ExitGames.Client.Photon.Hashtable { { (byte)255, 7 } }, null).ReturnCode, "actor 255 = int");
            Afirmar.Igual((short)0, b.PonerPropiedades(2, new ExitGames.Client.Photon.Hashtable { { (byte)255, "apodo" } }, null).ReturnCode, "actor 255 = string sí");
            // Eventos con códigos del servidor: un 254 haría creer a todos que el emisor se fue.
            foreach (byte codigo in new byte[] { 254, 255, 253, 230, 212 })
            {
                OperationResponse r = a.Op(253, new Dictionary<byte, object> { { 244, codigo }, { 254, 1 } }, false);
                Afirmar.Igual((short)-2, r.ReturnCode, "RaiseEvent con código " + codigo);
            }
            Barrera(a, a, b);
            Afirmar.Igual(0, b.Eventos(e => e.Code >= 212 && e.Code != 255).Count, "ningún evento reservado llega a los demás");
            // Entrar con propiedades de actor mal tipadas: rechazado y la sala no gana un fantasma.
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego);
            k.Iniciar();
            k.EnviarOp(230, new ParametrosGp().Poner(220, ValorGp.DeString(a.VersionApp)));
            k.EsperarRespuesta(230, 3000);
            EscritorGp props = new EscritorGp(16);
            props.CabeceraHashtable(1);
            props.ValorByte(254);
            props.ValorInt(1);
            k.EnviarOp(226, new ParametrosGp().Poner(255, ValorGp.DeString("sala-M11")).Poner(249, ValorGp.De(props.ToArray())));
            Afirmar.Igual((short)-2, k.EsperarRespuesta(226, 3000).Retorno, "JoinGame con 254 = int");
            Afirmar.Igual(2, Entorno.Estado().Salas[0].Jugadores, "sin actor fantasma");
            SiguenVivos(par);
        }

        private static void Barrera(ClientePun emisor, params ClientePun[] todos)
        {
            int id = Interlocked.Increment(ref seq) + 100000;
            emisor.Evento(99, id, new OpcionesEvento { Receptores = 1 });
            foreach (ClientePun c in todos) c.EsperarEvento(e => e.Code == 99 && e[245] is int && (int)e[245] == id, 5000, "la barrera " + id);
        }

        private static void CabecerasSinDatos()
        {
            Entorno.Servidor();
            GC.Collect();
            long antes = GC.GetTotalMemory(true);
            List<ClienteCrudo> l = new List<ClienteCrudo>();
            for (int i = 0; i < 20; i++)
            {
                ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego);
                k.Iniciar();
                byte[] cab = new byte[9];
                cab[0] = 0xFB;
                EscritorGp.PonerInt(cab, 1, 10 * 1024 * 1024);
                cab[7] = 0xF3;
                cab[8] = 2;
                k.EnviarBytes(cab);
                l.Add(k);
            }
            Thread.Sleep(500);
            long despues = GC.GetTotalMemory(false);
            long crecimiento = despues - antes;
            Console.WriteLine("     M12: 20 cabeceras de 10 MB sin datos: +" + (crecimiento / 1024) + " KB en el proceso");
            Afirmar.Cierto(crecimiento < 50L * 1024 * 1024, "20 cabeceras de 10 MB hicieron crecer la memoria " + (crecimiento / (1024 * 1024)) + " MB");
            Afirmar.Igual(20, Entorno.Estado().ConexionesJuego, "las 20 siguen abiertas esperando datos");
        }

        private static ClientePun[] ParVivo(string sala)
        {
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala(sala, new OpcionesSala()).ReturnCode, "crear");
            ClientePun b = Entorno.Cliente("B");
            Afirmar.Igual((short)0, b.UnirseSala(sala, 0, null).ReturnCode, "b entra");
            a.OlvidarEventos();
            return new ClientePun[] { a, b };
        }

        private static int seq;

        private static void SiguenVivos(ClientePun[] par)
        {
            int id = Interlocked.Increment(ref seq);
            par[0].Evento(60, id, new OpcionesEvento { Cifrar = true });
            par[1].EsperarEvento(e => e.Code == 60 && (int)e[245] == id, 3000, "el evento de vida " + id);
        }

        private static void Basura()
        {
            Entorno.Servidor();
            ClientePun[] par = ParVivo("sala-M01");
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro);
            k.EnviarBytes(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: x\r\n\r\n"));
            Afirmar.Cierto(k.CerradaPorServidor(2000), "HTTP debe cerrarse");
            Random r = new Random(1);
            for (int i = 0; i < 20; i++)
            {
                ClienteCrudo g = Entorno.Crudo(i % 2 == 0 ? Entorno.PuertoMaestro : Entorno.PuertoJuego);
                if (i % 3 == 0) g.Iniciar();
                byte[] b = new byte[r.Next(1, 2000)];
                r.NextBytes(b);
                if (i % 4 == 0) b[0] = 0xFB; // parece una trama
                try { g.EnviarBytes(b); }
                catch (SocketException) { }
                g.Dispose();
            }
            SiguenVivos(par);
            Thread.Sleep(200);
            EstadoServidor e = Entorno.Estado();
            Afirmar.Cierto(e.ErroresProtocolo > 0, "los errores se cuentan");
            Afirmar.Igual(1, e.Salas.Count, "la sala sigue");
            Afirmar.Igual(2, e.Salas[0].Jugadores, "con sus dos jugadores");
        }

        private static void TramaEnorme()
        {
            Entorno.Servidor();
            ClientePun[] par = ParVivo("sala-M02");
            foreach (int longitud in new int[] { 0x7FFFFFFF, -5, 3, 8, 10 * 1024 * 1024 + 1 })
            {
                ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego);
                k.Iniciar();
                byte[] cab = new byte[9];
                cab[0] = 0xFB;
                EscritorGp.PonerInt(cab, 1, longitud);
                cab[5] = 0;
                cab[6] = 1;
                cab[7] = 0xF3;
                cab[8] = 2;
                Stopwatch sw = Stopwatch.StartNew();
                k.EnviarBytes(cab);
                Afirmar.Cierto(k.CerradaPorServidor(2000), "longitud " + longitud + " debe cerrar");
                Afirmar.Cierto(sw.ElapsedMilliseconds < 1500, "longitud " + longitud + ": cierre en " + sw.ElapsedMilliseconds + " ms");
            }
            SiguenVivos(par);
            Afirmar.Cierto(Entorno.Registro.Esperar("trama con longitud no admitida", 1000), "motivo en el registro");
        }

        private static void TramaAMedias()
        {
            Entorno.Servidor(o => o.SegundosTramaIncompleta = 2);
            ClientePun[] par = ParVivo("sala-M03");
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego);
            k.Iniciar();
            byte[] media = new byte[9 + 10];
            media[0] = 0xFB;
            EscritorGp.PonerInt(media, 1, 300);
            media[7] = 0xF3;
            media[8] = 2;
            k.EnviarBytes(media);
            Stopwatch sw = Stopwatch.StartNew();
            // Mientras ese se queda a medias, los demás siguen intercambiando.
            for (int i = 0; i < 5; i++) SiguenVivos(par);
            Afirmar.Cierto(k.CerradaPorServidor(5000), "la trama a medias debe acabar en cierre");
            long t = sw.ElapsedMilliseconds;
            Afirmar.Cierto(t >= 1000 && t < 4500, "cierre por plazo de 2 s, medido " + t + " ms");
            Afirmar.Cierto(Entorno.Registro.Esperar("trama incompleta", 1000), "motivo en el registro");
            Console.WriteLine("     M03: cierre de la trama a medias a los " + t + " ms (plazo 2 s)");
        }

        private static void CorteBrusco()
        {
            Entorno.Servidor();
            ClientePun[] par = ParVivo("sala-M04");
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego);
            int actor = k.EntrarEnSala("sala-M04", par[0].VersionApp);
            par[0].EsperarEvento(e => e.Code == 255 && (int)e[254] == actor, 3000, "Join del crudo");
            byte[] media = new byte[9 + 50];
            media[0] = 0xFB;
            EscritorGp.PonerInt(media, 1, 500);
            media[7] = 0xF3;
            media[8] = 2;
            k.EnviarBytes(media);
            k.S.LingerState = new LingerOption(true, 0); // Close manda RST
            k.S.Close();
            EventData salida = par[0].EsperarEvento(e => e.Code == 254 && (int)e[254] == actor, 3000, "Leave del crudo cortado");
            Afirmar.Cierto(salida != null, "Leave");
            SiguenVivos(par);
        }

        private static void Inactividad()
        {
            Entorno.Servidor(o => o.SegundosInactividad = 2);
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro);
            ClientePun a = Entorno.Cliente("A");
            a.IrAlMaestro();
            Stopwatch sw = Stopwatch.StartNew();
            Afirmar.Cierto(k.CerradaPorServidor(5000), "el mudo debe cerrarse");
            long t = sw.ElapsedMilliseconds;
            Afirmar.Cierto(t < 4500, "cierre por inactividad en " + t + " ms");
            Thread.Sleep(1500);
            Afirmar.Cierto(!a.Estados().Contains(StatusCodeDesconexion()), "el cliente que hace ping no se corta");
            Afirmar.Igual((short)0, a.Op(229, null, false).ReturnCode, "sigue atendido tras 3,5 s");
            Console.WriteLine("     M05: cierre del cliente mudo a los " + t + " ms (plazo 2 s)");
        }

        private static ExitGames.Client.Photon.StatusCode StatusCodeDesconexion()
        {
            return ExitGames.Client.Photon.StatusCode.Disconnect;
        }

        private static void TopeConexiones()
        {
            Entorno.Servidor(o => o.MaximoConexiones = 6);
            List<ClienteCrudo> l = new List<ClienteCrudo>();
            for (int i = 0; i < 10; i++) l.Add(Entorno.Crudo(Entorno.PuertoMaestro));
            Thread.Sleep(300);
            int cerradas = 0;
            foreach (ClienteCrudo k in l)
            {
                if (k.CerradaPorServidor(100)) cerradas++;
            }
            Afirmar.Igual(4, cerradas, "con tope 6, se cierran 4 de 10");
            Afirmar.Cierto(Entorno.Estado().ConexionesRechazadas >= 4, "rechazadas contadas");
            foreach (ClienteCrudo k in l) k.Dispose();
            Thread.Sleep(300);
            ClientePun a = Entorno.Cliente("A");
            a.IrAlMaestro();
        }

        private static void OperacionMalFormada()
        {
            Entorno.Servidor();
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro);
            k.Iniciar();
            k.EnviarOp(230, new ParametrosGp().Poner(220, ValorGp.DeString("1.0.6_1.81b1")));
            Afirmar.Igual((short)0, k.EsperarRespuesta(230, 3000).Retorno, "Authenticate");
            // Cadena que anuncia 16 bytes y trae 3.
            byte[] cuerpo = { 229, 0, 1, 0xFE, 0x73, 0, 16, (byte)'a', (byte)'b', (byte)'c' };
            k.EnviarBytes(ClienteCrudo.Trama(2, cuerpo, 0));
            RespuestaCruda r = k.EsperarRespuesta(229, 3000);
            Afirmar.Igual((short)-2, r.Retorno, "petición truncada");
            // Tipo desconocido.
            byte[] cuerpo2 = { 229, 0, 1, 0xFE, 0x01, 1, 2, 3 };
            k.EnviarBytes(ClienteCrudo.Trama(2, cuerpo2, 0));
            Afirmar.Igual((short)-2, k.EsperarRespuesta(229, 3000).Retorno, "tipo desconocido");
            // Parámetro bien conocido con tipo equivocado (255 como int en JoinGame): -2, no excepción.
            k.EnviarOp(226, new ParametrosGp().Poner(255, ValorGp.DeInt(5)));
            Afirmar.Cierto(k.EsperarRespuesta(226, 3000).Retorno != 0, "nombre de sala de tipo int");
            // Y la conexión sigue viva.
            k.EnviarOp(229, null);
            Afirmar.Igual((short)0, k.EsperarRespuesta(229, 3000).Retorno, "la conexión sigue");
        }

        private static void CifradoRoto()
        {
            Entorno.Servidor();
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro);
            k.Iniciar();
            byte[] basura = new byte[32];
            new Random(2).NextBytes(basura);
            k.EnviarBytes(ClienteCrudo.Trama(0x82, basura, 0));
            Afirmar.Cierto(k.CerradaPorServidor(2000), "cifrado sin claves debe cerrar");

            // Intercambio de claves a mano con la aritmética propia, y luego un bloque cifrado roto.
            ClienteCrudo k2 = Entorno.Crudo(Entorno.PuertoMaestro);
            k2.Iniciar();
            CifradoCarga.ParDh mio = CifradoCarga.NuevoPar();
            EscritorGp e = new EscritorGp(120);
            e.ValorBytes(mio.ClavePublica);
            EscritorGp op = new EscritorGp(128);
            op.Byte(0);
            new ParametrosGp().Poner(1, ValorGp.De(e.ToArray())).Escribir(op);
            k2.EnviarBytes(ClienteCrudo.Trama(6, op.ToArray(), 0));
            TramaCruda t = null;
            for (int i = 0; i < 5 && (t == null || t.EsPing); i++) t = k2.Leer(3000);
            Afirmar.Cierto(t != null && t.Tipo == 7 && !t.Cifrada, "respuesta interna 7 en claro");
            RespuestaCruda rr = ClienteCrudo.LeerRespuesta(t.Cuerpo);
            Afirmar.Igual((short)0, rr.Retorno, "InitEncryption");
            CifradoCarga c = CifradoCarga.Derivar(mio, rr.Parametros[1].ComoBytes());
            Afirmar.Cierto(c != null, "clave del servidor válida");
            // Una operación cifrada de verdad: Authenticate.
            EscritorGp a = new EscritorGp(64);
            a.Byte(230);
            new ParametrosGp().Poner(220, ValorGp.DeString("1.0.6_1.81b1")).Escribir(a);
            byte[] plano = a.ToArray();
            k2.EnviarBytes(ClienteCrudo.Trama(0x82, c.Cifrar(plano, 0, plano.Length), 0));
            TramaCruda tr = null;
            for (int i = 0; i < 5 && (tr == null || tr.EsPing); i++) tr = k2.Leer(3000);
            Afirmar.Cierto(tr != null && tr.Tipo == 3 && tr.Cifrada, "la respuesta a una petición cifrada va cifrada");
            RespuestaCruda ra = ClienteCrudo.LeerRespuesta(c.Descifrar(tr.Cuerpo, 0, tr.Cuerpo.Length));
            Afirmar.Igual((byte)230, ra.Codigo, "op 230");
            Afirmar.Igual((short)0, ra.Retorno, "Authenticate cifrada a mano");
            // Ahora un bloque que no descifra (relleno roto).
            k2.EnviarBytes(ClienteCrudo.Trama(0x82, basura, 0));
            Afirmar.Cierto(k2.CerradaPorServidor(2000), "bloque roto debe cerrar");
            // Clave pública no válida: el servidor contesta con error y no corta.
            ClienteCrudo k3 = Entorno.Crudo(Entorno.PuertoMaestro);
            k3.Iniciar();
            EscritorGp e3 = new EscritorGp(16);
            e3.ValorBytes(new byte[] { 1 });
            EscritorGp op3 = new EscritorGp(32);
            op3.Byte(0);
            new ParametrosGp().Poner(1, ValorGp.De(e3.ToArray())).Escribir(op3);
            k3.EnviarBytes(ClienteCrudo.Trama(6, op3.ToArray(), 0));
            TramaCruda t3 = null;
            for (int i = 0; i < 5 && (t3 == null || t3.EsPing); i++) t3 = k3.Leer(3000);
            Afirmar.Cierto(t3 != null && t3.Tipo == 7 && ClienteCrudo.LeerRespuesta(t3.Cuerpo).Retorno != 0, "clave 1 rechazada con ReturnCode ≠ 0");
            Afirmar.Cierto(!k3.CerradaPorServidor(300), "y sin cortar");
        }

        private static void ClienteQueNoLee()
        {
            // El tope cuenta lo pendiente de enviar a cada cliente: una ráfaga mayor que el tope también corta a uno
            // que sí lee (medido: 40 × 200 KB de golpe con tope de 2 MB cortó a los dos). Aquí el que lee va al día
            // (se espera cada evento antes de mandar el siguiente) y el otro no lee nada.
            Entorno.Servidor(o => o.MaximoBytesEnCola = 3 * 1024 * 1024);
            ClientePun[] par = ParVivo("sala-M09");
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego);
            k.S.ReceiveBufferSize = 4096;
            int actor = k.EntrarEnSala("sala-M09", par[0].VersionApp);
            par[0].EsperarEvento(e => e.Code == 255 && (int)e[254] == actor, 3000, "Join del que no lee");
            byte[] carga = new byte[200 * 1024];
            Stopwatch sw = Stopwatch.StartNew();
            int enviados = 0;
            bool cortado = false;
            for (int i = 0; i < 80 && !cortado; i++)
            {
                carga[0] = (byte)i;
                par[0].Evento(61, carga, new OpcionesEvento());
                par[1].EsperarEvento(e => e.Code == 61 && ((byte[])e[245])[0] == (byte)i, 10000, "evento grande " + i);
                enviados++;
                cortado = par[0].LlegaEvento(e => e.Code == 254 && (int)e[254] == actor, 0);
            }
            par[0].EsperarEvento(e => e.Code == 254 && (int)e[254] == actor, 10000, "Leave del que no lee");
            long t = sw.ElapsedMilliseconds;
            Afirmar.Cierto(enviados < 80, "el que no lee debía cortarse antes de 80 eventos de 200 KB con tope de 3 MB");
            Afirmar.Cierto(Entorno.Registro.Esperar("el cliente no lee", 1000), "motivo en el registro");
            SiguenVivos(par);
            Console.WriteLine("     M09: el que no lee, cortado tras " + enviados + " eventos de 200 KB (" + t + " ms); el que lee los recibió todos");
        }

        private static void AntesDelInicio()
        {
            Entorno.Servidor();
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro);
            k.EnviarOp(230, new ParametrosGp().Poner(220, ValorGp.DeString("x")));
            Afirmar.Cierto(k.CerradaPorServidor(2000), "operación antes del inicio");
            // Ping sin trama antes y después del inicio: 9 bytes F0 + hora + eco.
            ClienteCrudo p = Entorno.Crudo(Entorno.PuertoJuego);
            byte[] ping = new byte[5];
            ping[0] = 0xF0;
            EscritorGp.PonerInt(ping, 1, 123456789);
            p.EnviarBytes(ping);
            TramaCruda t = p.Leer(3000);
            Afirmar.Cierto(t != null && t.EsPing, "respuesta de ping");
            Afirmar.Igual(123456789, t.Eco, "eco del reloj del cliente");
            Afirmar.Cierto(Math.Abs(t.HoraServidor - Environment.TickCount) < 1000, "hora del servidor = reloj común (TickCount)");
            p.Iniciar();
            p.EnviarBytes(ping);
            TramaCruda t2 = p.Leer(3000);
            Afirmar.Cierto(t2 != null && t2.EsPing && t2.Eco == 123456789, "ping tras el inicio");
        }
    }
}
