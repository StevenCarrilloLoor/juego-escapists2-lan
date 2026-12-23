// Una conexión TCP de un cliente Photon (PROTOCOLO-PHOTON.md §1): trama FB + longitud + canal + fiable + F3 + tipo,
// ping sin trama F0 + reloj, inicio, intercambio de claves y operaciones.
// Hilos propios: uno lee (y descifra) y otro escribe (y cifra). Un cliente lento o colgado solo se bloquea a sí mismo:
// los demás encolan sin esperar, y la cola tiene tope (MaximoBytesEnCola).
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using ServidorLan.Cripto;
using ServidorLan.Gp;
using ServidorLan.Lb;

namespace ServidorLan.Red
{
    internal sealed class Conexion
    {
        private sealed class Salida
        {
            public byte Tipo;
            public byte[] Cuerpo;
            public CifradoCarga Cifrado; // fijado al encolar: los mensajes en cola se cifran con la clave vigente entonces
            public byte Canal;
            public bool EsPing;
            public int Eco;
            public int Tamano;
            public int EncoladaEn; // Environment.TickCount al encolar (para el retardo simulado)
        }

        private Random azarRed; // solo el hilo escritor, para la pérdida simulada

        private sealed class TramaCortadaException : Exception
        {
            public TramaCortadaException(string m) : base(m) { }
        }

        private sealed class PlazoAgotadoException : Exception
        {
            public PlazoAgotadoException(string m) : base(m) { }
        }

        private readonly Nucleo n;
        private readonly Socket sock;
        public readonly int Id;
        public readonly bool EsMaestro;
        public readonly string DireccionLocal;
        public readonly string Etiqueta;
        /// <summary>IP del otro extremo (null si no se pudo leer).</summary>
        public readonly IPAddress DireccionRemota;
        /// <summary>IP local de este PC por la que llegó (null si no se pudo leer).</summary>
        public readonly IPAddress IpLocal;
        /// <summary>Viene de 127.0.0.1: el propio anfitrión (el plugin siempre conecta así). Otras 127.x cuentan como otro equipo.</summary>
        public readonly bool EsAnfitrion;

        private Thread lector;
        private Thread escritor;
        private readonly object cerrojoCola = new object();
        private readonly Queue<Salida> cola = new Queue<Salida>();
        private long bytesEnCola;
        private volatile bool cerrada;
        private volatile bool desbordada;
        private volatile string motivoCierre;
        private int cierreHecho;
        private volatile CifradoCarga cifrado;
        private bool iniciada; // solo la toca el hilo lector

        // Estado LoadBalancing: solo con Nucleo.Cerrojo tomado.
        public bool Retirada;
        /// <summary>Conexión que solo vino a hacer la consulta LAN (el invitado pregunta cada pocos segundos): su cierre no se registra.</summary>
        public volatile bool EsConsulta;
        public bool Autenticada;
        public string UserId;
        public string VersionApp;
        public Sala Sala;
        public Actor Actor;

        public Conexion(Nucleo nucleo, Socket s, int id, bool esMaestro)
        {
            n = nucleo;
            sock = s;
            Id = id;
            EsMaestro = esMaestro;
            string local = "?";
            string remoto = "?";
            IPAddress ipRemota = null;
            IPAddress ipLocal = null;
            try
            {
                IPEndPoint l = (IPEndPoint)s.LocalEndPoint;
                ipLocal = l.Address;
                local = l.Address.ToString();
                IPEndPoint r = (IPEndPoint)s.RemoteEndPoint;
                ipRemota = r.Address;
                remoto = r.ToString();
            }
            catch (Exception)
            {
            }
            DireccionLocal = local;
            DireccionRemota = ipRemota;
            IpLocal = ipLocal;
            EsAnfitrion = Nucleo.EsAnfitrion(ipRemota);
            Etiqueta = "c" + id + "/" + (esMaestro ? "maestro" : "juego") + " " + remoto;
        }

        public bool Cerrada { get { return cerrada; } }

        public void Arrancar()
        {
            sock.NoDelay = true;
            sock.SendTimeout = Math.Max(1, n.Op.SegundosInactividad) * 1000;
            lector = new Thread(BucleLector);
            lector.Name = "ServidorLan lector " + Id;
            lector.IsBackground = true;
            escritor = new Thread(BucleEscritor);
            escritor.Name = "ServidorLan escritor " + Id;
            escritor.IsBackground = true;
            escritor.Start();
            lector.Start();
        }

        /// <summary>Espera a que terminen los dos hilos (tras Cerrar).</summary>
        public void Esperar(int ms)
        {
            int inicio = Environment.TickCount;
            if (lector != null && Thread.CurrentThread != lector) lector.Join(Math.Max(0, ms));
            int queda = ms - (Environment.TickCount - inicio);
            if (escritor != null && Thread.CurrentThread != escritor) escritor.Join(Math.Max(0, queda));
        }

        // ------------------------------------------------------------------ envío

        /// <summary>Encola un mensaje. Nunca bloquea ni cierra en el hilo que llama (puede tener Nucleo.Cerrojo tomado).</summary>
        public void Enviar(byte tipo, byte[] cuerpo, bool cifrar, byte canal)
        {
            if (cerrada) return;
            Salida s = new Salida();
            s.Tipo = tipo;
            s.Cuerpo = cuerpo;
            s.Cifrado = cifrar ? cifrado : null;
            s.Canal = canal;
            s.Tamano = cuerpo.Length + 32;
            Encolar(s);
        }

        private void EnviarPing(int eco)
        {
            Salida s = new Salida();
            s.EsPing = true;
            s.Eco = eco;
            s.Tamano = 9;
            Encolar(s);
        }

        private void Encolar(Salida s)
        {
            s.EncoladaEn = Environment.TickCount;
            lock (cerrojoCola)
            {
                if (cerrada || desbordada) return;
                // Con la cola vacía cabe cualquier mensaje (una propiedad grande no es «no leer»).
                if (bytesEnCola > 0 && bytesEnCola + s.Tamano > n.Op.MaximoBytesEnCola)
                {
                    // Quien llama puede tener la sala a medio recorrer: aquí solo se corta el socket (eso desbloquea
                    // al escritor, que puede estar parado en Send) y la retirada de la sala la hace el hilo de la conexión.
                    desbordada = true;
                    motivoCierre = "el cliente no lee: más de " + n.Op.MaximoBytesEnCola + " bytes pendientes de enviarle";
                    Monitor.PulseAll(cerrojoCola);
                    CortarSocket();
                    return;
                }
                bytesEnCola += s.Tamano;
                cola.Enqueue(s);
                Monitor.Pulse(cerrojoCola);
            }
        }

        private void BucleEscritor()
        {
            string motivo = null;
            try
            {
                while (true)
                {
                    Salida s;
                    lock (cerrojoCola)
                    {
                        while (cola.Count == 0 && !cerrada && !desbordada) Monitor.Wait(cerrojoCola, 1000);
                        if (cerrada) return;
                        if (desbordada)
                        {
                            motivo = "el cliente no lee: más de " + n.Op.MaximoBytesEnCola + " bytes pendientes";
                            break;
                        }
                        s = cola.Dequeue();
                        bytesEnCola -= s.Tamano;
                    }
                    if (!SimularRed(s)) return;
                    byte[] trama = Enmarcar(s);
                    if (!EnviarTodo(trama, out motivo)) break;
                    n.ContarSalida(trama.Length);
                }
            }
            catch (SocketException e)
            {
                motivo = "error al enviar: " + e.SocketErrorCode;
            }
            catch (ObjectDisposedException)
            {
                motivo = "socket cerrado";
            }
            catch (Exception e)
            {
                n.ContarError();
                motivo = "excepción en el escritor: " + e;
            }
            Cerrar(motivo ?? "fin del escritor");
        }

        /// <summary>
        /// Red simulada SOLO para medir (apagada por defecto; Servidor.SimularRed): cada trama hacia el cliente sale como
        /// pronto RetardoMs después de encolarse, y con probabilidad Perdida el hilo se para 300 ms antes de mandarla, como
        /// un reenvío de TCP tras perder un paquete (lo que viene detrás espera). El simulador de Photon no sirve con TCP:
        /// TPeer no lo llama (LEÍDO 27-nov). Devuelve false si la conexión se cerró mientras esperaba.
        /// </summary>
        private bool SimularRed(Salida s)
        {
            int retardo = n.SimRetardoMs;
            double perdida = n.SimPerdida;
            if (retardo <= 0 && perdida <= 0) return true;
            if (retardo > 0)
            {
                int espera = s.EncoladaEn + retardo - Environment.TickCount;
                while (espera > 0 && !cerrada)
                {
                    Thread.Sleep(Math.Min(espera, 50));
                    espera = s.EncoladaEn + retardo - Environment.TickCount;
                }
            }
            if (perdida > 0)
            {
                if (azarRed == null) azarRed = new Random(Id * 7919 + Environment.TickCount);
                if (azarRed.NextDouble() < perdida)
                {
                    n.ContarParonSimulado();
                    int fin = Environment.TickCount + Nucleo.ParonSimuladoMs;
                    while (Environment.TickCount < fin && !cerrada) Thread.Sleep(25);
                }
            }
            return !cerrada;
        }

        /// <summary>
        /// Envía en tramos de 16 KB esperando con Poll a que haya sitio: el hilo vuelve cada 250 ms a mirar si la
        /// conexión se cerró, porque en el Mono de Unity un Close desde otro hilo no desbloquea un Send en curso
        /// (revisión del IL de su System.dll, 27-nov-2026). SendTimeout queda como respaldo.
        /// </summary>
        private bool EnviarTodo(byte[] trama, out string motivo)
        {
            int plazo = Math.Max(1, n.Op.SegundosInactividad) * 1000;
            int ultimoAvance = Environment.TickCount;
            int enviados = 0;
            while (enviados < trama.Length)
            {
                if (cerrada)
                {
                    motivo = null;
                    return false;
                }
                if (desbordada)
                {
                    motivo = motivoCierre;
                    return false;
                }
                if (!sock.Poll(250000, SelectMode.SelectWrite))
                {
                    if (Environment.TickCount - ultimoAvance > plazo)
                    {
                        motivo = "el cliente no recibe nada desde hace " + (plazo / 1000) + " s";
                        return false;
                    }
                    continue;
                }
                int r = sock.Send(trama, enviados, Math.Min(trama.Length - enviados, 16384), SocketFlags.None);
                if (r <= 0) throw new SocketException((int)SocketError.ConnectionReset);
                enviados += r;
                ultimoAvance = Environment.TickCount;
            }
            motivo = null;
            return true;
        }

        private static byte[] Enmarcar(Salida s)
        {
            if (s.EsPing)
            {
                // 9 bytes sin trama: F0 + hora del servidor + eco del reloj del cliente (TPeer.cs:415-433).
                byte[] p = new byte[9];
                p[0] = 0xF0;
                EscritorGp.PonerInt(p, 1, Reloj.Ahora);
                EscritorGp.PonerInt(p, 5, s.Eco);
                return p;
            }
            byte tipo = s.Tipo;
            byte[] carga = s.Cuerpo;
            if (s.Cifrado != null && carga.Length > 0)
            {
                carga = s.Cifrado.Cifrar(carga, 0, carga.Length);
                tipo |= TipoMensaje.BitCifrado;
            }
            int total = 9 + carga.Length;
            byte[] t = new byte[total];
            t[0] = 0xFB;
            EscritorGp.PonerInt(t, 1, total);
            t[5] = s.Canal;
            t[6] = 1;
            t[7] = 0xF3;
            t[8] = tipo;
            Buffer.BlockCopy(carga, 0, t, 9, carga.Length);
            return t;
        }

        // ------------------------------------------------------------------ recepción

        private void BucleLector()
        {
            string motivo = "fin del lector";
            try
            {
                byte[] cab = new byte[5];
                int plazoInactivo = Math.Max(1, n.Op.SegundosInactividad) * 1000;
                int plazoTrama = Math.Max(1, n.Op.SegundosTramaIncompleta) * 1000;
                while (!cerrada)
                {
                    if (!LeerExacto(cab, 0, 1, plazoInactivo))
                    {
                        motivo = "el cliente cerró la conexión";
                        break;
                    }
                    if (cab[0] == 0xF0)
                    {
                        LeerDentroDeTrama(cab, 1, 4, plazoTrama);
                        n.ContarEntrada(5);
                        EnviarPing(LectorGp.LeerInt(cab, 1));
                        continue;
                    }
                    if (cab[0] != 0xFB)
                    {
                        n.ContarError();
                        motivo = "basura: el primer byte de la trama es 0x" + cab[0].ToString("X2") + " (se esperaba FB o F0)";
                        break;
                    }
                    LeerDentroDeTrama(cab, 1, 4, plazoTrama);
                    int total = LectorGp.LeerInt(cab, 1);
                    if (total < 9 || total > n.Op.TamanoMaximoTrama)
                    {
                        n.ContarError();
                        motivo = "trama con longitud no admitida: " + total + " (máximo " + n.Op.TamanoMaximoTrama + ")";
                        break;
                    }
                    byte[] m = LeerCuerpo(total - 5, plazoTrama);
                    n.ContarEntrada(total);
                    string error = Procesar(m);
                    if (error != null)
                    {
                        n.ContarError();
                        motivo = error;
                        break;
                    }
                }
            }
            catch (PlazoAgotadoException e)
            {
                motivo = e.Message;
            }
            catch (TramaCortadaException e)
            {
                motivo = e.Message;
            }
            catch (SocketException e)
            {
                motivo = "error al recibir: " + e.SocketErrorCode;
            }
            catch (ObjectDisposedException)
            {
                motivo = "socket cerrado";
            }
            catch (Exception e)
            {
                n.ContarError();
                motivo = "excepción en el lector: " + e;
            }
            Cerrar(motivo);
        }

        /// <summary>Espera el primer byte de una trama. Devuelve false si el cliente cerró limpio.</summary>
        private bool LeerExacto(byte[] b, int off, int cnt, int plazoMs)
        {
            return Leer(b, off, cnt, plazoMs, "inactividad: " + (plazoMs / 1000) + " s sin recibir nada");
        }

        private void LeerDentroDeTrama(byte[] b, int off, int cnt, int plazoMs)
        {
            if (!Leer(b, off, cnt, plazoMs, "trama incompleta durante " + (plazoMs / 1000) + " s")) throw new TramaCortadaException("conexión cortada a mitad de trama");
        }

        /// <summary>
        /// Lee exactamente cnt bytes con un plazo total. Espera con Poll en tramos de 250 ms (no con SO_RCVTIMEO):
        /// así el hilo ve «cerrada» aunque Close no desbloquee un Receive (Mono de Unity) y no depende del estado
        /// indeterminado en que Windows deja un socket tras vencer SO_RCVTIMEO.
        /// Devuelve false si el cliente cerró antes de mandar ningún byte de los pedidos.
        /// </summary>
        private bool Leer(byte[] b, int off, int cnt, int plazoMs, string motivoPlazo)
        {
            int inicio = Environment.TickCount;
            int leidos = 0;
            while (leidos < cnt)
            {
                int r = RecibirAlgo(b, off + leidos, cnt - leidos, inicio, plazoMs, motivoPlazo);
                if (r == 0)
                {
                    if (leidos == 0) return false;
                    throw new TramaCortadaException("conexión cortada a mitad de trama");
                }
                leidos += r;
            }
            return true;
        }

        /// <summary>Espera datos hasta el plazo y recibe lo que haya (≥ 1 byte), o 0 si el cliente cerró.</summary>
        private int RecibirAlgo(byte[] b, int off, int max, int inicio, int plazoMs, string motivoPlazo)
        {
            while (true)
            {
                if (cerrada) throw new ObjectDisposedException("socket");
                int queda = plazoMs - (Environment.TickCount - inicio);
                if (queda <= 0) throw new PlazoAgotadoException(motivoPlazo);
                if (sock.Poll(Math.Min(queda, 250) * 1000, SelectMode.SelectRead)) break;
            }
            return sock.Receive(b, off, max, SocketFlags.None);
        }

        /// <summary>
        /// Cuerpo de una trama de 'largo' bytes. El búfer crece según llegan los datos (empieza en 64 KB): una
        /// cabecera que anuncia 10 MB y no manda nada no reserva 10 MB.
        /// </summary>
        private byte[] LeerCuerpo(int largo, int plazoMs)
        {
            byte[] buf = new byte[Math.Min(largo, 65536)];
            int inicio = Environment.TickCount;
            int leidos = 0;
            string motivo = "trama incompleta durante " + (plazoMs / 1000) + " s";
            while (leidos < largo)
            {
                if (leidos == buf.Length) Array.Resize(ref buf, (int)Math.Min((long)largo, (long)buf.Length * 2));
                int r = RecibirAlgo(buf, leidos, buf.Length - leidos, inicio, plazoMs, motivo);
                if (r == 0) throw new TramaCortadaException("conexión cortada a mitad de trama");
                leidos += r;
            }
            return buf;
        }

        /// <summary>m = [canal][fiable][F3][tipo][cuerpo…]. Devuelve null o el motivo para cerrar.</summary>
        private string Procesar(byte[] m)
        {
            if (m.Length < 4 || m[2] != 0xF3) return "trama sin la firma F3";
            byte canal = m[0];
            byte tipo = (byte)(m[3] & 0x7F);
            bool cifrada = (m[3] & TipoMensaje.BitCifrado) != 0;
            switch (tipo)
            {
                case TipoMensaje.Init:
                    return ProcesarInicio(m);
                case TipoMensaje.OperacionInterna:
                    if (!iniciada) return "operación interna antes del mensaje de inicio";
                    return ProcesarInterna(m, cifrada);
                case TipoMensaje.Operacion:
                    if (!iniciada) return "operación antes del mensaje de inicio";
                    return ProcesarOperacion(m, cifrada, canal);
                default:
                    n.Info(Etiqueta + ": tipo de mensaje " + tipo + " ignorado");
                    return null;
            }
        }

        private string ProcesarInicio(byte[] m)
        {
            // m = [canal][fiable][F3][00] + [01 06][sdk][versión 3 bytes, bit 7 = IPv6][00][app 32 ASCII] (PeerBase.cs:307-337)
            string detalle = "";
            if (m.Length >= 4 + 39)
            {
                int b = 4;
                string app = Encoding.ASCII.GetString(m, b + 7, 32).TrimEnd('\0');
                detalle = string.Format(" protocolo {0}.{1}, cliente {2}.{3}.{4}.{5}, sdk {6}, app '{7}'",
                    m[b], m[b + 1], (m[b + 3] >> 4) & 7, m[b + 3] & 0x0F, m[b + 4], m[b + 5], m[b + 2] >> 1, app);
                if (m[b] != 1 || m[b + 1] != 6) n.Info(Etiqueta + ": AVISO el cliente habla un protocolo distinto de GpBinaryV16 (1.6)");
                if (app == "ns") n.Info(Etiqueta + ": AVISO el cliente busca un servidor de nombres; ServidorLan solo hace de maestro y de juego");
            }
            iniciada = true;
            n.Info(Etiqueta + ": inicio" + detalle);
            Enviar(TipoMensaje.InitResponse, new byte[0], false, 0);
            return null;
        }

        private string ProcesarInterna(byte[] m, bool cifradaLlegada)
        {
            byte[] cuerpo = m;
            int ini = 4;
            if (cifradaLlegada)
            {
                if (cifrado == null) return "operación interna cifrada sin claves";
                try
                {
                    cuerpo = cifrado.Descifrar(m, 4, m.Length - 4);
                }
                catch (CryptographicException e)
                {
                    return "no se pudo descifrar: " + e.Message;
                }
                ini = 0;
            }
            PeticionGp p;
            try
            {
                p = LectorGp.LeerPeticion(cuerpo, ini, cuerpo.Length);
            }
            catch (FormatoGpException e)
            {
                return "operación interna mal formada: " + e.Message;
            }
            if (p.Codigo == Op.InitEncryption)
            {
                byte[] clave = p.Bytes(Par.ClavePublica);
                CifradoCarga.ParDh par = CifradoCarga.NuevoPar();
                CifradoCarga nuevo = CifradoCarga.Derivar(par, clave);
                if (nuevo == null)
                {
                    // ReturnCode ≠ 0: el cliente sigue sin cifrado (EncryptionFailedToEstablish), no se corta.
                    n.Info(Etiqueta + ": clave pública del cliente no válida; se rechaza el cifrado");
                    Enviar(TipoMensaje.RespuestaInterna, MensajesGp.Respuesta(Op.InitEncryption, Err.OperacionInvalida, "clave pública no válida", null), false, 0);
                    return null;
                }
                ParametrosGp r = new ParametrosGp().Poner(Par.ClavePublica, ValorGp.De(BytesConTipo(par.ClavePublica)));
                Enviar(TipoMensaje.RespuestaInterna, MensajesGp.Respuesta(Op.InitEncryption, Err.Ok, null, r), false, 0);
                cifrado = nuevo; // después de encolar la respuesta, que va en claro
                if (n.ProtocoloActivo) n.Protocolo(Etiqueta + ": claves intercambiadas (Diffie-Hellman 768 + AES-256)");
                return null;
            }
            if (p.Codigo == Op.PingInterno)
            {
                ParametrosGp r = new ParametrosGp()
                    .Poner(1, ValorGp.DeInt(p.Int(1, 0)))
                    .Poner(2, ValorGp.DeInt(Reloj.Ahora));
                Enviar(TipoMensaje.RespuestaInterna, MensajesGp.Respuesta(Op.PingInterno, Err.Ok, null, r), false, 0);
                return null;
            }
            n.Info(Etiqueta + ": operación interna " + p.Codigo + " desconocida, ignorada");
            return null;
        }

        private static byte[] BytesConTipo(byte[] b)
        {
            EscritorGp e = new EscritorGp(b.Length + 5);
            e.ValorBytes(b);
            return e.ToArray();
        }

        private string ProcesarOperacion(byte[] m, bool cifradaLlegada, byte canal)
        {
            byte[] cuerpo = m;
            int ini = 4;
            if (cifradaLlegada)
            {
                if (cifrado == null) return "operación cifrada sin haber intercambiado claves";
                try
                {
                    cuerpo = cifrado.Descifrar(m, 4, m.Length - 4);
                }
                catch (CryptographicException e)
                {
                    return "no se pudo descifrar una operación: " + e.Message;
                }
                ini = 0;
            }
            if (cuerpo.Length - ini < 1) return "operación vacía";
            PeticionGp p;
            try
            {
                p = LectorGp.LeerPeticion(cuerpo, ini, cuerpo.Length);
            }
            catch (FormatoGpException e)
            {
                // No se corta: se avisa al cliente con un error y se sigue (el fallo sería del lector, no del juego).
                n.ContarError();
                n.Info(Etiqueta + ": op " + cuerpo[ini] + " mal formada: " + e.Message);
                Enviar(TipoMensaje.RespuestaOperacion, MensajesGp.Respuesta(cuerpo[ini], Err.OperacionInvalida, "petición mal formada", null), cifradaLlegada && n.Op.CifrarSalida, canal);
                return null;
            }
            n.ContarOperacion();
            lock (n.Cerrojo)
            {
                if (cerrada || Retirada) return null;
                n.Logica.Atender(this, p, cifradaLlegada, canal);
            }
            return null;
        }

        // ------------------------------------------------------------------ cierre

        /// <summary>Cierra el socket, despierta al escritor y saca al actor de su sala. Idempotente.</summary>
        public void Cerrar(string motivo)
        {
            if (Interlocked.Exchange(ref cierreHecho, 1) != 0) return;
            cerrada = true;
            lock (cerrojoCola)
            {
                cola.Clear();
                bytesEnCola = 0;
                Monitor.PulseAll(cerrojoCola);
            }
            CortarSocket();
            n.AlCerrarConexion(this, motivoCierre ?? motivo);
        }

        private void CortarSocket()
        {
            try
            {
                sock.Shutdown(SocketShutdown.Both);
            }
            catch (Exception)
            {
            }
            try
            {
                sock.Close();
            }
            catch (Exception)
            {
            }
        }
    }
}
