// Cliente TCP «a mano» para ver los bytes exactos que manda el servidor y para maltratarlo (basura, tramas
// enormes, cortes). Usa el lector y el escritor del propio servidor solo para montar y leer sobres.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ServidorLan.Gp;

namespace Conformidad
{
    internal sealed class TramaCruda
    {
        public bool EsPing;
        public int HoraServidor;
        public int Eco;
        public byte Canal;
        public byte Tipo;         // sin el bit de cifrado
        public bool Cifrada;
        public byte[] Cuerpo;     // tras [F3][tipo]
    }

    internal sealed class RespuestaCruda
    {
        public byte Codigo;
        public short Retorno;
        public ValorGp Depuracion;
        public Dictionary<byte, ValorGp> Parametros;
    }

    internal sealed class EventoCrudo
    {
        public byte Codigo;
        public Dictionary<byte, ValorGp> Parametros;
    }

    internal sealed class ClienteCrudo : IDisposable
    {
        public readonly Socket S;
        private readonly List<TramaCruda> pendientes = new List<TramaCruda>();

        public ClienteCrudo(int puerto) : this(puerto, null)
        {
        }

        /// <summary>
        /// Con origen, la conexión sale de esa dirección local (127.0.0.2, 127.0.0.3…): el servidor la ve como otro equipo
        /// de la red, no como el anfitrión (127.0.0.1). Windows deja usar todo 127.0.0.0/8 como origen.
        /// </summary>
        public ClienteCrudo(int puerto, IPAddress origen) : this(puerto, origen, null)
        {
        }

        /// <summary>
        /// Con destino, conecta a esa dirección local en vez de a 127.0.0.1 (el servidor escucha en todas): el socket que acepta
        /// tiene esa dirección como LocalEndPoint, como si llegara por otro adaptador (el de una VPN o el de la red de casa).
        /// </summary>
        public ClienteCrudo(int puerto, IPAddress origen, IPAddress destino)
        {
            S = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            S.NoDelay = true;
            if (origen != null) S.Bind(new IPEndPoint(origen, 0));
            S.Connect(new IPEndPoint(destino ?? IPAddress.Loopback, puerto));
        }

        public void EnviarBytes(byte[] b)
        {
            S.Send(b);
        }

        public static byte[] Trama(byte tipo, byte[] cuerpo, byte canal)
        {
            byte[] t = new byte[9 + cuerpo.Length];
            t[0] = 0xFB;
            EscritorGp.PonerInt(t, 1, t.Length);
            t[5] = canal;
            t[6] = 1;
            t[7] = 0xF3;
            t[8] = tipo;
            Buffer.BlockCopy(cuerpo, 0, t, 9, cuerpo.Length);
            return t;
        }

        /// <summary>Los 48 bytes de inicio que manda TPeer (cabecera de 7 + 41 de PrepareConnectData).</summary>
        public static byte[] TramaInicio()
        {
            byte[] datos = new byte[39];
            datos[0] = 1;
            datos[1] = 6;
            datos[2] = 0x1F;
            datos[3] = 0x41;
            datos[4] = 1;
            datos[5] = 9;
            datos[6] = 0;
            byte[] app = Encoding.ASCII.GetBytes("LoadBalancing");
            Buffer.BlockCopy(app, 0, datos, 7, app.Length);
            return Trama(0, datos, 0);
        }

        public void Iniciar()
        {
            EnviarBytes(TramaInicio());
            TramaCruda t = Leer(5000);
            Afirmar.Cierto(t != null && !t.EsPing && t.Tipo == 1, "se esperaba la respuesta de inicio (tipo 1)");
        }

        public void EnviarOp(byte op, ParametrosGp p)
        {
            EscritorGp e = new EscritorGp(64);
            e.Byte(op);
            (p ?? new ParametrosGp()).Escribir(e);
            EnviarBytes(Trama(2, e.ToArray(), 0));
        }

        /// <summary>Lee una trama (o un ping) en el plazo; null si no llega nada.</summary>
        public TramaCruda Leer(int ms)
        {
            if (pendientes.Count > 0)
            {
                TramaCruda p = pendientes[0];
                pendientes.RemoveAt(0);
                return p;
            }
            byte[] cab = new byte[9];
            if (!LeerExacto(cab, 0, 9, ms)) return null;
            TramaCruda t = new TramaCruda();
            if (cab[0] == 0xF0)
            {
                t.EsPing = true;
                t.HoraServidor = LectorGp.LeerInt(cab, 1);
                t.Eco = LectorGp.LeerInt(cab, 5);
                return t;
            }
            Afirmar.Igual((byte)0xFB, cab[0], "marca de trama");
            int total = LectorGp.LeerInt(cab, 1);
            Afirmar.Igual((byte)0xF3, cab[7], "firma F3 en el byte 7");
            t.Canal = cab[5];
            t.Tipo = (byte)(cab[8] & 0x7F);
            t.Cifrada = (cab[8] & 0x80) != 0;
            t.Cuerpo = new byte[total - 9];
            if (!LeerExacto(t.Cuerpo, 0, t.Cuerpo.Length, 10000)) throw new FalloPrueba("trama cortada");
            return t;
        }

        private bool LeerExacto(byte[] b, int off, int n, int ms)
        {
            int fin = Environment.TickCount + ms;
            int leidos = 0;
            while (leidos < n)
            {
                int queda = fin - Environment.TickCount;
                if (queda <= 0) return false;
                if (!S.Poll(Math.Min(queda, 100) * 1000, SelectMode.SelectRead)) continue;
                int r = S.Receive(b, off + leidos, n - leidos, SocketFlags.None);
                if (r == 0) throw new SocketException((int)SocketError.ConnectionReset);
                if (leidos == 0) fin = Math.Max(fin, Environment.TickCount + 10000); // empezada la trama, se termina de leer
                leidos += r;
            }
            return true;
        }

        /// <summary>Espera la respuesta a una operación (saltando pings y eventos, que quedan guardados).</summary>
        public RespuestaCruda EsperarRespuesta(byte op, int ms)
        {
            int fin = Environment.TickCount + ms;
            List<TramaCruda> apartadas = new List<TramaCruda>();
            try
            {
                while (Environment.TickCount < fin)
                {
                    TramaCruda t = Leer(Math.Max(1, fin - Environment.TickCount));
                    if (t == null) break;
                    if (!t.EsPing && t.Tipo == 3 && t.Cuerpo[0] == op)
                    {
                        Afirmar.Cierto(!t.Cifrada, "el cliente crudo no tiene claves: no debe recibir nada cifrado");
                        return LeerRespuesta(t.Cuerpo);
                    }
                    if (!t.EsPing) apartadas.Add(t);
                }
            }
            finally
            {
                pendientes.InsertRange(0, apartadas);
            }
            throw new FalloPrueba("no llegó la respuesta cruda a la op " + op);
        }

        public static RespuestaCruda LeerRespuesta(byte[] c)
        {
            RespuestaCruda r = new RespuestaCruda();
            r.Codigo = c[0];
            r.Retorno = (short)LectorGp.LeerShort(c, 1);
            int pos = 3;
            int finDep = LectorGp.SaltarConTipo(c, pos, c.Length, 1);
            r.Depuracion = new ValorGp(c, pos, finDep - pos);
            pos = finDep;
            r.Parametros = LectorGp.LeerTablaParametros(c, ref pos, c.Length);
            Afirmar.Igual(c.Length, pos, "la respuesta no debe tener bytes de sobra");
            return r;
        }

        public EventoCrudo EsperarEvento(byte codigo, int ms)
        {
            int fin = Environment.TickCount + ms;
            List<TramaCruda> apartadas = new List<TramaCruda>();
            try
            {
                while (Environment.TickCount < fin)
                {
                    TramaCruda t = Leer(Math.Max(1, fin - Environment.TickCount));
                    if (t == null) break;
                    if (!t.EsPing && t.Tipo == 4 && t.Cuerpo[0] == codigo)
                    {
                        Afirmar.Cierto(!t.Cifrada, "el cliente crudo no tiene claves: no debe recibir nada cifrado");
                        EventoCrudo e = new EventoCrudo();
                        e.Codigo = codigo;
                        int pos = 1;
                        e.Parametros = LectorGp.LeerTablaParametros(t.Cuerpo, ref pos, t.Cuerpo.Length);
                        Afirmar.Igual(t.Cuerpo.Length, pos, "el evento no debe tener bytes de sobra");
                        return e;
                    }
                    if (!t.EsPing) apartadas.Add(t);
                }
            }
            finally
            {
                pendientes.InsertRange(0, apartadas);
            }
            throw new FalloPrueba("no llegó el evento crudo " + codigo);
        }

        /// <summary>true si el servidor cierra la conexión dentro del plazo (recibe 0 bytes o un reset).</summary>
        public bool CerradaPorServidor(int ms)
        {
            int fin = Environment.TickCount + ms;
            byte[] b = new byte[4096];
            try
            {
                while (Environment.TickCount < fin)
                {
                    if (!S.Poll(50000, SelectMode.SelectRead)) continue;
                    int r = S.Receive(b);
                    if (r == 0) return true;
                }
            }
            catch (SocketException)
            {
                return true;
            }
            catch (ObjectDisposedException)
            {
                return true;
            }
            return false;
        }

        /// <summary>Entra en una sala hablando directamente con el servidor de juego, sin cifrado.</summary>
        public int EntrarEnSala(string sala, string version)
        {
            Iniciar();
            ParametrosGp a = new ParametrosGp().Poner(220, ValorGp.DeString(version)).Poner(224, ValorGp.DeString(Entorno.AppIdDePrueba));
            EnviarOp(230, a);
            Afirmar.Igual((short)0, EsperarRespuesta(230, 5000).Retorno, "Authenticate crudo");
            EscritorGp props = new EscritorGp(16);
            props.CabeceraHashtable(1);
            props.ValorByte(255);
            props.ValorString("crudo");
            ParametrosGp j = new ParametrosGp().Poner(255, ValorGp.DeString(sala)).Poner(249, ValorGp.De(props.ToArray())).Poner(250, ValorGp.DeBool(true));
            EnviarOp(226, j);
            RespuestaCruda r = EsperarRespuesta(226, 5000);
            Afirmar.Igual((short)0, r.Retorno, "JoinGame crudo");
            return r.Parametros[254].ComoInt();
        }

        public void Dispose()
        {
            try { S.Close(); }
            catch (Exception) { }
        }
    }
}
