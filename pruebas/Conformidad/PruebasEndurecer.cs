// Endurecimiento tras la revisión del 27-nov-2026 (R1-R6 de HALLAZGOS.txt; allí se llaman S1-S6, que no son los supuestos
// S1-S15 de SERVIDOR.md): topes de bytes, bucles acotados dentro del cerrojo, Entrar atómico, cadenas que no se pueden
// volver a codificar, reparto de conexiones por dirección y plazo total de la consulta LAN.
// Cada prueba falló antes de su arreglo y pasa después (SERVIDOR.md, «Cómo verificar»).
// Los «otros equipos» salen de 127.0.0.2, 127.0.0.3…: para el servidor no son el anfitrión (127.0.0.1).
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

namespace Conformidad
{
    internal static class PruebasEndurecer
    {
        public static void Registrar()
        {
            Programa.Registrar("M13 R1 tope de bytes de propiedades por sala (sala, actores, crear, entrar)", BytesPorSala);
            Programa.Registrar("M14 R1 tope global de las salas sin el anfitrión; la suya no se frena", BytesGlobales);
            Programa.Registrar("M20 R1 la consulta LAN y la lista 217 no copian propiedades listadas enormes", LobbyGrande);
            Programa.Registrar("M15 R2 destinos (252) enormes contra la caché: -2 sin congelar las demás salas", DestinosContraCache);
            Programa.Registrar("M16 R2 claves de propiedad largas y casi iguales: tope de longitud y búsqueda lineal", ClavesLargas);
            Programa.Registrar("M17 R2 filtro de caché, grupos, 250 y JoinRandom: bucles acotados con el cerrojo tomado", OtrosBucles);
            Programa.Registrar("M18 R3 userId que no cabe al volver a escribirlo: sin actor fantasma, los demás entran", UserIdQueNoCabe);
            Programa.Registrar("U13 R3 Entrar es atómico: si falla a medias no deja actor fantasma ni sala vacía", EntrarAtomico);
            Programa.Registrar("I27 R4 nombre, lobby, versión o 250 que no caben: la consulta LAN y la lista 217 siguen", CadenasQueNoCaben);
            Programa.Registrar("M19 R5 conexiones por dirección: un equipo no llena el servidor; el anfitrión siempre entra", RepartoPorDireccion);
            Programa.Registrar("I28 R6 consulta LAN contra un servidor falso con respuestas enormes: acaba en el plazo", ConsultaContraFalso);
            Programa.Registrar("I29 R7 filtro con cualquier VPN: local de confianza, permitidas a mano y rechazos anotados", FiltroCualquierVpn);
            Programa.Registrar("I30 R7 consultas LAN de otros equipos anotadas, con nombre limpio y acotado", ConsultasAnotadas);
            Programa.Registrar("I34 F8 consulta LAN: la respuesta más grande de un ServidorLan cabe en su tope de trama, y el tope no admite mucho más", RespuestaMasGrande);
        }

        private const int MB = 1024 * 1024;
        private const string Version = "1.0.6_1.81b1";

        // ------------------------------------------------------------------ ayudas

        private static IPAddress Ip(string s)
        {
            return IPAddress.Parse(s);
        }

        /// <summary>Cliente crudo ya iniciado y autenticado en el puerto de juego, que sale de 'origen'.</summary>
        private static ClienteCrudo Autenticado(string origen)
        {
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego, Ip(origen));
            k.Iniciar();
            Afirmar.Igual((short)0, Op(k, 230, new ParametrosGp().Poner(220, ValorGp.DeString(Version))).Retorno, "Authenticate desde " + origen);
            return k;
        }

        private static RespuestaCruda Op(ClienteCrudo k, byte op, ParametrosGp p)
        {
            k.EnviarOp(op, p);
            return k.EsperarRespuesta(op, 15000);
        }

        private static ParametrosGp P(byte clave, ValorGp v)
        {
            return new ParametrosGp().Poner(clave, v);
        }

        private static ValorGp Texto(string s)
        {
            return ValorGp.DeString(s);
        }

        /// <summary>byte[] de n bytes con su tipo (78).</summary>
        private static ValorGp Bytes(int n, byte relleno)
        {
            byte[] b = new byte[n];
            for (int i = 0; i < b.Length; i++) b[i] = relleno;
            EscritorGp e = new EscritorGp(n + 8);
            e.ValorBytes(b);
            return ValorGp.De(e.ToArray());
        }

        /// <summary>Hashtable (68) con pares clave/valor: la clave es string o byte; el valor, un ValorGp ya escrito.</summary>
        private static ValorGp Tabla(params object[] claveValor)
        {
            EscritorGp e = new EscritorGp(64);
            e.CabeceraHashtable(claveValor.Length / 2);
            for (int i = 0; i < claveValor.Length; i += 2)
            {
                object k = claveValor[i];
                if (k is byte) e.ValorByte((byte)k);
                else e.ValorString((string)k);
                e.Crudo((ValorGp)claveValor[i + 1]);
            }
            return ValorGp.De(e.ToArray());
        }

        /// <summary>int[] en la forma 6E (cuenta de 32 bits), que el servidor también acepta.</summary>
        private static ValorGp Ints6E(int n, int valor)
        {
            byte[] b = new byte[5 + 4 * n];
            b[0] = TipoGp.Ints;
            EscritorGp.PonerInt(b, 1, n);
            for (int i = 0; i < n; i++) EscritorGp.PonerInt(b, 5 + 4 * i, valor);
            return ValorGp.De(b);
        }

        private static ValorGp Cadenas(string[] v)
        {
            EscritorGp e = new EscritorGp(64);
            e.ValorStrings(v);
            return ValorGp.De(e.ToArray());
        }

        /// <summary>Un evento All del propio emisor: cuando vuelve, el servidor ya atendió todo lo anterior de esa conexión.</summary>
        private static void Barrera(ClienteCrudo k)
        {
            k.EnviarOp(253, P(244, ValorGp.DeByte(10)).Poner(246, ValorGp.DeByte(1)));
            k.EsperarEvento(10, 20000);
        }

        private static RespuestaCruda PonerProps(ClienteCrudo k, int actor, ValorGp tabla)
        {
            ParametrosGp p = P(251, tabla);
            if (actor > 0) p.Poner(254, ValorGp.DeInt(actor));
            return Op(k, 252, p);
        }

        private static EstadoSala SalaDe(string nombre)
        {
            foreach (EstadoSala s in Entorno.Estado().Salas)
            {
                if (s.Nombre == nombre) return s;
            }
            return null;
        }

        private static string Mensaje(RespuestaCruda r)
        {
            return r.Depuracion.EsTipo(TipoGp.String) ? r.Depuracion.ComoString() : "";
        }

        private static ClientePun[] ParVivo(string sala)
        {
            ClientePun a = Entorno.Cliente("A");
            Afirmar.Igual((short)0, a.CrearSala(sala, new OpcionesSala()).ReturnCode, "crear " + sala);
            ClientePun b = Entorno.Cliente("B");
            Afirmar.Igual((short)0, b.UnirseSala(sala, 0, null).ReturnCode, "b entra en " + sala);
            a.OlvidarEventos();
            return new ClientePun[] { a, b };
        }

        /// <summary>Lo peor que tarda un evento de A a B durante 'ms': mide si algo tiene el cerrojo tomado en ese rato.</summary>
        private static long PeorLatencia(ClientePun[] par, int ms)
        {
            long peor = 0;
            Stopwatch total = Stopwatch.StartNew();
            while (total.ElapsedMilliseconds < ms)
            {
                peor = Math.Max(peor, SiguenVivos(par, 20000));
                Thread.Sleep(20);
            }
            return peor;
        }

        private static int seq;

        /// <summary>Un evento de A llega a B en el plazo: la partida legítima sigue. Devuelve lo que tardó.</summary>
        private static long SiguenVivos(ClientePun[] par, int ms)
        {
            int id = Interlocked.Increment(ref seq) + 500000;
            Stopwatch sw = Stopwatch.StartNew();
            par[0].Evento(60, id, new OpcionesEvento { Cifrar = true });
            par[1].EsperarEvento(e => e.Code == 60 && (int)e[245] == id, ms, "el evento de vida " + id);
            return sw.ElapsedMilliseconds;
        }

        // ------------------------------------------------------------------ M13 (R1)

        private static void BytesPorSala()
        {
            Entorno.Servidor();
            ClientePun[] par = ParVivo("sala-M13-vivos");
            long tope = new OpcionesServidor().MaximoBytesPropiedadesPorSala;
            ClienteCrudo k = Autenticado("127.0.0.2");
            RespuestaCruda r = Op(k, 227, P(255, Texto("sala-M13")));
            Afirmar.Igual((short)0, r.Retorno, "crear sala-M13");
            int actor = r.Parametros[254].ComoInt();

            // Una clave nueva de 1 MB por operación: cada una pasa el tope de claves (1 de 1000); el de bytes las corta.
            int aceptadas = 0, rechazadas = 0;
            for (int i = 0; i < 8; i++)
            {
                RespuestaCruda rp = PonerProps(k, 0, Tabla("k" + i, Bytes(MB, (byte)i)));
                if (rp.Retorno == 0)
                {
                    Afirmar.Igual(0, rechazadas, "tras el primer rechazo no se acepta ninguna más");
                    aceptadas++;
                }
                else
                {
                    Afirmar.Igual((short)-2, rp.Retorno, "SetProperties " + i + " pasa el tope");
                    rechazadas++;
                }
            }
            EstadoSala es = SalaDe("sala-M13");
            Console.WriteLine("     M13: " + aceptadas + " de 8 propiedades de 1 MB aceptadas; la sala guarda " + es.BytesPropiedades + " B (tope " + tope + ")");
            Afirmar.Igual(3, aceptadas, "con el tope por defecto (4 MB) caben 3 propiedades de 1 MB");
            Afirmar.Cierto(es.BytesPropiedades <= tope, "la sala guarda " + es.BytesPropiedades + " B, más que el tope " + tope);

            // Con la sala casi llena, reemplazar por lo mismo y borrar se aceptan siempre (una partida no se queda atascada).
            Afirmar.Igual((short)0, PonerProps(k, 0, Tabla("k0", Bytes(MB, 9))).Retorno, "reemplazar con el mismo tamaño");
            Afirmar.Igual((short)0, PonerProps(k, 0, Tabla("k2", ValorGp.NuloGp)).Retorno, "borrar k2");

            // Las propiedades de los actores cuentan para su sala: con ~2 MB en la sala, 3 MB en el actor no caben, 1 MB sí.
            Afirmar.Igual((short)-2, PonerProps(k, actor, Tabla("a", Bytes(3 * MB, 1))).Retorno, "3 MB en el actor pasan el tope de la sala");
            Afirmar.Igual((short)0, PonerProps(k, actor, Tabla("a", Bytes(MB, 1))).Retorno, "1 MB en el actor sí cabe");

            // Entrar con 249 grande: -2 y sin actor fantasma.
            ClienteCrudo k2 = Autenticado("127.0.0.3");
            RespuestaCruda rj = Op(k2, 226, P(255, Texto("sala-M13")).Poner(249, Tabla((byte)255, Texto("x"), "grande", Bytes(2 * MB, 2))));
            Afirmar.Igual((short)-2, rj.Retorno, "JoinGame con 2 MB en 249 y la sala con 3 MB");
            Afirmar.Igual(1, SalaDe("sala-M13").Jugadores, "sin actor de más");

            // Crear con 248 de 5 MB: -2 y la sala no queda creada.
            ClienteCrudo k3 = Autenticado("127.0.0.4");
            RespuestaCruda rc = Op(k3, 227, P(255, Texto("sala-M13-b")).Poner(248, Tabla("a", Bytes(3 * MB, 3), "b", Bytes(2 * MB, 4))));
            Afirmar.Igual((short)-2, rc.Retorno, "CreateGame con 5 MB en 248");
            Afirmar.Cierto(SalaDe("sala-M13-b") == null, "la sala de 5 MB no se creó");
            Afirmar.Cierto(Mensaje(rc).Contains("bytes"), "el mensaje dice qué pasó: '" + Mensaje(rc) + "'");
            SiguenVivos(par, 3000);
        }

        // ------------------------------------------------------------------ M14 (R1)

        private static void BytesGlobales()
        {
            Entorno.Servidor(o => o.MaximoBytesSalasSinAnfitrion = 6 * MB);
            ClientePun[] par = ParVivo("sala-M14-vivos");
            // Dos equipos de la red, cada uno con su sala, por debajo del tope por sala (4 MB) pero no del global (6 MB).
            ClienteCrudo k1 = Autenticado("127.0.0.2");
            Afirmar.Igual((short)0, Op(k1, 227, P(255, Texto("r1"))).Retorno, "crear r1");
            for (int i = 0; i < 3; i++) Afirmar.Igual((short)0, PonerProps(k1, 0, Tabla("k" + i, Bytes(MB, 1))).Retorno, "r1: 1 MB n.º " + i);
            ClienteCrudo k2 = Autenticado("127.0.0.3");
            Afirmar.Igual((short)0, Op(k2, 227, P(255, Texto("r2"))).Retorno, "crear r2");
            for (int i = 0; i < 2; i++) Afirmar.Igual((short)0, PonerProps(k2, 0, Tabla("k" + i, Bytes(MB, 2))).Retorno, "r2: 1 MB n.º " + i);
            RespuestaCruda r = PonerProps(k2, 0, Tabla("k2", Bytes(MB, 2)));
            Afirmar.Igual((short)-2, r.Retorno, "r2: el sexto MB entre las dos salas pasa el tope global");
            Afirmar.Cierto(Mensaje(r).Contains("bytes"), "el mensaje dice qué pasó: '" + Mensaje(r) + "'");

            // Un evento con caché en r2 se reenvía (con All le vuelve al emisor) pero no se guarda.
            k2.EnviarOp(253, P(244, ValorGp.DeByte(7)).Poner(245, Bytes(MB, 7)).Poner(247, ValorGp.DeByte(4)).Poner(246, ValorGp.DeByte(1)));
            k2.EsperarEvento(7, 10000);
            Afirmar.Igual(0, SalaDe("r2").EventosEnCache, "r2: el evento no se guarda en la caché");
            Afirmar.Cierto(Entorno.Registro.Esperar("MaximoBytesSalasSinAnfitrion", 2000), "el registro dice por qué no se guarda");

            // La sala del anfitrión (127.0.0.1) no se frena por lo que guarden las demás: 3 MB de propiedades y 1 MB en caché.
            ClienteCrudo h = Autenticado("127.0.0.1");
            Afirmar.Igual((short)0, Op(h, 227, P(255, Texto("r-anfitrion"))).Retorno, "crear la sala del anfitrión");
            for (int i = 0; i < 3; i++) Afirmar.Igual((short)0, PonerProps(h, 0, Tabla("k" + i, Bytes(MB, 5))).Retorno, "anfitrión: 1 MB n.º " + i);
            h.EnviarOp(253, P(244, ValorGp.DeByte(8)).Poner(245, Bytes(MB, 8)).Poner(247, ValorGp.DeByte(4)).Poner(246, ValorGp.DeByte(1)));
            h.EsperarEvento(8, 10000);
            Afirmar.Igual(1, SalaDe("r-anfitrion").EventosEnCache, "la caché del anfitrión sí guarda");

            // Al irse k1 su sala se borra y r2 vuelve a tener sitio.
            Afirmar.Igual((short)0, Op(k1, 254, null).Retorno, "k1 sale");
            Afirmar.Cierto(SalaDe("r1") == null, "r1 borrada al vaciarse");
            Afirmar.Igual((short)0, PonerProps(k2, 0, Tabla("k2", Bytes(MB, 2))).Retorno, "r2 tiene sitio otra vez");
            SiguenVivos(par, 3000);
        }

        // ------------------------------------------------------------------ M20 (R1)

        private static long EnviadoPor(Action a)
        {
            Thread.Sleep(100);
            long antes = Entorno.Estado().BytesEnviados;
            a();
            Thread.Sleep(200);
            return Entorno.Estado().BytesEnviados - antes;
        }

        private static void LobbyGrande()
        {
            Entorno.Servidor();
            // Una sala de otro equipo lista en el lobby una propiedad de 1 MB (dentro del tope de 4 MB por sala) y «C2» = 7.
            ClienteCrudo k = Autenticado("127.0.0.2");
            ValorGp opciones = Tabla((byte)250, Cadenas(new string[] { "grande", "C2" }), "grande", Bytes(MB, 1), "C2", ValorGp.DeInt(7));
            Afirmar.Igual((short)0, Op(k, 227, P(255, Texto("sala-M20")).Poner(248, opciones)).Retorno, "crear sala-M20");
            RespuestaConsulta r = null;
            long consulta = EnviadoPor(delegate { r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000); });
            ClienteCrudo m = Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0.3"));
            m.Iniciar();
            Afirmar.Igual((short)0, Op(m, 230, P(220, Texto(Version))).Retorno, "Authenticate en el maestro");
            long lista = EnviadoPor(delegate { Afirmar.Igual((short)0, Op(m, 217, P(213, Texto(""))).Retorno, "lista 217"); });
            Console.WriteLine("     M20: con 1 MB listado en el lobby, la consulta LAN mandó " + consulta + " B y la lista 217 " + lista + " B");
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "la consulta: " + r.Detalle);
            Afirmar.Cierto(consulta < 64 * 1024, "la consulta LAN mandó " + consulta + " B");
            Afirmar.Cierto(lista < 64 * 1024, "la lista 217 mandó " + lista + " B");
            Afirmar.Igual(7, r.Info.Salas[0].EstadoJuego, "lo pequeño que lista la sala sí sale («C2»)");
        }

        // ------------------------------------------------------------------ M15 (R2)

        private static void DestinosContraCache()
        {
            Entorno.Servidor();
            ClientePun[] par = ParVivo("sala-M15-vivos");
            ClienteCrudo k = Autenticado("127.0.0.2");
            RespuestaCruda rs = Op(k, 227, P(255, Texto("sala-M15")));
            Afirmar.Igual((short)0, rs.Retorno, "crear sala-M15");
            int actor = rs.Parametros[254].ComoInt();
            for (int i = 0; i < 2000; i++) k.EnviarOp(253, P(244, ValorGp.DeByte(9)).Poner(245, ValorGp.DeInt(i)).Poner(247, ValorGp.DeByte(4)));
            Barrera(k);
            Afirmar.Igual(2000, SalaDe("sala-M15").EventosEnCache, "2000 eventos en caché");

            // RemoveFromRoomCache con 252 = 2 000 000 propietarios (6E, 8 MB): antes, 2000 × Array.IndexOf de 2·10^6 con el
            // cerrojo global tomado, y la otra sala sin recibir nada mientras.
            k.EnviarOp(253, P(244, ValorGp.DeByte(0)).Poner(247, ValorGp.DeByte(6)).Poner(252, Ints6E(2000000, -1)));
            long vida = PeorLatencia(par, 3000);
            Console.WriteLine("     M15: con 252 = 2 000 000 contra 2000 eventos en caché, lo peor que tardó un evento en la otra sala: " + vida + " ms");
            Afirmar.Cierto(vida < 500, "la otra sala no se congela: su evento tardó " + vida + " ms");
            RespuestaCruda r = k.EsperarRespuesta(253, 15000);
            Console.WriteLine("     M15: respuesta " + r.Retorno + " '" + Mensaje(r) + "'");
            Afirmar.Igual((short)-2, r.Retorno, "252 con 2 000 000 actores se rechaza");
            Afirmar.Igual(2000, SalaDe("sala-M15").EventosEnCache, "no se quitó nada");

            // Sin caché, el reenvío con TargetActors: 300 (más de los 255 jugadores posibles) se rechaza; una lista normal llega.
            k.EnviarOp(253, P(244, ValorGp.DeByte(11)).Poner(252, Ints6E(300, actor)));
            Afirmar.Igual((short)-2, k.EsperarRespuesta(253, 5000).Retorno, "252 con 300 actores");
            k.EnviarOp(253, P(244, ValorGp.DeByte(12)).Poner(252, ValorGp.DeInts(new int[] { actor })));
            k.EsperarEvento(12, 5000);
            SiguenVivos(par, 3000);
        }

        // ------------------------------------------------------------------ M16 (R2)

        private static void ClavesLargas()
        {
            Entorno.Servidor();
            ClientePun[] par = ParVivo("sala-M16-vivos");
            ClienteCrudo k = Autenticado("127.0.0.2");
            Afirmar.Igual((short)0, Op(k, 227, P(255, Texto("sala-M16"))).Retorno, "crear sala-M16");

            // 300 claves de ~9000 B que solo difieren al final (2,7 MB: no las para el tope de bytes): -2 por la longitud.
            string prefijo = new string('k', 8990);
            object[] kv = new object[600];
            for (int i = 0; i < 300; i++)
            {
                kv[2 * i] = prefijo + i.ToString("D5");
                kv[2 * i + 1] = ValorGp.DeInt(i);
            }
            Stopwatch sw = Stopwatch.StartNew();
            RespuestaCruda r = PonerProps(k, 0, Tabla(kv));
            long tLargas = sw.ElapsedMilliseconds;
            Console.WriteLine("     M16: 300 claves de 9 KB: respuesta " + r.Retorno + " en " + tLargas + " ms ('" + Mensaje(r) + "')");
            Afirmar.Igual((short)-2, r.Retorno, "claves de 9 KB se rechazan");
            Afirmar.Cierto(Mensaje(r).Contains("clave"), "el mensaje dice qué pasó: '" + Mensaje(r) + "'");

            // 999 claves de 60 B (dentro del tope) que solo difieren al final: reemplazarlas 20 veces es lineal, no cuadrático.
            string corto = new string('c', 54);
            kv = new object[999 * 2];
            for (int i = 0; i < 999; i++)
            {
                kv[2 * i] = corto + i.ToString("D3");
                kv[2 * i + 1] = ValorGp.DeInt(i);
            }
            ValorGp tabla = Tabla(kv);
            Afirmar.Igual((short)0, PonerProps(k, 0, tabla).Retorno, "999 claves de 60 B");
            sw = Stopwatch.StartNew();
            for (int v = 0; v < 20; v++) Afirmar.Igual((short)0, PonerProps(k, 0, tabla).Retorno, "reemplazar las 999 (vuelta " + v + ")");
            long t = sw.ElapsedMilliseconds;
            Console.WriteLine("     M16: 20 SetProperties de 999 claves de 60 B casi iguales en " + t + " ms");
            Afirmar.Cierto(t < 400, "20 SetProperties de 999 claves casi iguales tardaron " + t + " ms");
            Afirmar.Igual(999L * (60 + 5), SalaDe("sala-M16").BytesPropiedades, "la sala guarda exactamente las 999");
            SiguenVivos(par, 3000);
        }

        // ------------------------------------------------------------------ M17 (R2)

        private static void OtrosBucles()
        {
            Entorno.Servidor();
            ClientePun[] par = ParVivo("sala-M17-vivos");
            ClienteCrudo k = Autenticado("127.0.0.2");
            Afirmar.Igual((short)0, Op(k, 227, P(255, Texto("sala-M17"))).Retorno, "crear sala-M17");

            // (1) RemoveFromRoomCache con un filtro de 64 claves que casi casa con 2500 eventos de 256 entradas casi iguales
            // (claves de 80 B; 53 MB en caché): antes ~4·10^9 comparaciones de bytes con el cerrojo tomado.
            const int eventos = 2500;
            string pre = new string('f', 73);
            List<object> datos = new List<object>();
            for (int j = 0; j < 192; j++)
            {
                datos.Add(pre + "x" + j.ToString("D3"));
                datos.Add(ValorGp.DeInt(j));
            }
            for (int i = 0; i < 64; i++)
            {
                datos.Add(pre + "y" + i.ToString("D3"));
                datos.Add(ValorGp.DeInt(i));
            }
            ValorGp tablaDatos = Tabla(datos.ToArray());
            for (int e = 0; e < eventos; e++) k.EnviarOp(253, P(244, ValorGp.DeByte(13)).Poner(245, tablaDatos).Poner(247, ValorGp.DeByte(4)));
            Barrera(k);
            Afirmar.Igual(eventos, SalaDe("sala-M17").EventosEnCache, eventos + " eventos en caché");
            List<object> filtro = new List<object>();
            for (int i = 0; i < 63; i++)
            {
                filtro.Add(pre + "y" + i.ToString("D3"));
                filtro.Add(ValorGp.DeInt(i));
            }
            filtro.Add(pre + "y999");
            filtro.Add(ValorGp.DeInt(-1));
            k.EnviarOp(253, P(244, ValorGp.DeByte(0)).Poner(247, ValorGp.DeByte(6)).Poner(245, Tabla(filtro.ToArray())));
            long vida = PeorLatencia(par, 2500);
            Console.WriteLine("     M17: filtro de caché costoso: lo peor que tardó un evento en la otra sala: " + vida + " ms");
            Afirmar.Cierto(vida < 500, "filtro de caché: la otra sala tardó " + vida + " ms");
            Afirmar.Cierto(Entorno.Registro.Esperar("presupuesto", 2000), "el registro dice que el filtro se cortó");
            Afirmar.Igual(eventos, SalaDe("sala-M17").EventosEnCache, "ninguno casaba: no se quitó nada");

            // (2) ChangeGroups con 9 MB de grupos: se ignora (solo hay 256 grupos posibles).
            k.EnviarOp(248, P(238, Bytes(9 * MB, 5)));
            vida = PeorLatencia(par, 1500);
            Console.WriteLine("     M17: ChangeGroups de 9 MB: lo peor que tardó un evento en la otra sala: " + vida + " ms");
            Afirmar.Cierto(Entorno.Registro.Esperar("ChangeGroups con", 2000), "el registro dice que se ignoró");

            // (3) 250 con 2000 entradas: -2 (cada una se buscaría en cada consulta LAN y en cada lista 217).
            string[] muchas = new string[2000];
            for (int i = 0; i < muchas.Length; i++) muchas[i] = "C" + i;
            Afirmar.Igual((short)-2, PonerProps(k, 0, Tabla((byte)250, Cadenas(muchas))).Retorno, "250 con 2000 entradas");
            Afirmar.Igual((short)0, PonerProps(k, 0, Tabla((byte)250, Cadenas(new string[] { "C0", "C1", "C2" }))).Retorno, "250 normal");

            // (4) JoinRandom con 65 propiedades esperadas: -2 (el juego no manda ninguna).
            ClienteCrudo m = Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0.3"));
            m.Iniciar();
            Afirmar.Igual((short)0, Op(m, 230, P(220, Texto(Version))).Retorno, "Authenticate en el maestro");
            object[] esp = new object[130];
            for (int i = 0; i < 65; i++)
            {
                esp[2 * i] = "e" + i;
                esp[2 * i + 1] = ValorGp.DeInt(i);
            }
            Afirmar.Igual((short)-2, Op(m, 225, P(248, Tabla(esp))).Retorno, "JoinRandom con 65 esperadas");
            SiguenVivos(par, 3000);
        }

        // ------------------------------------------------------------------ M18 (R3)

        /// <summary>
        /// Cadena (73) en bruto que alterna 0xFF y 'a': UTF-8 inválido. El servidor la lee con U+FFFD (3 bytes cada uno), así
        /// que al volver a escribirla ocupa el doble: con 11 000 parejas, 44 000 B, más de los 32 767 que caben en una cadena.
        /// </summary>
        private static ValorGp CadenaInvalida(int parejas)
        {
            byte[] b = new byte[3 + 2 * parejas];
            b[0] = TipoGp.String;
            b[1] = (byte)((2 * parejas) >> 8);
            b[2] = (byte)(2 * parejas);
            for (int i = 0; i < parejas; i++)
            {
                b[3 + 2 * i] = 0xFF;
                b[4 + 2 * i] = (byte)'a';
            }
            return ValorGp.De(b);
        }

        private static void UserIdQueNoCabe()
        {
            Entorno.Servidor();
            // La sala publica el userId (239 = true), como hace el juego (T17NetCreateRoomAgent.cs:44).
            ClienteCrudo a = Autenticado("127.0.0.2");
            Afirmar.Igual((short)0, Op(a, 227, P(255, Texto("sala-M18")).Poner(239, ValorGp.DeBool(true))).Retorno, "crear sala-M18 con PublishUserId");
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego, Ip("127.0.0.3"));
            k.Iniciar();
            RespuestaCruda ra = Op(k, 230, P(220, Texto(Version)).Poner(225, CadenaInvalida(11000)));
            RespuestaCruda rj = Op(k, 226, P(255, Texto("sala-M18")));
            Console.WriteLine("     M18: Authenticate con el 225 hostil: " + ra.Retorno + " '" + Mensaje(ra) + "'; JoinGame después: " + rj.Retorno);
            // Lo que importa: la sala no gana un fantasma y los demás siguen pudiendo entrar.
            Afirmar.Igual(1, SalaDe("sala-M18").Jugadores, "sin actor fantasma");
            ClientePun b = Entorno.Cliente("B");
            Afirmar.Igual((short)0, b.UnirseSala("sala-M18", 0, null).ReturnCode, "un jugador normal entra después");
            Afirmar.Igual(2, SalaDe("sala-M18").Jugadores, "dos jugadores");
            // Y por qué: el 225 se rechaza al autenticar (-2), sin dejar la conexión autenticada (-3 al entrar).
            Afirmar.Igual((short)-2, ra.Retorno, "Authenticate con un 225 que no cabe al volver a escribirlo");
            Afirmar.Cierto(Mensaje(ra).Contains("225"), "el mensaje dice qué parámetro: '" + Mensaje(ra) + "'");
            Afirmar.Igual((short)-3, rj.Retorno, "sin autenticar no entra");
            // La conexión sigue sirviendo: con un userId normal se autentica y entra.
            Afirmar.Igual((short)0, Op(k, 230, P(220, Texto(Version)).Poner(225, Texto("normal"))).Retorno, "Authenticate normal después");
            Afirmar.Igual((short)0, Op(k, 226, P(255, Texto("sala-M18"))).Retorno, "y entra");
            Afirmar.Igual(3, SalaDe("sala-M18").Jugadores, "tres jugadores");
        }

        // ------------------------------------------------------------------ U13 (R3)

        private sealed class ConexionDePrueba : IDisposable
        {
            public ServidorLan.Red.Conexion C;
            private readonly Socket cliente;
            private readonly Socket servidor;

            public ConexionDePrueba(ServidorLan.Red.Nucleo nu, int id, string userId)
            {
                TcpListener l = new TcpListener(IPAddress.Loopback, 0);
                l.Start();
                cliente = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                cliente.Connect(new IPEndPoint(IPAddress.Loopback, ((IPEndPoint)l.LocalEndpoint).Port));
                servidor = l.AcceptSocket();
                l.Stop();
                C = new ServidorLan.Red.Conexion(nu, servidor, id, false);
                C.Autenticada = true;
                C.UserId = userId;
                C.VersionApp = Version;
            }

            public void Dispose()
            {
                try { cliente.Close(); } catch (Exception) { }
                try { servidor.Close(); } catch (Exception) { }
            }
        }

        private static void Atender(ServidorLan.Red.Nucleo nu, ServidorLan.Red.Conexion c, byte op, ParametrosGp p)
        {
            EscritorGp e = new EscritorGp(64);
            e.Byte(op);
            p.Escribir(e);
            byte[] b = e.ToArray();
            PeticionGp pet = LectorGp.LeerPeticion(b, 0, b.Length);
            lock (nu.Cerrojo) nu.Logica.Atender(c, pet, false, 0);
        }

        private static void EntrarAtomico()
        {
            // Sin red: la lógica directa, con un userId que ya no puede llegar por Authenticate (M18) pero que hace fallar la
            // respuesta de Entrar a medias. Así se prueba Entrar en sí, sea cual sea el fallo que venga mañana.
            OpcionesServidor o = new OpcionesServidor();
            o.Registro = Entorno.Registro.Anotar;
            ServidorLan.Red.Nucleo nu = new ServidorLan.Red.Nucleo(o);
            string imposible = new string('�', 11000); // 33 000 B en UTF-8: no cabe en una cadena de Photon
            using (ConexionDePrueba mala = new ConexionDePrueba(nu, 1, imposible))
            using (ConexionDePrueba buena = new ConexionDePrueba(nu, 2, "bueno"))
            using (ConexionDePrueba otra = new ConexionDePrueba(nu, 3, "otro"))
            {
                // 1) Crear y fallar al montar la respuesta: no queda ni la sala ni el actor.
                Atender(nu, mala.C, 227, P(255, Texto("u13")).Poner(239, ValorGp.DeBool(true)));
                EstadoServidor e = nu.Estado(true, 0, 0);
                Afirmar.Igual(0, e.Salas.Count, "crear que falla no deja la sala");
                Afirmar.Cierto(mala.C.Sala == null && mala.C.Actor == null, "ni la conexión dentro de una sala");
                Afirmar.Cierto(e.ErroresProtocolo >= 1, "el fallo se cuenta");
                // 2) Entrar en una sala que existe y fallar: la sala sigue igual y otro puede entrar después.
                Atender(nu, buena.C, 227, P(255, Texto("u13")).Poner(239, ValorGp.DeBool(true)));
                Afirmar.Igual(1, nu.Estado(true, 0, 0).Salas[0].Jugadores, "sala creada por el bueno");
                Atender(nu, mala.C, 226, P(255, Texto("u13")));
                Afirmar.Igual(1, nu.Estado(true, 0, 0).Salas[0].Jugadores, "entrar que falla no deja actor fantasma");
                Afirmar.Cierto(mala.C.Sala == null && mala.C.Actor == null, "ni la conexión dentro de la sala");
                Atender(nu, otra.C, 226, P(255, Texto("u13")));
                EstadoSala s = nu.Estado(true, 0, 0).Salas[0];
                Afirmar.Igual(2, s.Jugadores, "otro entra después");
                Afirmar.IntsIguales(new int[] { 1, 3 }, s.Actores, "actores 1 y 3 (el 2 se gastó en el intento fallido)");
            }
        }

        // ------------------------------------------------------------------ I27 (R4)

        /// <summary>Cadena (73) en bruto de n bytes 0xFF: se lee como n U+FFFD y al volver a escribirla ocupa 3n bytes.</summary>
        private static ValorGp Ff(int n)
        {
            byte[] b = new byte[3 + n];
            b[0] = TipoGp.String;
            b[1] = (byte)(n >> 8);
            b[2] = (byte)n;
            for (int i = 0; i < n; i++) b[3 + i] = 0xFF;
            return ValorGp.De(b);
        }

        /// <summary>string[] (79 n 73 …) con "C0" y una entrada de n bytes 0xFF.</summary>
        private static ValorGp ListadasConFf(int n)
        {
            List<byte> b = new List<byte>();
            b.Add(TipoGp.Arreglo);
            b.Add(0);
            b.Add(2);
            b.Add(TipoGp.String);
            b.Add(0);
            b.Add(2);
            b.Add((byte)'C');
            b.Add((byte)'0');
            b.Add((byte)(n >> 8));
            b.Add((byte)n);
            for (int i = 0; i < n; i++) b.Add(0xFF);
            return ValorGp.De(b.ToArray());
        }

        private static void ConsultaYListaSiguen(string que, int salasEsperadas)
        {
            RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000);
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, que + ": la consulta LAN (" + r.Detalle + ")");
            Afirmar.Igual(salasEsperadas, r.Info.Salas.Count, que + ": salas que ve la consulta");
            ClienteCrudo m = Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0.9"));
            m.Iniciar();
            Afirmar.Igual((short)0, Op(m, 230, P(220, Texto(Version))).Retorno, "Authenticate en el maestro");
            foreach (string lobby in new string[] { "", "DesktopCrossplayCooperative" })
            {
                Afirmar.Igual((short)0, Op(m, 217, P(213, Texto(lobby))).Retorno, que + ": lista 217 del lobby '" + lobby + "'");
            }
            m.Dispose();
        }

        private static void CadenasQueNoCaben()
        {
            Entorno.Servidor();
            ClientePun a = Entorno.Cliente("A");
            OpcionesSala os = new OpcionesSala();
            os.Propiedades["C0"] = 1;
            os.ListadasEnLobby = new string[] { "C0" };
            Afirmar.Igual((short)0, a.CrearSala("sala-I27", os).ReturnCode, "la partida del anfitrión");
            ConsultaYListaSiguen("al empezar", 1);

            // 1) Nombre de sala: 11 000 × 0xFF (33 000 B al volver a escribirlo).
            ClienteCrudo k1 = Autenticado("127.0.0.2");
            RespuestaCruda r1 = Op(k1, 227, P(255, Ff(11000)));
            ConsultaYListaSiguen("nombre de 11 000 × 0xFF", 1);
            Afirmar.Igual((short)-2, r1.Retorno, "CreateGame con ese nombre");
            Afirmar.Cierto(Mensaje(r1).Contains("255"), "el mensaje dice qué parámetro: '" + Mensaje(r1) + "'");
            // 2) Lobby (213) con lo mismo.
            ClienteCrudo k2 = Autenticado("127.0.0.3");
            RespuestaCruda r2 = Op(k2, 227, P(255, Texto("sala-I27-lobby")).Poner(213, Ff(11000)));
            ConsultaYListaSiguen("lobby de 11 000 × 0xFF", 1);
            Afirmar.Igual((short)-2, r2.Retorno, "CreateGame con ese lobby");
            // 3) Versión de app (220) al autenticar: la sala que crearía la llevaría.
            ClienteCrudo k3 = Entorno.Crudo(Entorno.PuertoJuego, Ip("127.0.0.4"));
            k3.Iniciar();
            RespuestaCruda r3 = Op(k3, 230, P(220, Ff(11000)));
            RespuestaCruda r3b = Op(k3, 227, P(255, Texto("sala-I27-version")));
            ConsultaYListaSiguen("versión de 11 000 × 0xFF", 1);
            Afirmar.Igual((short)-2, r3.Retorno, "Authenticate con esa versión");
            Afirmar.Igual((short)-3, r3b.Retorno, "sin autenticar no crea sala");
            // 4) Una entrada de la 250 en la sala del ANFITRIÓN (como jugador que entró): antes la bloqueaba hasta cerrar.
            ClienteCrudo k4 = Autenticado("127.0.0.5");
            Afirmar.Igual((short)0, Op(k4, 226, P(255, Texto("sala-I27"))).Retorno, "k4 entra en la sala del anfitrión");
            RespuestaCruda r4 = PonerProps(k4, 0, Tabla((byte)250, ListadasConFf(11000)));
            Afirmar.Igual((short)0, Op(k4, 254, null).Retorno, "k4 se va");
            ConsultaYListaSiguen("250 con 11 000 × 0xFF", 1);
            Afirmar.Igual((short)-2, r4.Retorno, "SetProperties de la 250 con esa entrada");

            // Lo que sí cabe al volver a escribirlo se admite aunque no sea UTF-8 válido: 10 × 0xFF son 30 B.
            ClienteCrudo k5 = Autenticado("127.0.0.6");
            Afirmar.Igual((short)0, Op(k5, 227, P(255, Ff(10))).Retorno, "nombre corto con 0xFF");
            ConsultaYListaSiguen("nombre corto con 0xFF", 2);
        }

        // ------------------------------------------------------------------ M19 (R5)

        private static List<ClienteCrudo> Abrir(string origen, int puerto, int cuantas)
        {
            List<ClienteCrudo> l = new List<ClienteCrudo>();
            for (int i = 0; i < cuantas; i++) l.Add(Entorno.Crudo(puerto, Ip(origen)));
            return l;
        }

        private static void RepartoPorDireccion()
        {
            Entorno.Servidor();
            OpcionesServidor d = new OpcionesServidor();
            int porDireccion = d.MaximoConexionesPorDireccion;
            int deOtros = d.MaximoConexiones - d.ConexionesReservadasAnfitrion;

            // 1) Un equipo (127.0.0.2) abre 32 conexiones ociosas al maestro, sin mandar ni el inicio (como en la revisión).
            Abrir("127.0.0.2", Entorno.PuertoMaestro, 32);
            Thread.Sleep(300);
            // El anfitrión entra igual: su PUN va al maestro (127.0.0.1) y la consulta LAN contesta.
            ClientePun a = Entorno.Cliente("A");
            a.IrAlMaestro();
            EstadoServidor e = Entorno.Estado();
            Console.WriteLine("     M19: tras 32 conexiones desde 127.0.0.2: " + e.ConexionesMaestro + " en el maestro, " + e.ConexionesRechazadas + " rechazadas");
            Afirmar.Igual(porDireccion + 1, e.ConexionesMaestro, "las " + porDireccion + " del cupo de 127.0.0.2 más la del anfitrión");
            Afirmar.Cierto(Entorno.Registro.Esperar("desde esa dirección", 2000), "el registro dice por qué");
            RespuestaConsulta rc = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000);
            Afirmar.Igual(ResultadoConsulta.Ok, rc.Resultado, "la consulta del anfitrión (" + rc.Detalle + ")");

            // 2) Dos hermanos tras el mismo router (127.0.0.3): maestro, juego y consulta cada uno, 6 a la vez: entran todas.
            List<ClienteCrudo> hermanos = Abrir("127.0.0.3", Entorno.PuertoMaestro, 4);
            hermanos.AddRange(Abrir("127.0.0.3", Entorno.PuertoJuego, 2));
            foreach (ClienteCrudo h in hermanos) h.Iniciar();

            // 3) Con los demás equipos en su tope (24), uno más se rechaza, pero el anfitrión aún tiene su reserva.
            int faltan = deOtros - porDireccion - hermanos.Count;
            foreach (ClienteCrudo x in Abrir("127.0.0.4", Entorno.PuertoJuego, faltan)) x.Iniciar();
            ClienteCrudo sobra = Entorno.Crudo(Entorno.PuertoJuego, Ip("127.0.0.5"));
            Afirmar.Cierto(sobra.CerradaPorServidor(2000), "con " + deOtros + " de otros equipos, el siguiente se cierra");
            Afirmar.Cierto(Entorno.Registro.Esperar("otros equipos", 2000), "el registro dice por qué");
            ClientePun b = Entorno.Cliente("B");
            b.IrAlMaestro();
            rc = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000);
            Afirmar.Igual(ResultadoConsulta.Ok, rc.Resultado, "con los demás al tope, la consulta del anfitrión (" + rc.Detalle + ")");
        }

        // ------------------------------------------------------------------ I28 (R6)

        /// <summary>
        /// Un «ServidorLan» falso: contesta al inicio y a la op 120 con 'nombres' salas que se llaman todas "" y comparten
        /// una sola tabla de propiedades de lobby con 'entradas' claves de 'largoClave' caracteres (casi iguales).
        /// </summary>
        private static TcpListener Falso(int nombres, int entradas, int largoClave, out int puerto)
        {
            return Falso(nombres, entradas, largoClave, 'p', out puerto);
        }

        /// <summary>Con 'relleno' fuera de ASCII (2 bytes en UTF-8) decodificar cada clave cuesta mucho más que con ASCII.</summary>
        private static TcpListener Falso(int nombres, int entradas, int largoClave, char relleno, out int puerto)
        {
            string[] ns = new string[nombres];
            for (int i = 0; i < ns.Length; i++) ns[i] = "";
            EscritorGp t = new EscritorGp(1024);
            t.CabeceraHashtable(1);
            t.ValorString("");
            t.CabeceraHashtable(entradas);
            string pre = new string(relleno, Math.Max(0, largoClave - 5));
            for (int i = 0; i < entradas; i++)
            {
                t.ValorString(pre + i.ToString("D5"));
                t.ValorInt(i);
            }
            ParametrosGp p = new ParametrosGp()
                .Poner(ParConsulta.ClaveFormato, ValorGp.DeString(ParConsulta.Formato))
                .Poner(ParConsulta.SalaNombre, ValorGp.DeStrings(ns))
                .Poner(ParConsulta.SalaPropiedades, ValorGp.De(t.ToArray()));
            byte[] respuesta = ClienteCrudo.Trama(3, MensajesGp.Respuesta(ParConsulta.Operacion, 0, null, p), 0);
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            puerto = ((IPEndPoint)l.LocalEndpoint).Port;
            Thread h = new Thread(delegate ()
            {
                try
                {
                    Socket s = l.AcceptSocket();
                    try
                    {
                        byte[] b = new byte[4096];
                        s.Receive(b); // inicio
                        s.Send(ClienteCrudo.Trama(1, new byte[0], 0));
                        s.Receive(b); // op 120
                        s.Send(respuesta);
                        Thread.Sleep(3000);
                    }
                    finally { s.Close(); }
                }
                catch (Exception) { }
            });
            h.IsBackground = true;
            h.Start();
            return l;
        }

        /// <summary>Consultar en otro hilo y esperar como mucho 'espera' ms: antes del arreglo se quedaba minutos interpretando.</summary>
        private static RespuestaConsulta ConsultarEsperando(int puerto, int plazo, int espera, out long ms)
        {
            RespuestaConsulta r = null;
            Thread h = new Thread(delegate () { r = ConsultaLan.Consultar("127.0.0.1", puerto, plazo); });
            h.IsBackground = true;
            Stopwatch sw = Stopwatch.StartNew();
            h.Start();
            bool acabo = h.Join(espera);
            ms = sw.ElapsedMilliseconds;
            Afirmar.Cierto(acabo, "la consulta con plazo de " + plazo + " ms seguía sin volver a los " + ms + " ms");
            return r;
        }

        private static void ConsultaContraFalso()
        {
            const int plazo = 1000;
            long ms;
            // 1) 4000 salas sobre una tabla de 4000 claves: antes 5 × 4000 × 4000 = 8·10^7 decodificaciones de cadena.
            int p1;
            TcpListener l1 = Falso(4000, 4000, 8, out p1);
            try
            {
                RespuestaConsulta r = ConsultarEsperando(p1, plazo, 2 * plazo, out ms);
                Console.WriteLine("     I28: 4000 × 4000: " + r.Resultado + " en " + ms + " ms (" + r.Detalle + ")");
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "4000 salas no es un ServidorLan");
                Afirmar.Cierto(r.RespondioPhoton, "contestó como Photon");
            }
            finally { l1.Stop(); }
            // 2) Dentro de los topes (256 salas, 256 claves) pero con claves largas de «ñ». Antes, 256 × 5 × 256 cadenas
            // decodificadas; ahora se comparan por longitud sin decodificar.
            // CAMBIO DE REQUISITO (F8 de la verificación de los arreglos, 28-nov): la trama de la consulta bajó de 4 MB a
            // ConsultaLan.MaximoTrama (1 MB), así que las claves de 7000 «ñ» (3,6 MB de respuesta) ya no están «dentro de los
            // topes»: ese caso sigue abajo (2b) con su resultado nuevo. Aquí, las claves más largas que caben en el tope
            // (≈ 2000 «ñ», 4 KB: 256 × 5 × 256 decodificaciones serían ≈ 1,3 GB), para que siga midiendo lo mismo.
            int largo = (ConsultaLan.MaximoTrama - 16 * 1024) / 256 / 2 - 8;
            int p2;
            TcpListener l2 = Falso(256, 256, largo, 'ñ', out p2);
            try
            {
                RespuestaConsulta r = ConsultarEsperando(p2, plazo, 2 * plazo, out ms);
                Console.WriteLine("     I28: 256 × 256 de " + (2 * largo / 1024) + " KB: " + r.Resultado + " en " + ms + " ms (" + r.Detalle + ")");
                Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "dentro de los topes se lee: " + r.Detalle);
                Afirmar.Cierto(r.Milisegundos < plazo, "y dentro del plazo de " + plazo + " ms: " + r.Milisegundos + " ms");
                Afirmar.Igual(256, r.Info.Salas.Count, "256 salas");
                Afirmar.Igual(-1, r.Info.Salas[0].EstadoJuego, "sin «C2»");
            }
            finally { l2.Stop(); }
            // 2b) Las de 7000 «ñ» (3,6 MB): más que el tope de trama; NoEsPartidaLan al leer la cabecera, sin reservarla.
            TcpListener l2b = Falso(256, 256, 7000, 'ñ', out p2);
            try
            {
                RespuestaConsulta r = ConsultarEsperando(p2, plazo, 2 * plazo, out ms);
                Console.WriteLine("     I28: 256 × 256 de 14 KB: " + r.Resultado + " en " + ms + " ms (" + r.Detalle + ")");
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "3,6 MB pasan el tope de trama: " + r.Detalle);
                Afirmar.Cierto(r.Detalle.Contains("trama"), "por la trama: " + r.Detalle);
                Afirmar.Cierto(r.Milisegundos < plazo, "dentro del plazo: " + r.Milisegundos + " ms");
            }
            finally { l2b.Stop(); }
            // 4) Muchas salas sobre una tabla pequeña: el tope de salas, solo (la tabla no pasa el de propiedades).
            int p4;
            TcpListener l4 = Falso(4000, 10, 8, out p4);
            try
            {
                RespuestaConsulta r = ConsultarEsperando(p4, plazo, 2 * plazo, out ms);
                Console.WriteLine("     I28: 4000 × 10: " + r.Resultado + " en " + ms + " ms (" + r.Detalle + ")");
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "4000 salas no es un ServidorLan aunque su tabla sea pequeña");
            }
            finally { l4.Stop(); }
            // 3) Pocas salas pero una tabla de 4000 claves por sala: tampoco es un ServidorLan (manda 4 + las listadas, ≤ 132).
            int p3;
            TcpListener l3 = Falso(200, 4000, 8, out p3);
            try
            {
                RespuestaConsulta r = ConsultarEsperando(p3, plazo, 2 * plazo, out ms);
                Console.WriteLine("     I28: 200 × 4000: " + r.Resultado + " en " + ms + " ms (" + r.Detalle + ")");
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, r.Resultado, "4000 propiedades de lobby en una sala no es un ServidorLan");
            }
            finally { l3.Stop(); }
        }

        // ------------------------------------------------------------------ I29 (R7)

        /// <summary>La conexión sigue viva: contesta a un ping crudo.</summary>
        private static void ContestaPing(ClienteCrudo k, string que)
        {
            byte[] ping = new byte[5];
            ping[0] = 0xF0;
            EscritorGp.PonerInt(ping, 1, 4242);
            k.EnviarBytes(ping);
            for (int i = 0; i < 10; i++)
            {
                TramaCruda t = k.Leer(3000);
                Afirmar.Cierto(t != null, que + ": no contestó al ping");
                if (t.EsPing) return;
            }
            throw new FalloPrueba(que + ": no llegó la respuesta al ping");
        }

        private static void EnOtroHilo(ThreadStart a)
        {
            Thread h = new Thread(a);
            h.Start();
            Afirmar.Cierto(h.Join(5000), "la llamada desde otro hilo no volvió");
        }

        private static void FiltroCualquierVpn()
        {
            // Para el filtro de rangos ninguna remota vale, como si todas fueran de internet (el punto de inyección que ya usa
            // I24, OpcionesServidor.FiltroParaPruebas). 127.0.0.3 hace de dirección del adaptador de la VPN; 127.0.0.4, de la
            // red de casa (por donde llegaría lo reenviado desde internet).
            Servidor srv = Entorno.Servidor(o =>
            {
                o.FiltroParaPruebas = ip => false;
                o.DireccionesLocalesDeConfianza = new IPAddress[] { Ip("127.0.0.3") };
            });
            // 1) Por la local de confianza entra una remota de un rango que el filtro no conoce.
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0.2"), Ip("127.0.0.3"));
            k.Iniciar();
            // 2) La misma remota por una local que no es de confianza: se cierra y queda anotada, con la local.
            ClienteCrudo r = Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0.2"), Ip("127.0.0.4"));
            Afirmar.Cierto(r.CerradaPorServidor(2000), "por una local que no es de confianza se cierra");
            Afirmar.Cierto(Entorno.Registro.Esperar("llegó por 127.0.0.4", 2000), "el registro dice por dónde llegó");
            EstadoServidor e = srv.ObtenerEstado();
            Afirmar.Igual(1, e.RechazadasPorFiltro.Count, "un rechazo anotado");
            DireccionVista v = e.RechazadasPorFiltro[0];
            Console.WriteLine("     I29: rechazo anotado: " + v);
            Afirmar.Igual("127.0.0.2", "" + v.Direccion, "remota del rechazo");
            Afirmar.Igual("127.0.0.4", "" + v.DireccionLocal, "local del rechazo");
            Afirmar.Igual(1L, v.Veces, "veces");
            Afirmar.Cierto(v.HaceMs >= 0 && v.HaceMs < 5000, "hace " + v.HaceMs + " ms");

            // 3) «Dejarle entrar» en caliente y desde otro hilo (como el de Unity): la siguiente conexión entra por donde
            // llegue; la que ya estaba sigue.
            EnOtroHilo(delegate { srv.PermitirDireccion(Ip("127.0.0.2")); });
            ClienteCrudo k2 = Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0.2"), Ip("127.0.0.4"));
            k2.Iniciar();
            ContestaPing(k, "la primera conexión");
            Afirmar.Cierto(Array.IndexOf(srv.DireccionesPermitidas, Ip("127.0.0.2")) >= 0, "la permitida está en la lista");

            // 4) Cambiar la lista de confianza en caliente: sin 127.0.0.3, otra remota ya no entra por ahí; nadie se corta.
            EnOtroHilo(delegate { srv.FijarDireccionesLocalesDeConfianza(new IPAddress[0]); });
            ClienteCrudo r2 = Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0.6"), Ip("127.0.0.3"));
            Afirmar.Cierto(r2.CerradaPorServidor(2000), "quitada la local de confianza, se cierra");
            ContestaPing(k, "la primera conexión tras cambiar la lista");
            ContestaPing(k2, "la permitida a mano tras cambiar la lista");

            // 5) El reparto por dirección (R5) cuenta igual para las admitidas así: 127.0.0.2 ya tiene 2; entran 10 más y la siguiente no.
            int porDireccion = new OpcionesServidor().MaximoConexionesPorDireccion;
            for (int i = 2; i < porDireccion; i++) Entorno.Crudo(Entorno.PuertoJuego, Ip("127.0.0.2"), Ip("127.0.0.4")).Iniciar();
            ClienteCrudo sobra = Entorno.Crudo(Entorno.PuertoJuego, Ip("127.0.0.2"), Ip("127.0.0.4"));
            Afirmar.Cierto(sobra.CerradaPorServidor(2000), "la conexión " + (porDireccion + 1) + " de una permitida a mano se cierra");
            Afirmar.Cierto(Entorno.Registro.Esperar("desde esa dirección", 2000), "por el tope por dirección");

            // 6) La lista de rechazos está acotada: 10 remotas distintas dejan las 8 últimas, la más reciente primero; una que
            // repite sube y cuenta dos.
            for (int i = 10; i < 20; i++) Afirmar.Cierto(Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0." + i), Ip("127.0.0.4")).CerradaPorServidor(2000), "127.0.0." + i + " se cierra");
            Afirmar.Cierto(Entorno.Crudo(Entorno.PuertoMaestro, Ip("127.0.0.15"), Ip("127.0.0.4")).CerradaPorServidor(2000), "127.0.0.15 otra vez");
            Thread.Sleep(100);
            e = srv.ObtenerEstado();
            Afirmar.Igual(8, e.RechazadasPorFiltro.Count, "como mucho 8 direcciones");
            Afirmar.Igual("127.0.0.15", "" + e.RechazadasPorFiltro[0].Direccion, "la más reciente primero");
            Afirmar.Igual(2L, e.RechazadasPorFiltro[0].Veces, "y cuenta las dos veces");
            Afirmar.Igual("127.0.0.19", "" + e.RechazadasPorFiltro[1].Direccion, "luego la anterior");
            foreach (DireccionVista x in e.RechazadasPorFiltro) Afirmar.Cierto(!x.Direccion.Equals(Ip("127.0.0.2")), "la más antigua salió de la lista");
        }

        // ------------------------------------------------------------------ I30 (R7)

        private static void ConsultaCruda(string origen, ValorGp nombre)
        {
            ClienteCrudo k = Entorno.Crudo(Entorno.PuertoMaestro, Ip(origen));
            k.Iniciar();
            ParametrosGp p = new ParametrosGp();
            if (nombre.Existe) p.Poner(ParConsulta.NombreQuienPregunta, nombre);
            RespuestaCruda r = Op(k, ParConsulta.Operacion, p);
            Afirmar.Igual((short)0, r.Retorno, "consulta desde " + origen);
            k.Dispose();
        }

        private static DireccionVista ConsultaDe(EstadoServidor e, string ip)
        {
            foreach (DireccionVista v in e.ConsultasDeOtros)
            {
                if (("" + v.Direccion) == ip) return v;
            }
            return null;
        }

        private static void ConsultasAnotadas()
        {
            Servidor srv = Entorno.Servidor();
            // a) Otro equipo pregunta con su nombre; b) otro, sin nombre (como un plugin anterior).
            ConsultaCruda("127.0.0.5", Texto("Pepe"));
            ConsultaCruda("127.0.0.6", new ValorGp());
            // c) Nombre hostil: un control (BEL), un cambio de sentido (U+202E), bytes que no son UTF-8 y 26 letras.
            List<byte> hostil = new List<byte>();
            hostil.AddRange(Encoding.ASCII.GetBytes("Ab"));
            hostil.Add(0x07);
            hostil.AddRange(new byte[] { 0xE2, 0x80, 0xAE, 0xFF, 0xFE, 0xFF });
            hostil.AddRange(Encoding.ASCII.GetBytes("cdefghijklmnopqrstuvwxyz"));
            byte[] crudo = new byte[3 + hostil.Count];
            crudo[0] = TipoGp.String;
            crudo[1] = 0;
            crudo[2] = (byte)hostil.Count;
            hostil.CopyTo(crudo, 3);
            ConsultaCruda("127.0.0.7", ValorGp.De(crudo));
            // d) La del propio anfitrión (127.0.0.1), con el nombre que manda ConsultaLan: contesta y no se anota.
            RespuestaConsulta rc = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000, "Anfitriona");
            Afirmar.Igual(ResultadoConsulta.Ok, rc.Resultado, "la consulta con nombre contra este servidor: " + rc.Detalle);
            // e) 127.0.0.5 repite.
            ConsultaCruda("127.0.0.5", Texto("Pepe"));
            EstadoServidor e = srv.ObtenerEstado();
            foreach (DireccionVista x in e.ConsultasDeOtros) Console.WriteLine("     I30: " + x);
            Afirmar.Igual(3, e.ConsultasDeOtros.Count, "tres equipos (el anfitrión no cuenta)");
            Afirmar.Igual("127.0.0.5", "" + e.ConsultasDeOtros[0].Direccion, "la más reciente primero");
            Afirmar.Igual(2L, e.ConsultasDeOtros[0].Veces, "dos veces");
            Afirmar.Igual("Pepe", e.ConsultasDeOtros[0].Nombre, "con su nombre");
            Afirmar.Cierto(ConsultaDe(e, "127.0.0.6").Nombre == null, "sin nombre si no lo manda");
            Afirmar.Igual("Abcdefghijklmnop", ConsultaDe(e, "127.0.0.7").Nombre, "nombre hostil: sin controles ni bytes rotos, 16 caracteres");
            Afirmar.Cierto(ConsultaDe(e, "127.0.0.1") == null, "la del anfitrión no se anota");
            Afirmar.Igual("127.0.0.1", "" + e.ConsultasDeOtros[0].DireccionLocal, "por dónde llegó");
            // f) Acotada: 10 equipos más dejan 8.
            for (int i = 20; i < 30; i++) ConsultaCruda("127.0.0." + i, new ValorGp());
            e = srv.ObtenerEstado();
            Afirmar.Igual(8, e.ConsultasDeOtros.Count, "como mucho 8");
            Afirmar.Igual("127.0.0.29", "" + e.ConsultasDeOtros[0].Direccion, "la más reciente primero");

            // g) El cliente manda el nombre ya limpio y acotado: lo recibe un servidor falso que mira la petición.
            string recibido = null;
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int puerto = ((IPEndPoint)l.LocalEndpoint).Port;
            Thread h = new Thread(delegate ()
            {
                try
                {
                    Socket s = l.AcceptSocket();
                    try
                    {
                        byte[] b = new byte[4096];
                        s.Receive(b);
                        s.Send(ClienteCrudo.Trama(1, new byte[0], 0));
                        int n = s.Receive(b);
                        PeticionGp pet = LectorGp.LeerPeticion(b, 9, n);
                        recibido = pet.Cadena(ParConsulta.NombreQuienPregunta) ?? "(no vino)";
                        ParametrosGp pr = new ParametrosGp().Poner(ParConsulta.ClaveFormato, ValorGp.DeString(ParConsulta.Formato));
                        s.Send(ClienteCrudo.Trama(3, MensajesGp.Respuesta(ParConsulta.Operacion, 0, null, pr), 0));
                        Thread.Sleep(500);
                    }
                    finally { s.Close(); }
                }
                catch (Exception ex) { recibido = "fallo del falso: " + ex.Message; }
            });
            h.IsBackground = true;
            h.Start();
            try
            {
                rc = ConsultaLan.Consultar("127.0.0.1", puerto, 3000, "Invitado\u0001 con un nombre largo");
                Afirmar.Igual(ResultadoConsulta.Ok, rc.Resultado, "contra el falso: " + rc.Detalle);
                h.Join(2000);
                Afirmar.Igual("Invitado con un", recibido, "el nombre que viaja (sin el control, 16 caracteres, sin espacios a los lados)");
            }
            finally { l.Stop(); }
        }

        // ------------------------------------------------------------------ I34 (F8)

        /// <summary>Un texto ASCII de 'n' caracteres que empieza por el número 'i' (nombres distintos del mismo largo).</summary>
        private static string Relleno(char c, int n, int i)
        {
            string s = i.ToString("D3");
            return s + new string(c, n - s.Length);
        }

        /// <summary>Un «ServidorLan» falso que contesta a la op 120 con una respuesta válida de 'total' bytes de trama, con relleno.</summary>
        private static TcpListener FalsoDeTamano(int total, out int puerto)
        {
            Func<int, byte[]> armar = delegate (int relleno)
            {
                ParametrosGp p = new ParametrosGp()
                    .Poner(ParConsulta.ClaveFormato, ValorGp.DeString(ParConsulta.Formato))
                    .Poner(ParConsulta.SalaNombre, ValorGp.DeStrings(new string[0]))
                    .Poner(99, Bytes(relleno, 0x5A)); // un parámetro que la consulta no lee
                return ClienteCrudo.Trama(3, MensajesGp.Respuesta(ParConsulta.Operacion, 0, null, p), 0);
            };
            byte[] respuesta = armar(total - armar(0).Length);
            Afirmar.Igual(total, respuesta.Length, "trama del falso");
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            puerto = ((IPEndPoint)l.LocalEndpoint).Port;
            Thread h = new Thread(delegate ()
            {
                try
                {
                    Socket s = l.AcceptSocket();
                    try
                    {
                        byte[] b = new byte[4096];
                        s.Receive(b); // inicio
                        s.Send(ClienteCrudo.Trama(1, new byte[0], 0));
                        s.Receive(b); // op 120
                        s.Send(respuesta);
                        Thread.Sleep(1000);
                    }
                    finally { s.Close(); }
                }
                catch (Exception) { }
            });
            h.IsBackground = true;
            h.Start();
            return l;
        }

        private static void RespuestaMasGrande()
        {
            // F8 (verificación de los arreglos, 28-nov): la consulta admitía tramas de 4 MB, y lo que trae acaba en el modelo
            // y en los diálogos del juego (proceso de 32 bits). El tope es lo que de verdad ocupa la respuesta más grande que
            // da NUESTRO servidor con las opciones por defecto (las que pone el plugin) más un margen: una sala por conexión de
            // juego (31: la 32.ª conexión es la propia consulta), cada una con nombre, lobby y versión de app de
            // MaximoBytesCadena bytes y MaximoBytesLobbyPorSala bytes listados en el lobby, más los datos propios del
            // anfitrión (su versión del juego de verdad, 45 caracteres, y un nombre de 16). Desde 127.0.0.1: sin tope por
            // dirección, como el juego del propio anfitrión.
            OpcionesServidor d = new OpcionesServidor();
            Entorno.Servidor(o =>
            {
                o.VersionJuego = "Escapists2_Desktop_Crossplay_Final_1.0.666175";
                o.VersionMod = "0.1.0";
                o.NombreAnfitrion = "Abcdefghijklmnop";
                o.RegistroProtocolo = false;
            });
            int salas = d.MaximoConexiones - 1;
            int cadena = d.MaximoBytesCadena;
            int datos = d.MaximoBytesLobbyPorSala - 4 - 5; // clave «L» (tipo, longitud y 1 B) + byte[] (tipo y longitud)
            for (int i = 0; i < salas; i++)
            {
                ClienteCrudo k = Entorno.Crudo(Entorno.PuertoJuego);
                k.Iniciar();
                Afirmar.Igual((short)0, Op(k, 230, P(220, Texto(Relleno('v', cadena, i)))).Retorno, "Authenticate " + i);
                ValorGp opciones = Tabla((byte)250, Cadenas(new string[] { "L" }), "L", Bytes(datos, 7));
                RespuestaCruda rs = Op(k, 227, P(255, Texto(Relleno('s', cadena, i))).Poner(213, Texto(Relleno('l', cadena, i))).Poner(248, opciones));
                Afirmar.Igual((short)0, rs.Retorno, "crear la sala " + i + ": " + Mensaje(rs));
            }
            // La trama exacta de la respuesta 120, leída en crudo (la 32.ª conexión).
            ClienteCrudo m = Entorno.Crudo(Entorno.PuertoMaestro);
            m.Iniciar();
            m.EnviarOp(ParConsulta.Operacion, null);
            TramaCruda t = null;
            for (int i = 0; i < 10 && (t == null || t.EsPing || t.Tipo != 3); i++) t = m.Leer(15000);
            Afirmar.Cierto(t != null && !t.EsPing && t.Tipo == 3 && t.Cuerpo[0] == ParConsulta.Operacion, "la respuesta 120 en crudo");
            long trama = 9 + t.Cuerpo.Length;
            int listado = LargoListado(ClienteCrudo.LeerRespuesta(t.Cuerpo));
            m.Dispose();
            int fin = Environment.TickCount + 3000;
            while (Entorno.Estado().ConexionesMaestro > 0 && Environment.TickCount - fin < 0) Thread.Sleep(20);
            RespuestaConsulta r = ConsultaLan.Consultar("127.0.0.1", Entorno.PuertoMaestro, 3000);
            Console.WriteLine("     I34: " + salas + " salas al máximo → la respuesta 120 ocupa " + trama + " B (" + (trama / 1024) + " KB); tope de la consulta " + ConsultaLan.MaximoTrama + " B (" + (ConsultaLan.MaximoTrama / 1024) + " KB), " + ((double)ConsultaLan.MaximoTrama / trama).ToString("0.00") + " veces; la consulta: " + r.Resultado + " en " + r.Milisegundos + " ms");
            Afirmar.Igual(ResultadoConsulta.Ok, r.Resultado, "la consulta lee la respuesta más grande: " + r.Detalle);
            Afirmar.Igual(salas, r.Info.Salas.Count, "con todas sus salas");
            Afirmar.Igual(datos + 5, listado, "la propiedad listada llega entera (el tope del lobby no la dejó fuera)");
            Afirmar.Cierto(trama * 3 / 2 <= ConsultaLan.MaximoTrama, "margen de la mitad sobre lo que ocupa (" + trama + " B)");
            Afirmar.Cierto(ConsultaLan.MaximoTrama <= trama * 3, "el tope no admite más del triple de lo que manda un ServidorLan (" + ConsultaLan.MaximoTrama + " B)");

            // El tope en sí: una trama de ese tamaño se lee y una de un byte más, no (sin reservarla).
            int p1;
            TcpListener l1 = FalsoDeTamano(ConsultaLan.MaximoTrama, out p1);
            try
            {
                RespuestaConsulta x = ConsultaLan.Consultar("127.0.0.1", p1, 3000);
                Afirmar.Igual(ResultadoConsulta.Ok, x.Resultado, "trama justo del tope: " + x.Detalle);
            }
            finally { l1.Stop(); }
            int p2;
            TcpListener l2 = FalsoDeTamano(ConsultaLan.MaximoTrama + 1, out p2);
            try
            {
                RespuestaConsulta x = ConsultaLan.Consultar("127.0.0.1", p2, 3000);
                Afirmar.Igual(ResultadoConsulta.NoEsPartidaLan, x.Resultado, "trama de un byte más: " + x.Detalle);
                Afirmar.Cierto(x.Detalle.Contains("trama"), "el detalle dice por qué: " + x.Detalle);
            }
            finally { l2.Stop(); }
        }

        /// <summary>Bytes (con tipo y longitud) del valor de la propiedad listada «L» de la primera sala de una respuesta 120; -1 si no está.</summary>
        private static int LargoListado(RespuestaCruda rc)
        {
            ValorGp props = rc.Parametros[ParConsulta.SalaPropiedades];
            foreach (EntradaGp sala in props.ComoHashtable())
            {
                foreach (EntradaGp e in sala.Valor.ComoHashtable())
                {
                    if (e.Clave.EsTipo(TipoGp.String) && e.Clave.ComoString() == "L") return e.Valor.Largo;
                }
                return -1;
            }
            return -1;
        }
    }
}
