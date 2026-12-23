// Cliente de la consulta LAN (op 120, ParConsulta): lo usa el plugin del INVITADO antes de dejar que el juego conecte,
// para decir en claro «no responde nadie», «otra versión», «llena» o «aún no hay partida». Habla el mismo transporte TCP
// que el juego (trama FB, PROTOCOLO-PHOTON.md §1) pero en claro y sin autenticar. Bloquea: se llama desde un hilo propio.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ServidorLan.Gp;

namespace ServidorLan
{
    public enum ResultadoConsulta
    {
        /// <summary>Contestó un ServidorLan: Info está rellena.</summary>
        Ok,
        /// <summary>
        /// Su PC contesta y no le deja: nadie escucha en ese puerto (conexión rechazada), o el filtro de un ServidorLan no le
        /// admite y lo dice con su marca antes de cerrar (ParConsulta.MarcaRechazo; C1 de la revisión y F1/F2 de la
        /// verificación, 28-nov). Un cierre sin un byte ya NO es esto: es NoEsPartidaLan.
        /// </summary>
        Rechazada,
        /// <summary>No contesta en el plazo: PC apagado, VPN caída, cortafuegos o dirección equivocada.</summary>
        SinRespuesta,
        /// <summary>
        /// Contestó otra cosa: bytes que no son de Photon, un cierre sin mandar ni un byte (otro programa que acepta y cierra,
        /// o un ServidorLan con el tope de conexiones lleno: caso conocido), un ServidorLan sin la consulta (otra versión del
        /// mod: RespondioPhoton) o la escucha de juego de un ServidorLan (el puerto + 1: EscuchaDeJuego).
        /// </summary>
        NoEsPartidaLan,
        /// <summary>No es una IPv4 utilizable (TipoRed.NoValida: 0.0.0.0, multidifusión, difusión, IPv6, un nombre…) o el puerto no vale. Una de rango público SÍ se consulta (R7).</summary>
        DireccionNoValida,
    }

    /// <summary>Una sala tal como la ve la consulta: lo del servidor y lo que se lee de sus propiedades de lobby.</summary>
    public sealed class SalaConsultada
    {
        public string Nombre;
        public string Lobby;
        public int Jugadores;
        public int Maximo;
        public bool Abierta;
        public bool Visible;
        /// <summary>Parámetro 220 de quien creó la sala: «versión del juego»_«versión de PUN».</summary>
        public string VersionApp;
        /// <summary>Propiedad «C2»: GLOBALSTART_MODE del maestro (int); -1 si no está.</summary>
        public int EstadoJuego = -1;
        /// <summary>Propiedad «C3»: LevelScript.PRISON_ENUM (int); -1 si no está.</summary>
        public int Prision = -1;
        /// <summary>Propiedad «12»: clave de localización del nombre de la prisión; null si no está.</summary>
        public string ClavePrision;
        /// <summary>
        /// Lo rellena quien lee la respuesta (el plugin), no la consulta: el título libre de una prisión del editor, ya
        /// limpio, cuando la propiedad «12» no es una clave del juego (entonces ClavePrision queda null).
        /// </summary>
        public string TituloPrision;
        /// <summary>Propiedad «C5»: nombre del anfitrión en minúsculas, como lo pone el juego; null si no está.</summary>
        public string NombreAnfitrionSala;
        /// <summary>Propiedad «2»: PrisonConfig.ConfigType (0 cooperativa, 1 versus); -1 si no está.</summary>
        public int TipoPartida = -1;

        public bool Llena { get { return Maximo > 0 && Jugadores >= Maximo; } }
    }

    public sealed class InfoAnfitrion
    {
        public string Formato;
        public string VersionJuego;
        public string VersionMod;
        public string NombreAnfitrion;
        public string VersionServidor;
        public int TopeJugadores;
        public List<SalaConsultada> Salas = new List<SalaConsultada>();
    }

    public sealed class RespuestaConsulta
    {
        public ResultadoConsulta Resultado;
        public InfoAnfitrion Info;
        /// <summary>Detalle técnico para el registro (nunca se enseña tal cual al jugador).</summary>
        public string Detalle;
        public long Milisegundos;
        public string Direccion;
        public int Puerto;
        /// <summary>Contestó con el transporte de Photon (aunque no entendiera la consulta: ServidorLan de otra versión del mod).</summary>
        public bool RespondioPhoton;
        /// <summary>
        /// F7: contestó la escucha de JUEGO de un ServidorLan (ParConsulta.CodigoEscuchaDeJuego): la dirección es la de una
        /// partida, el puerto es el de al lado. Va con NoEsPartidaLan y RespondioPhoton; no es otra versión del mod.
        /// </summary>
        public bool EscuchaDeJuego;
    }

    public static class ConsultaLan
    {
        /// <summary>Nombre de aplicación que va en el mensaje de inicio (sale en el registro del anfitrión).</summary>
        public const string NombreAplicacion = "EscapistsLAN-consulta";

        /// <summary>
        /// R6: una respuesta con más salas no es de un ServidorLan (tiene como mucho una sala por conexión, 32 por defecto;
        /// MEDIDO: 1 en las sesiones reales). Se rechaza como NoEsPartidaLan antes de interpretarla.
        /// </summary>
        public const int MaximoSalas = 256;

        /// <summary>
        /// R6: propiedades de lobby por sala. Un ServidorLan manda 4 más las listadas en la 250 (como mucho 132 con
        /// MaximoClavesListadasEnLobby = 128; MEDIDO: 4 + 12 en el juego). Más: NoEsPartidaLan.
        /// </summary>
        public const int MaximoPropiedadesPorSala = 256;

        /// <summary>
        /// F8: bytes de una trama de la respuesta (cabecera incluida); una que anuncie más es NoEsPartidaLan sin reservarla. Lo
        /// que trae acaba en el modelo del plugin, en un proceso de 32 bits; antes eran 4 MB. De dónde sale: la respuesta más
        /// grande que da un ServidorLan con las opciones por defecto (las del plugin) ocupa 636 232 B (MEDIDO en I34, 28-nov:
        /// 31 salas, la 32.ª conexión es la consulta, con nombre, lobby y versión de app de MaximoBytesCadena = 1024 B y
        /// MaximoBytesLobbyPorSala = 16 KB listados). 1 MB le deja un 65 % de margen; I34 avisa si las opciones crecen.
        /// </summary>
        public const int MaximoTrama = 1024 * 1024;

        // Claves de lobby que se leen, ya escritas: se comparan en bruto (primero la longitud) sin decodificar cada clave.
        private static readonly ValorGp ClaveEstado = ValorGp.DeString("C2");
        private static readonly ValorGp ClavePrision = ValorGp.DeString("C3");
        private static readonly ValorGp ClaveTipo = ValorGp.DeString("2");
        private static readonly ValorGp ClaveNombrePrision = ValorGp.DeString("12");
        private static readonly ValorGp ClaveAnfitrion = ValorGp.DeString("C5");

        /// <summary>
        /// Pregunta al ServidorLan de ip:puerto. Nunca lanza: todo fallo vuelve como Resultado + Detalle.
        /// plazoMs es para TODA la consulta (conectar, inicio y respuesta): un servidor que charla sin contestar no lo
        /// alarga (I26).
        /// </summary>
        public static RespuestaConsulta Consultar(string ip, int puerto, int plazoMs)
        {
            return Consultar(ip, puerto, plazoMs, null);
        }

        /// <summary>
        /// Lo mismo, diciendo quién pregunta (R7): 'nombre' viaja en la petición (ParConsulta.NombreQuienPregunta), limpio y
        /// acotado a ParConsulta.MaximoNombre caracteres, para que el anfitrión vea que le buscan. null = no se manda. Un
        /// ServidorLan anterior lo ignora.
        /// </summary>
        public static RespuestaConsulta Consultar(string ip, int puerto, int plazoMs, string nombre)
        {
            Stopwatch reloj = Stopwatch.StartNew();
            RespuestaConsulta r = new RespuestaConsulta();
            r.Direccion = ip;
            r.Puerto = puerto;
            try
            {
                r = Hacer(ip, puerto, plazoMs, nombre, r);
            }
            catch (Exception e)
            {
                r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                r.Detalle = "fallo inesperado: " + e.GetType().Name + ": " + e.Message;
            }
            r.Milisegundos = reloj.ElapsedMilliseconds;
            return r;
        }

        /// <summary>
        /// R7: el nombre de quien pregunta, como lo guarda y enseña el anfitrión: sin controles ni caracteres de formato (cambios
        /// de sentido, anchos cero), sin U+FFFD (bytes que no eran UTF-8: R4) ni medios pares sueltos, cortado a
        /// ParConsulta.MaximoNombre caracteres y sin espacios a los lados. null si no queda nada.
        /// </summary>
        internal static string LimpiarNombre(string s)
        {
            if (s == null) return null;
            StringBuilder sb = new StringBuilder(ParConsulta.MaximoNombre);
            for (int i = 0; i < s.Length && sb.Length < ParConsulta.MaximoNombre; i++)
            {
                char ch = s[i];
                if (char.IsHighSurrogate(ch))
                {
                    if (i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                    {
                        if (sb.Length + 2 > ParConsulta.MaximoNombre) break;
                        sb.Append(ch).Append(s[i + 1]);
                        i++;
                    }
                    continue;
                }
                if (char.IsLowSurrogate(ch) || char.IsControl(ch) || ch == '�') continue;
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.Format) continue;
                sb.Append(ch);
            }
            string r = sb.ToString().Trim();
            return r.Length == 0 ? null : r;
        }

        private static RespuestaConsulta Hacer(string ip, int puerto, int plazoMs, string nombre, RespuestaConsulta r)
        {
            IPAddress dir;
            // R7: solo se rechaza de entrada lo que no es una IPv4 utilizable. Una de rango público se consulta igual: una
            // VPN puede usar cualquier rango (ZeroTier o WireGuard con rangos propios, Hamachi antiguo en 5/8). El aviso de
            // «dirección rara» lo pone el plugin (RedesLan.Clasificar).
            if (!RedesLan.IntentarLeerIPv4(ip, out dir) || RedesLan.Clasificar(dir) == TipoRed.NoValida || puerto < 1 || puerto > 65535)
            {
                r.Resultado = ResultadoConsulta.DireccionNoValida;
                r.Detalle = "dirección no admitida: " + ip + ":" + puerto;
                return r;
            }
            int limite = Environment.TickCount + plazoMs;
            using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
            {
                Canal c = new Canal();
                c.S = s;
                s.NoDelay = true;
                IAsyncResult ar = s.BeginConnect(new IPEndPoint(dir, puerto), null, null);
                if (!ar.AsyncWaitHandle.WaitOne(plazoMs, false))
                {
                    r.Resultado = ResultadoConsulta.SinRespuesta;
                    r.Detalle = "sin respuesta al conectar en " + plazoMs + " ms";
                    try { s.Close(); } catch (Exception) { }
                    return r;
                }
                try
                {
                    s.EndConnect(ar);
                }
                catch (SocketException e)
                {
                    bool rechazo = e.SocketErrorCode == SocketError.ConnectionRefused;
                    r.Resultado = rechazo ? ResultadoConsulta.Rechazada : ResultadoConsulta.SinRespuesta;
                    r.Detalle = "al conectar: " + e.SocketErrorCode;
                    return r;
                }
                try
                {
                    Enviar(s, TramaInicio());
                }
                catch (SocketException e)
                {
                    // Ya cortó (un RST que llegó antes del inicio) sin un byte suyo: otro programa (F2). El filtro de un
                    // ServidorLan no corta así: manda su marca y cierra en orden (Rechazos).
                    r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                    r.Detalle = "conectó y cortó sin mandar nada (al enviar: " + e.SocketErrorCode + ")";
                    return r;
                }
                byte[] cuerpo;
                byte tipo;
                if (!LeerTrama(c, limite, out tipo, out cuerpo, r)) return r;
                if (tipo != TipoMensaje.InitResponse)
                {
                    r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                    r.Detalle = "la respuesta al inicio no es de Photon (tipo " + tipo + ")";
                    return r;
                }
                r.RespondioPhoton = true;
                EscritorGp e2 = new EscritorGp(8);
                e2.Byte(ParConsulta.Operacion);
                ParametrosGp pc = new ParametrosGp();
                string limpio = LimpiarNombre(nombre);
                if (limpio != null) pc.Poner(ParConsulta.NombreQuienPregunta, ValorGp.DeString(limpio));
                pc.Escribir(e2);
                Enviar(s, Trama(TipoMensaje.Operacion, e2.ToArray()));
                while (true)
                {
                    if (!LeerTrama(c, limite, out tipo, out cuerpo, r)) return r;
                    if (tipo == TipoMensaje.RespuestaOperacion && cuerpo.Length > 0 && cuerpo[0] == ParConsulta.Operacion) break;
                    // otra cosa (un evento, una respuesta interna): se ignora y se sigue esperando la nuestra
                }
                return Interpretar(cuerpo, r);
            }
        }

        private static RespuestaConsulta Interpretar(byte[] cuerpo, RespuestaConsulta r)
        {
            int pos = 1;
            short rc = (short)LectorGp.LeerShort(cuerpo, pos);
            pos += 2;
            pos = LectorGp.SaltarConTipo(cuerpo, pos, cuerpo.Length, 1); // mensaje de depuración
            if (rc == ParConsulta.CodigoEscuchaDeJuego)
            {
                // F7: la escucha de juego de un ServidorLan (el puerto del anfitrión + 1). Ni es la partida ni otra versión.
                r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                r.EscuchaDeJuego = true;
                r.Detalle = "contestó la escucha de juego de un ServidorLan: la partida está en el puerto anterior";
                return r;
            }
            if (rc != 0)
            {
                r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                r.Detalle = "el servidor contestó " + rc + " a la consulta (¿ServidorLan de otra versión del mod?)";
                return r;
            }
            Dictionary<byte, ValorGp> p = LectorGp.LeerTablaParametros(cuerpo, ref pos, cuerpo.Length);
            InfoAnfitrion info = new InfoAnfitrion();
            info.Formato = Cadena(p, ParConsulta.ClaveFormato);
            if (info.Formato != ParConsulta.Formato)
            {
                r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                r.Detalle = "formato de consulta desconocido: " + (info.Formato ?? "(ninguno)");
                return r;
            }
            info.VersionJuego = Cadena(p, ParConsulta.VersionJuego);
            info.VersionMod = Cadena(p, ParConsulta.VersionMod);
            info.NombreAnfitrion = Cadena(p, ParConsulta.NombreAnfitrion);
            info.VersionServidor = Cadena(p, ParConsulta.VersionServidor);
            ValorGp v;
            if (p.TryGetValue(ParConsulta.TopeJugadores, out v) && v.EsTipo(TipoGp.Int)) info.TopeJugadores = v.ComoInt();
            string[] nombres = Cadenas(p, ParConsulta.SalaNombre) ?? new string[0];
            // R6: el plazo de Consultar solo cubre la red; interpretar quedaba fuera y, con N salas sobre una tabla de M
            // claves, eran 5·N·M decodificaciones de cadena (minutos al 100 % de CPU). Con estos topes y la comparación en
            // bruto de Prop, interpretar es lineal en la respuesta (4 MB como mucho).
            if (nombres.Length > MaximoSalas)
            {
                r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                r.Detalle = "la respuesta trae " + nombres.Length + " salas (un ServidorLan manda como mucho " + MaximoSalas + ")";
                return r;
            }
            string[] lobbies = Cadenas(p, ParConsulta.SalaLobby);
            string[] versiones = Cadenas(p, ParConsulta.SalaVersionApp);
            int[] jugadores = Enteros(p, ParConsulta.SalaJugadores);
            int[] maximos = Enteros(p, ParConsulta.SalaMaximo);
            bool[] abiertas = Booleanos(p, ParConsulta.SalaAbierta);
            bool[] visibles = Booleanos(p, ParConsulta.SalaVisible);
            Dictionary<string, List<EntradaGp>> props = new Dictionary<string, List<EntradaGp>>();
            if (p.TryGetValue(ParConsulta.SalaPropiedades, out v) && v.EsTipo(TipoGp.Hashtable))
            {
                foreach (EntradaGp e in v.ComoHashtable())
                {
                    if (!e.Clave.EsTipo(TipoGp.String) || !e.Valor.EsTipo(TipoGp.Hashtable)) continue;
                    List<EntradaGp> pr = e.Valor.ComoHashtable();
                    if (pr.Count > MaximoPropiedadesPorSala)
                    {
                        r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                        r.Detalle = "una sala de la respuesta trae " + pr.Count + " propiedades de lobby (un ServidorLan manda como mucho " + MaximoPropiedadesPorSala + ")";
                        return r;
                    }
                    props[e.Clave.ComoString()] = pr;
                }
            }
            for (int i = 0; i < nombres.Length; i++)
            {
                SalaConsultada s = new SalaConsultada();
                s.Nombre = nombres[i];
                s.Lobby = Elemento(lobbies, i);
                s.VersionApp = Elemento(versiones, i);
                s.Jugadores = jugadores != null && i < jugadores.Length ? jugadores[i] : 0;
                s.Maximo = maximos != null && i < maximos.Length ? maximos[i] : 0;
                s.Abierta = abiertas == null || i >= abiertas.Length || abiertas[i];
                s.Visible = visibles == null || i >= visibles.Length || visibles[i];
                List<EntradaGp> pr;
                if (props.TryGetValue(s.Nombre, out pr))
                {
                    s.EstadoJuego = PropInt(pr, ClaveEstado);
                    s.Prision = PropInt(pr, ClavePrision);
                    s.TipoPartida = PropInt(pr, ClaveTipo);
                    s.ClavePrision = PropCadena(pr, ClaveNombrePrision);
                    s.NombreAnfitrionSala = PropCadena(pr, ClaveAnfitrion);
                }
                info.Salas.Add(s);
            }
            r.Info = info;
            r.Resultado = ResultadoConsulta.Ok;
            r.Detalle = "ok: " + info.Salas.Count + " salas";
            return r;
        }

        // ------------------------------------------------------------------ lectura de parámetros

        private static string Cadena(Dictionary<byte, ValorGp> p, byte k)
        {
            ValorGp v;
            return p.TryGetValue(k, out v) && v.EsTipo(TipoGp.String) ? v.ComoString() : null;
        }

        private static string[] Cadenas(Dictionary<byte, ValorGp> p, byte k)
        {
            ValorGp v;
            if (!p.TryGetValue(k, out v) || !(v.EsTipo(TipoGp.Strings) || v.EsTipo(TipoGp.Arreglo))) return null;
            try { return v.ComoStrings(); }
            catch (FormatoGpException) { return null; }
        }

        private static int[] Enteros(Dictionary<byte, ValorGp> p, byte k)
        {
            ValorGp v;
            if (!p.TryGetValue(k, out v) || !(v.EsTipo(TipoGp.Ints) || v.EsTipo(TipoGp.Arreglo))) return null;
            try { return v.ComoInts(); }
            catch (FormatoGpException) { return null; }
        }

        private static bool[] Booleanos(Dictionary<byte, ValorGp> p, byte k)
        {
            ValorGp v;
            if (!p.TryGetValue(k, out v) || !v.EsTipo(TipoGp.Arreglo) || v.Largo < 4 || v.Buf[v.Inicio + 3] != TipoGp.Bool) return null;
            int n = LectorGp.LeerShort(v.Buf, v.Inicio + 1);
            if (n < 0 || 4 + n > v.Largo) return null;
            bool[] r = new bool[n];
            for (int i = 0; i < n; i++) r[i] = v.Buf[v.Inicio + 4 + i] != 0;
            return r;
        }

        private static string Elemento(string[] a, int i)
        {
            return a != null && i < a.Length ? a[i] : null;
        }

        /// <summary>Busca una clave de texto comparando la clave en bruto (tipo, longitud y bytes): una clave larga se descarta por su longitud sin decodificarla (R6).</summary>
        private static ValorGp Prop(List<EntradaGp> pr, ValorGp clave)
        {
            for (int i = 0; i < pr.Count; i++)
            {
                if (pr[i].Clave.IgualA(clave)) return pr[i].Valor;
            }
            return new ValorGp();
        }

        private static int PropInt(List<EntradaGp> pr, ValorGp clave)
        {
            ValorGp v = Prop(pr, clave);
            if (v.EsTipo(TipoGp.Int)) return v.ComoInt();
            if (v.EsTipo(TipoGp.Byte)) return v.ComoByte();
            return -1;
        }

        private static string PropCadena(List<EntradaGp> pr, ValorGp clave)
        {
            ValorGp v = Prop(pr, clave);
            return v.EsTipo(TipoGp.String) ? v.ComoString() : null;
        }

        // ------------------------------------------------------------------ transporte

        private static byte[] Trama(byte tipo, byte[] cuerpo)
        {
            byte[] t = new byte[9 + cuerpo.Length];
            t[0] = 0xFB;
            EscritorGp.PonerInt(t, 1, t.Length);
            t[5] = 0;
            t[6] = 1;
            t[7] = 0xF3;
            t[8] = tipo;
            Buffer.BlockCopy(cuerpo, 0, t, 9, cuerpo.Length);
            return t;
        }

        /// <summary>Mensaje de inicio como el de TPeer (PeerBase.cs:307-337): protocolo 1.6 y el nombre de aplicación.</summary>
        private static byte[] TramaInicio()
        {
            byte[] datos = new byte[39];
            datos[0] = 1;
            datos[1] = 6;
            datos[2] = 0x1F;
            datos[3] = 0x41;
            datos[4] = 1;
            datos[5] = 9;
            datos[6] = 0;
            byte[] app = Encoding.ASCII.GetBytes(NombreAplicacion);
            Buffer.BlockCopy(app, 0, datos, 7, Math.Min(32, app.Length));
            return Trama(TipoMensaje.Init, datos);
        }

        private static void Enviar(Socket s, byte[] b)
        {
            int enviados = 0;
            while (enviados < b.Length)
            {
                int n = s.Send(b, enviados, b.Length - enviados, SocketFlags.None);
                if (n <= 0) throw new SocketException((int)SocketError.ConnectionReset);
                enviados += n;
            }
        }

        /// <summary>El socket de la consulta y cuántos bytes ha mandado la otra parte (para el detalle de un corte).</summary>
        private sealed class Canal
        {
            public Socket S;
            public long Recibidos;
        }

        /// <summary>Lee la siguiente trama FB (los pings F0 se saltan) antes de limite (TickCount). false = falló, con r ya rellena.</summary>
        private static bool LeerTrama(Canal c, int limite, out byte tipo, out byte[] cuerpo, RespuestaConsulta r)
        {
            tipo = 0;
            cuerpo = null;
            byte[] cab = new byte[9];
            while (true)
            {
                if (!Leer(c, cab, 0, 1, limite, r)) return false;
                if (cab[0] == 0xF0)
                {
                    if (!Leer(c, cab, 1, 8, limite, r)) return false;
                    continue;
                }
                if (cab[0] == ParConsulta.MarcaRechazo[0] && c.Recibidos == 1)
                {
                    LeerMarca(c, limite, r);
                    return false;
                }
                if (cab[0] != 0xFB)
                {
                    r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                    r.Detalle = "contestó algo que no es Photon (primer byte 0x" + cab[0].ToString("X2") + ")";
                    return false;
                }
                if (!Leer(c, cab, 1, 8, limite, r)) return false;
                int total = LectorGp.LeerInt(cab, 1);
                if (total < 9 || total > MaximoTrama || cab[7] != 0xF3)
                {
                    r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                    r.Detalle = "trama no válida (longitud " + total + ")";
                    return false;
                }
                tipo = (byte)(cab[8] & 0x7F);
                cuerpo = new byte[total - 9];
                if (!Leer(c, cuerpo, 0, cuerpo.Length, limite, r)) return false;
                return true;
            }
        }

        /// <summary>
        /// F1/F2: lo primero que llegó es el primer byte de la marca de rechazo (ParConsulta.MarcaRechazo); se lee el resto.
        /// Entera = Rechazada: el filtro de un ServidorLan no le deja entrar. Otra cosa, o cortada a medias = NoEsPartidaLan.
        /// </summary>
        private static void LeerMarca(Canal c, int limite, RespuestaConsulta r)
        {
            byte[] m = ParConsulta.MarcaRechazo;
            byte[] resto = new byte[m.Length - 1];
            if (!Leer(c, resto, 0, resto.Length, limite, r)) return; // cortada a medias o sin tiempo: r ya dice qué
            for (int i = 0; i < resto.Length; i++)
            {
                if (resto[i] == m[i + 1]) continue;
                r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                r.Detalle = "contestó algo que no es Photon (empieza como la marca de rechazo y sigue distinto)";
                return;
            }
            r.Resultado = ResultadoConsulta.Rechazada;
            r.Detalle = "el filtro de direcciones del anfitrión no le deja entrar (marca de rechazo)";
        }

        private static bool Leer(Canal c, byte[] b, int off, int n, int limite, RespuestaConsulta r)
        {
            int leidos = 0;
            while (leidos < n)
            {
                int queda = limite - Environment.TickCount;
                if (queda <= 0 || !c.S.Poll(Math.Min(queda, 250) * 1000, SelectMode.SelectRead))
                {
                    if (limite - Environment.TickCount > 0) continue;
                    r.Resultado = ResultadoConsulta.SinRespuesta;
                    r.Detalle = "conectó pero no contestó a tiempo";
                    return false;
                }
                int k;
                string corte = null;
                try
                {
                    k = c.S.Receive(b, off + leidos, n - leidos, SocketFlags.None);
                    if (k == 0) corte = "cerró la conexión sin contestar";
                }
                catch (SocketException e)
                {
                    k = 0;
                    corte = "al recibir: " + e.SocketErrorCode;
                }
                if (corte != null)
                {
                    // F1/F2: un corte no es «no te deja entrar»: el filtro de un ServidorLan lo dice con su marca (LeerMarca).
                    // Sin un byte suyo es otro programa que acepta y cierra, o un ServidorLan con el tope de conexiones lleno
                    // (caso conocido, SERVIDOR.md); con algo ya recibido, otro programa u otra versión cortando a media consulta.
                    r.Resultado = ResultadoConsulta.NoEsPartidaLan;
                    r.Detalle = c.Recibidos == 0 ? "conectó y cortó sin mandar nada (" + corte + ")" : corte;
                    return false;
                }
                c.Recibidos += k;
                leidos += k;
            }
            return true;
        }
    }
}
