// Lógica LoadBalancing que necesita este juego (PROTOCOLO-PHOTON.md §6-§8, RED-DEL-JUEGO.md §3-§4).
// Maestro y servidor de juego comparten estado: es el mismo proceso (ARQUITECTURA D5).
// Todos los métodos se llaman con Nucleo.Cerrojo tomado.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using ServidorLan.Gp;
using ServidorLan.Red;

namespace ServidorLan.Lb
{
    internal sealed class LogicaLb
    {
        private readonly Nucleo n;
        private readonly List<Sala> salas = new List<Sala>();
        private long ordenSalas;

        // Límites contra un cliente hostil: todo esto se recorre con el cerrojo global tomado (el juego usa ~25 claves,
        // filtros de 1 clave y Hashtables de RPC de ~6).
        internal const int MaximoClaves = 1000;
        internal const int MaximoEntradasFiltro = 64;
        /// <summary>Códigos de evento que un cliente puede mandar: los del juego y los de PUN (200-211, PunEvent.cs). Los demás los genera el servidor (255 Join, 254 Leave…).</summary>
        internal const byte MaximoCodigoEvento = 211;
        /// <summary>ChangeGroups: un byte solo tiene 256 valores; una lista más larga solo repite (y cada vuelta toca un HashSet con el cerrojo tomado).</summary>
        internal const int MaximoGrupos = 256;
        /// <summary>
        /// Trabajo máximo (bytes comparados o leídos) de un RemoveFromRoomCache que filtra por contenido (245). Sin él, una caché
        /// llena de eventos con 256 entradas casi iguales contra un filtro de 64 claves eran ~10^9 comparaciones con el cerrojo
        /// tomado (R2; M17: 1,6 s con 2500 eventos). Lo legítimo es mil veces menos: PUN filtra con una clave ({0: viewID},
        /// 10 B; NetworkingPeer.OpCleanRpcBuffer) eventos de ≤ 9 entradas. Agotado, se deja de buscar y lo que queda no se quita.
        /// </summary>
        internal const long PresupuestoFiltroCache = 4L * 1000 * 1000;

        /// <summary>Tope de claves y (R2) de longitud de cada clave de una tabla de propiedades que manda el cliente.</summary>
        private string ComprobarClaves(List<EntradaGp> l, string que)
        {
            if (l == null) return null;
            if (l.Count > MaximoClaves) return que + ": más de " + MaximoClaves + " claves";
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i].Clave.Largo > n.Op.MaximoBytesClavePropiedad)
                {
                    return que + ": una clave de " + l[i].Clave.Largo + " bytes, más que el tope de " + n.Op.MaximoBytesClavePropiedad + " (MaximoBytesClavePropiedad)";
                }
            }
            return null;
        }

        /// <summary>
        /// La propiedad de sala 250 (ValidarBienConocidas ya comprobó que es string[]): R2, tope de entradas (cada una se busca
        /// en la sala en cada consulta LAN y lista 217); R4, cada entrada cabe al volver a escribirla.
        /// </summary>
        private string ComprobarListadas(List<EntradaGp> cambios)
        {
            for (int i = 0; i < cambios.Count; i++)
            {
                ValorGp k = cambios[i].Clave;
                ValorGp v = cambios[i].Valor;
                if (!k.EsTipo(TipoGp.Byte) || k.Largo != 2 || k.Buf[k.Inicio + 1] != PropSala.ListadasEnLobby || v.EsNulo) continue;
                int cuenta = LectorGp.LeerShort(v.Buf, v.Inicio + 1); // 61 n … y 79 n 73 …: la cuenta va en el mismo sitio
                if (cuenta > n.Op.MaximoClavesListadasEnLobby)
                {
                    return "la propiedad de sala 250 lista " + cuenta + " claves, más que el tope de " + n.Op.MaximoClavesListadasEnLobby + " (MaximoClavesListadasEnLobby)";
                }
                string[] listadas = v.ComoStrings();
                for (int j = 0; j < listadas.Length; j++)
                {
                    string mala = CadenaQueNoCabe(listadas[j], "la clave listada n.º " + j + " de la propiedad 250");
                    if (mala != null) return mala;
                }
            }
            return null;
        }

        /// <summary>
        /// R3/R4: una cadena que se guarda y se vuelve a escribir tiene que caber al re-codificarla (el UTF-8 inválido se lee
        /// con U+FFFD, de 3 bytes: puede triplicarse y pasar de los 32 767 de una cadena). null si cabe.
        /// </summary>
        private string CadenaQueNoCabe(string s, string que)
        {
            if (s == null) return null;
            int tope = Math.Min(n.Op.MaximoBytesCadena, short.MaxValue);
            int b = Encoding.UTF8.GetByteCount(s);
            if (b > tope) return que + " ocupa " + b + " bytes en UTF-8, más que el tope de " + tope + " (MaximoBytesCadena)";
            return null;
        }

        private static bool Gastar(ref long presupuesto, long coste)
        {
            if (coste > presupuesto)
            {
                presupuesto = 0;
                return false;
            }
            presupuesto -= coste;
            return true;
        }

        /// <summary>Número de claves que tendrían las propiedades tras fusionar los cambios.</summary>
        private static int ClavesTrasFusion(PropiedadesGp props, List<EntradaGp> cambios)
        {
            int n = props.Cuenta;
            for (int i = 0; i < cambios.Count; i++)
            {
                ValorGp v;
                bool existe = props.Obtener(cambios[i].Clave, out v);
                if (cambios[i].Valor.EsNulo) { if (existe) n--; }
                else if (!existe) n++;
            }
            return n;
        }

        private static void RecalcularCache(Sala s)
        {
            long t = 0;
            for (int i = 0; i < s.CacheEventos.Count; i++) t += s.CacheEventos[i].Tamano;
            s.BytesEnCache = t;
        }

        /// <summary>Bytes (propiedades y caché) de todas las salas sin nadie de este PC. Pocas salas: una por conexión como mucho.</summary>
        private long BytesSalasSinAnfitrion()
        {
            long t = 0;
            for (int i = 0; i < salas.Count; i++)
            {
                if (!salas[i].TieneAnfitrion()) t += salas[i].BytesPropiedades() + salas[i].BytesEnCache;
            }
            return t;
        }

        /// <summary>
        /// R1: ¿cabe que la sala s (null = una nueva) guarde 'nuevos' bytes más de propiedades? conAnfitrion = tendrá a alguien
        /// de este PC tras la operación (entonces no cuenta el tope global). null si cabe; si no, el motivo para el -2.
        /// </summary>
        private string TopeDeBytes(Sala s, long nuevos, bool conAnfitrion)
        {
            long enSala = (s == null ? 0 : s.BytesPropiedades()) + nuevos;
            if (enSala > n.Op.MaximoBytesPropiedadesPorSala)
            {
                return "la sala tendría " + enSala + " bytes de propiedades, más que el tope de " + n.Op.MaximoBytesPropiedadesPorSala + " (MaximoBytesPropiedadesPorSala)";
            }
            if (!conAnfitrion)
            {
                long global = BytesSalasSinAnfitrion() + nuevos;
                if (global > n.Op.MaximoBytesSalasSinAnfitrion)
                {
                    return "las salas sin el anfitrión guardarían " + global + " bytes, más que el tope de " + n.Op.MaximoBytesSalasSinAnfitrion + " (MaximoBytesSalasSinAnfitrion)";
                }
            }
            return null;
        }

        /// <summary>R1 al crear (s = null: cuentan 248 y 249) o al entrar en una sala que existe (solo 249).</summary>
        private string TopeAlEntrar(Sala s, PeticionGp p, Conexion c)
        {
            long nuevos = PropiedadesGp.BytesDe(p.Hashtable(Par.PropsActor));
            if (s == null) nuevos += PropiedadesGp.BytesDe(p.Hashtable(Par.PropsSala));
            if (nuevos <= 0) return null;
            return TopeDeBytes(s, nuevos, c.EsAnfitrion || (s != null && s.TieneAnfitrion()));
        }

        /// <summary>
        /// Fusiona los cambios y los deshace si la sala pasa un tope de bytes (R1). Se mide después de aplicar: así una clave
        /// repetida en la misma tabla no engaña a la cuenta. Lo que no hace crecer (reemplazar, borrar) nunca se rechaza.
        /// </summary>
        private string FusionarConTope(Sala s, PropiedadesGp destino, List<EntradaGp> cambios)
        {
            long antes = destino.BytesTotales;
            PropiedadesGp.Copia copia = destino.Guardar();
            destino.Fusionar(cambios);
            if (destino.BytesTotales <= antes) return null;
            string tope = TopeDeBytes(s, 0, s.TieneAnfitrion());
            if (tope != null) destino.Restaurar(copia);
            return tope;
        }

        public LogicaLb(Nucleo nucleo)
        {
            n = nucleo;
        }

        // ------------------------------------------------------------------ entrada

        public void Atender(Conexion c, PeticionGp p, bool llegoCifrada, byte canal)
        {
            if (c.Retirada) return;
            bool cif = llegoCifrada && n.Op.CifrarSalida;
            if (n.ProtocoloActivo)
            {
                n.Protocolo(c.Etiqueta + " <- op " + p.Codigo + (llegoCifrada ? " (cifrada)" : "") + " canal " + canal + " " + DescribirParametros(p));
            }
            try
            {
                if (p.Codigo == Op.ConsultaLan)
                {
                    if (!c.EsMaestro)
                    {
                        // F7: aquí no se busca la partida (el invitado escribió el puerto del anfitrión + 1). Se dice, sin datos
                        // de la partida ni apuntarlo como «te está buscando»: el invitado ve «comprueba la dirección y el puerto».
                        c.EsConsulta = true;
                        Responder(c, Op.ConsultaLan, ParConsulta.CodigoEscuchaDeJuego, "esta es la escucha de juego: la consulta LAN va al puerto del maestro", null, cif, canal);
                        return;
                    }
                    // Antes de autenticar a propósito: el plugin del invitado pregunta sin ser todavía un cliente de PUN.
                    // R7: si pregunta otro equipo, el anfitrión lo ve en el estado (con el nombre que mande, ya limpio).
                    if (!c.EsAnfitrion) n.ConsultasDeOtros.Anotar(c.DireccionRemota, c.IpLocal, ConsultaLan.LimpiarNombre(p.Cadena(ParConsulta.NombreQuienPregunta)));
                    Consulta(c, cif, canal);
                    return;
                }
                if (!c.Autenticada && p.Codigo != Op.Authenticate)
                {
                    Responder(c, p.Codigo, Err.NoPermitidoEnEsteEstado, "primero hay que autenticarse (op 230)", null, cif, canal);
                    return;
                }
                switch (p.Codigo)
                {
                    case Op.Authenticate:
                        Autenticar(c, p, cif, canal);
                        break;
                    case Op.JoinLobby:
                    case Op.LeaveLobby:
                        Responder(c, p.Codigo, Err.Ok, null, null, cif, canal);
                        break;
                    case Op.CreateGame:
                        if (c.EsMaestro) CrearEnMaestro(c, p, cif, canal);
                        else CrearEnJuego(c, p, cif, canal);
                        break;
                    case Op.JoinGame:
                        if (c.EsMaestro) UnirseEnMaestro(c, p, cif, canal);
                        else UnirseEnJuego(c, p, cif, canal);
                        break;
                    case Op.JoinRandomGame:
                        if (c.EsMaestro) Aleatoria(c, p, cif, canal);
                        else Responder(c, p.Codigo, Err.OperacionInvalida, "JoinRandomGame solo en el maestro", null, cif, canal);
                        break;
                    case Op.GetGameList:
                        ListaSalas(c, p, cif, canal);
                        break;
                    case Op.FindFriends:
                        Amigos(c, p, cif, canal);
                        break;
                    case Op.RaiseEvent:
                        Evento(c, p, llegoCifrada, canal);
                        break;
                    case Op.SetProperties:
                        Propiedades(c, p, cif, canal);
                        break;
                    case Op.ChangeGroups:
                        Grupos(c, p);
                        break;
                    case Op.Leave:
                        Responder(c, Op.Leave, Err.Ok, null, null, cif, canal);
                        SacarDeSala(c, "Leave");
                        break;
                    default:
                        Responder(c, p.Codigo, Err.OperacionInvalida, "operación " + p.Codigo + " no soportada por ServidorLan", null, cif, canal);
                        break;
                }
            }
            catch (FormatoGpException e)
            {
                n.ContarError();
                n.Info(c.Etiqueta + ": op " + p.Codigo + " con un parámetro mal formado: " + e.Message);
                Responder(c, p.Codigo, Err.OperacionInvalida, "parámetro mal formado: " + e.Message, null, cif, canal);
            }
            catch (Exception e)
            {
                n.ContarError();
                n.Info(c.Etiqueta + ": error interno atendiendo la op " + p.Codigo + ": " + e);
                Responder(c, p.Codigo, Err.ErrorInterno, "error interno del servidor", null, cif, canal);
            }
        }

        public void AlDesconectar(Conexion c)
        {
            c.Retirada = true;
            SacarDeSala(c, "desconexión");
        }

        public void Vaciar()
        {
            salas.Clear();
        }

        // ------------------------------------------------------------------ comunes

        private void Responder(Conexion c, byte op, short retorno, string mensaje, ParametrosGp p, bool cifrar, byte canal)
        {
            byte[] cuerpo = MensajesGp.Respuesta(op, retorno, mensaje, p);
            if (n.ProtocoloActivo)
            {
                n.Protocolo(c.Etiqueta + " -> resp " + op + " rc " + retorno + (mensaje != null ? " '" + mensaje + "'" : "") + (p != null ? " " + p.Describir() : "") + " (" + cuerpo.Length + " B" + (cifrar ? ", cifrada" : "") + ")");
            }
            c.Enviar(TipoMensaje.RespuestaOperacion, cuerpo, cifrar, canal);
        }

        private string DireccionJuego(Conexion c)
        {
            string ip = n.Op.DireccionJuegoAnunciada;
            if (string.IsNullOrEmpty(ip)) ip = c.DireccionLocal;
            return ip + ":" + n.Op.PuertoJuegoEfectivo;
        }

        private bool MismaVersion(Sala s, Conexion c)
        {
            if (!n.Op.SepararPorVersion || s.VersionApp == null || c.VersionApp == null) return true;
            return string.Equals(s.VersionApp, c.VersionApp, StringComparison.Ordinal);
        }

        private Sala BuscarSalaPorNombre(string nombre)
        {
            for (int i = 0; i < salas.Count; i++)
            {
                if (string.Equals(salas[i].Nombre, nombre, StringComparison.Ordinal)) return salas[i];
            }
            return null;
        }

        private Sala BuscarSala(string nombre, Conexion c)
        {
            Sala s = BuscarSalaPorNombre(nombre);
            if (s != null && !MismaVersion(s, c)) return null;
            return s;
        }

        private short PuedeEntrar(Sala s, out string motivo)
        {
            if (!s.Abierta)
            {
                motivo = "la sala está cerrada";
                return Err.SalaCerrada;
            }
            if (s.Llena(n.Op.TopeJugadoresPorSala))
            {
                motivo = "la sala está llena (" + s.Actores.Count + "/" + s.MaximoEfectivo(n.Op.TopeJugadoresPorSala) + ")";
                return Err.SalaLlena;
            }
            motivo = null;
            return Err.Ok;
        }

        private static string DescribirParametros(PeticionGp p)
        {
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<byte, ValorGp> kv in p.Parametros)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(kv.Key).Append('=');
                // El AppId (224) y el testigo (221) no se registran ni de tamaño.
                if (kv.Key == Par.AppId || kv.Key == Par.Token) sb.Append("(oculto)");
                else sb.Append(kv.Value.Describir());
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ autenticación

        private void Autenticar(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            // Siempre correcta: el juego no autentica nada (RED-DEL-JUEGO.md §2). El AppId (224) ni se mira.
            string version = p.Cadena(Par.VersionApp);
            string uid = p.Cadena(Par.UserId);
            bool propio = !string.IsNullOrEmpty(uid);
            if (!propio) uid = c.UserId;
            if (string.IsNullOrEmpty(uid)) uid = Guid.NewGuid().ToString();
            // R3: el userId vuelve a escribirse en esta respuesta y, con PublishUserId, en la de cada uno que entre en su
            // sala: si no cabe, se rechaza ANTES de tocar el estado (antes quedaba autenticada con un -1 y su actor
            // hacía fallar Entrar a todos).
            // R4: la versión pasa a cada sala que cree esta conexión y la consulta LAN la vuelve a escribir.
            string mala = CadenaQueNoCabe(uid, "el userId (225)") ?? CadenaQueNoCabe(version, "la versión de app (220)");
            if (mala != null)
            {
                Responder(c, Op.Authenticate, Err.OperacionInvalida, mala, null, cif, canal);
                return;
            }
            ParametrosGp r = new ParametrosGp().Poner(Par.UserId, ValorGp.DeString(uid));
            c.UserId = uid;
            if (version != null) c.VersionApp = version;
            c.Autenticada = true;
            Responder(c, Op.Authenticate, Err.Ok, null, r, cif, canal);
            n.Info(c.Etiqueta + " autenticada: versión de app '" + (version ?? "(sin versión)") + "', userId " + (propio ? "del cliente" : "generado"));
        }

        // ------------------------------------------------------------------ maestro

        private void CrearEnMaestro(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            string nombre = p.Cadena(Par.NombreSala);
            if (string.IsNullOrEmpty(nombre)) nombre = Guid.NewGuid().ToString();
            string mala = CadenaQueNoCabe(nombre, "el nombre de sala (255)");
            if (mala != null)
            {
                Responder(c, Op.CreateGame, Err.OperacionInvalida, mala, null, cif, canal);
                return;
            }
            if (BuscarSalaPorNombre(nombre) != null)
            {
                Responder(c, Op.CreateGame, Err.SalaYaExiste, "ya existe una sala con ese nombre", null, cif, canal);
                return;
            }
            ParametrosGp r = new ParametrosGp()
                .Poner(Par.DireccionServidor, ValorGp.DeString(DireccionJuego(c)))
                .Poner(Par.NombreSala, ValorGp.DeString(nombre));
            Responder(c, Op.CreateGame, Err.Ok, null, r, cif, canal);
        }

        private void UnirseEnMaestro(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            string nombre = p.Cadena(Par.NombreSala);
            byte modo = p.Byte(Par.ModoUnion, 0);
            if (string.IsNullOrEmpty(nombre))
            {
                Responder(c, Op.JoinGame, Err.SalaNoExiste, "falta el nombre de la sala (255)", null, cif, canal);
                return;
            }
            Sala s = BuscarSala(nombre, c);
            if (s == null)
            {
                if (modo != 1)
                {
                    Responder(c, Op.JoinGame, Err.SalaNoExiste, "la sala no existe", null, cif, canal);
                    return;
                }
            }
            else
            {
                string motivo;
                short rc = PuedeEntrar(s, out motivo);
                if (rc != Err.Ok)
                {
                    Responder(c, Op.JoinGame, rc, motivo, null, cif, canal);
                    return;
                }
            }
            Responder(c, Op.JoinGame, Err.Ok, null, new ParametrosGp().Poner(Par.DireccionServidor, ValorGp.DeString(DireccionJuego(c))), cif, canal);
        }

        private void Aleatoria(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            // Básica: primera sala (por orden de creación) del mismo lobby, abierta, visible, con sitio y con las
            // propiedades esperadas. El filtro SQL (245) y el modo de emparejamiento (223) se ignoran.
            string lobby = p.Cadena(Par.NombreLobby) ?? string.Empty;
            List<EntradaGp> esperadas = p.Hashtable(Par.PropsSala);
            string malas = ComprobarClaves(esperadas, "propiedades esperadas");
            // R2: se buscan en cada sala; el juego no manda ninguna (T17NetJoinFilterRoomAgent.cs:58 pasa null).
            if (malas == null && esperadas != null && esperadas.Count > MaximoEntradasFiltro) malas = "JoinRandom con más de " + MaximoEntradasFiltro + " propiedades esperadas";
            if (malas != null)
            {
                Responder(c, Op.JoinRandomGame, Err.OperacionInvalida, malas, null, cif, canal);
                return;
            }
            for (int i = 0; i < salas.Count; i++)
            {
                Sala s = salas[i];
                if (!MismaVersion(s, c) || s.Lobby != lobby) continue;
                if (!s.Abierta || !s.Visible || s.Llena(n.Op.TopeJugadoresPorSala)) continue;
                if (esperadas != null && !s.Props.CoincidenEsperadas(esperadas)) continue;
                ParametrosGp r = new ParametrosGp()
                    .Poner(Par.NombreSala, ValorGp.DeString(s.Nombre))
                    .Poner(Par.DireccionServidor, ValorGp.DeString(DireccionJuego(c)));
                Responder(c, Op.JoinRandomGame, Err.Ok, null, r, cif, canal);
                return;
            }
            Responder(c, Op.JoinRandomGame, Err.NingunaSalaLibre, "no hay ninguna sala libre", null, cif, canal);
        }

        private void ListaSalas(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            // Todas las salas del lobby pedido, también las no visibles (en LAN las «privadas» deben encontrarse).
            // El filtro SQL (245) se ignora salvo el nombre del lobby (213).
            string lobby = p.Cadena(Par.NombreLobby) ?? string.Empty;
            List<Sala> lista = new List<Sala>();
            for (int i = 0; i < salas.Count; i++)
            {
                if (MismaVersion(salas[i], c) && salas[i].Lobby == lobby) lista.Add(salas[i]);
            }
            EscritorGp e = new EscritorGp(256);
            e.CabeceraHashtable(lista.Count);
            for (int i = 0; i < lista.Count; i++)
            {
                e.ValorString(lista[i].Nombre);
                e.Hashtable(PropsDeLobby(lista[i]));
            }
            Responder(c, Op.GetGameList, Err.Ok, null, new ParametrosGp().Poner(Par.ListaSalas, ValorGp.De(e.ToArray())), cif, canal);
        }

        private List<EntradaGp> PropsDeLobby(Sala s)
        {
            List<EntradaGp> r = new List<EntradaGp>();
            r.Add(new EntradaGp(ValorGp.DeByte(PropSala.MaxJugadores), ValorGp.DeByte((byte)Math.Min(255, s.MaximoEfectivo(n.Op.TopeJugadoresPorSala)))));
            r.Add(new EntradaGp(ValorGp.DeByte(PropSala.NumJugadores), ValorGp.DeByte((byte)Math.Min(255, s.Actores.Count))));
            r.Add(new EntradaGp(ValorGp.DeByte(PropSala.Abierta), ValorGp.DeBool(s.Abierta)));
            r.Add(new EntradaGp(ValorGp.DeByte(PropSala.Visible), ValorGp.DeBool(s.Visible)));
            long listados = 0;
            for (int i = 0; i < s.ListadasEnLobby.Length; i++)
            {
                if (s.ListadasEnLobby[i] == null) continue;
                ValorGp clave = ValorGp.DeString(s.ListadasEnLobby[i]);
                ValorGp v;
                if (!s.Props.Obtener(clave, out v)) continue;
                // R1: esto se copia en cada consulta LAN y lista 217; lo que pase de MaximoBytesLobbyPorSala no se lista.
                long tam = clave.Largo + v.Largo;
                if (listados + tam > n.Op.MaximoBytesLobbyPorSala) continue;
                listados += tam;
                r.Add(new EntradaGp(clave, v));
            }
            return r;
        }

        /// <summary>
        /// Consulta LAN (op 120, ParConsulta): versión del juego y del mod del anfitrión, su nombre y TODAS las salas (de
        /// cualquier versión: decide el invitado), con sus propiedades de lobby en bruto. No cambia nada del servidor.
        /// </summary>
        private void Consulta(Conexion c, bool cif, byte canal)
        {
            c.EsConsulta = true;
            n.ContarConsulta();
            int k = salas.Count;
            string[] nombres = new string[k], lobbies = new string[k], versiones = new string[k];
            int[] jugadores = new int[k], maximos = new int[k];
            bool[] abiertas = new bool[k], visibles = new bool[k];
            EscritorGp props = new EscritorGp(256);
            props.CabeceraHashtable(k);
            for (int i = 0; i < k; i++)
            {
                Sala s = salas[i];
                nombres[i] = s.Nombre;
                lobbies[i] = s.Lobby ?? string.Empty;
                versiones[i] = s.VersionApp ?? string.Empty;
                jugadores[i] = s.Actores.Count;
                maximos[i] = s.MaximoEfectivo(n.Op.TopeJugadoresPorSala);
                abiertas[i] = s.Abierta;
                visibles[i] = s.Visible;
                props.ValorString(s.Nombre);
                props.Hashtable(PropsDeLobby(s));
            }
            ParametrosGp r = new ParametrosGp()
                .Poner(ParConsulta.ClaveFormato, ValorGp.DeString(ParConsulta.Formato))
                .Poner(ParConsulta.TopeJugadores, ValorGp.DeInt(n.Op.TopeJugadoresPorSala))
                .Poner(ParConsulta.VersionServidor, ValorGp.DeString(Servidor.Version))
                .Poner(ParConsulta.SalaNombre, ValorGp.DeStrings(nombres))
                .Poner(ParConsulta.SalaLobby, ValorGp.DeStrings(lobbies))
                .Poner(ParConsulta.SalaJugadores, ValorGp.DeInts(jugadores))
                .Poner(ParConsulta.SalaMaximo, ValorGp.DeInts(maximos))
                .Poner(ParConsulta.SalaAbierta, ValorGp.DeBools(abiertas))
                .Poner(ParConsulta.SalaVisible, ValorGp.DeBools(visibles))
                .Poner(ParConsulta.SalaVersionApp, ValorGp.DeStrings(versiones))
                .Poner(ParConsulta.SalaPropiedades, ValorGp.De(props.ToArray()));
            if (!string.IsNullOrEmpty(n.Op.VersionJuego)) r.Poner(ParConsulta.VersionJuego, ValorGp.DeString(n.Op.VersionJuego));
            if (!string.IsNullOrEmpty(n.Op.VersionMod)) r.Poner(ParConsulta.VersionMod, ValorGp.DeString(n.Op.VersionMod));
            string anfitrion = n.NombreAnfitrion;
            if (!string.IsNullOrEmpty(anfitrion)) r.Poner(ParConsulta.NombreAnfitrion, ValorGp.DeString(anfitrion));
            Responder(c, Op.ConsultaLan, Err.Ok, null, r, cif, canal);
            if (n.ProtocoloActivo) n.Protocolo(c.Etiqueta + " consulta LAN: " + k + " salas");
        }

        private void Amigos(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            // Siempre «no encontrado», con la misma longitud que la petición (NetworkingPeer.cs:1364-1394).
            string[] ids = p.Cadenas(Par.AmigosIds) ?? new string[0];
            bool[] enLinea = new bool[ids.Length];
            string[] salasAmigos = new string[ids.Length];
            for (int i = 0; i < salasAmigos.Length; i++) salasAmigos[i] = string.Empty;
            ParametrosGp r = new ParametrosGp()
                .Poner(Par.AmigosIds, ValorGp.DeBools(enLinea))
                .Poner(Par.AmigosSalas, ValorGp.DeStrings(salasAmigos));
            Responder(c, Op.FindFriends, Err.Ok, null, r, cif, canal);
        }

        // ------------------------------------------------------------------ servidor de juego: entrar

        private Sala NuevaSala(string nombre, PeticionGp p, Conexion c, out string error)
        {
            // R4: el nombre y el lobby se vuelven a escribir en cada consulta LAN y lista 217 (a todos): si no caben, nadie
            // más podría consultar mientras exista la sala.
            error = CadenaQueNoCabe(nombre, "el nombre de sala (255)") ?? CadenaQueNoCabe(p.Cadena(Par.NombreLobby), "el lobby (213)");
            if (error != null) return null;
            List<EntradaGp> opciones = p.Hashtable(Par.PropsSala);
            if (opciones != null)
            {
                error = ComprobarClaves(opciones, "propiedades de sala") ?? Sala.ValidarBienConocidas(opciones) ?? ComprobarListadas(opciones);
                if (error != null) return null;
            }
            Sala s = new Sala(nombre, p.Cadena(Par.NombreLobby), p.Byte(Par.TipoLobby, 0), c.VersionApp, ++ordenSalas);
            if (opciones != null) s.Props.Fusionar(opciones);
            s.LimpiarCacheAlSalir = p.Bool(Par.LimpiarCache, true);
            s.PublicarUserId = p.Bool(Par.PublicarUserId, false);
            s.ReleerBienConocidas();
            error = null;
            return s;
        }

        /// <summary>Propiedades del actor que entra (249): se validan antes de crear la sala o de añadir al actor.</summary>
        private string ValidarEntrada(PeticionGp p)
        {
            List<EntradaGp> props = p.Hashtable(Par.PropsActor);
            if (props == null) return null;
            return ComprobarClaves(props, "propiedades de actor") ?? Sala.ValidarActor(props);
        }

        private void CrearEnJuego(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            if (c.Sala != null)
            {
                Responder(c, Op.CreateGame, Err.NoPermitidoEnEsteEstado, "ya estás en una sala", null, cif, canal);
                return;
            }
            string invalida = ValidarEntrada(p);
            if (invalida != null)
            {
                Responder(c, Op.CreateGame, Err.OperacionInvalida, invalida, null, cif, canal);
                return;
            }
            string nombre = p.Cadena(Par.NombreSala);
            if (string.IsNullOrEmpty(nombre)) nombre = Guid.NewGuid().ToString();
            if (BuscarSalaPorNombre(nombre) != null)
            {
                Responder(c, Op.CreateGame, Err.SalaYaExiste, "ya existe una sala con ese nombre", null, cif, canal);
                return;
            }
            string error = TopeAlEntrar(null, p, c);
            if (error != null)
            {
                Responder(c, Op.CreateGame, Err.OperacionInvalida, error, null, cif, canal);
                return;
            }
            Sala s = NuevaSala(nombre, p, c, out error);
            if (s == null)
            {
                Responder(c, Op.CreateGame, Err.OperacionInvalida, error, null, cif, canal);
                return;
            }
            salas.Add(s);
            n.Info("sala '" + s.Nombre + "' creada (lobby '" + s.Lobby + "', máx " + s.MaximoEfectivo(n.Op.TopeJugadoresPorSala) + ", " + (s.Visible ? "visible" : "oculta") + ")");
            Entrar(c, s, p, Op.CreateGame, cif, canal);
        }

        private void UnirseEnJuego(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            if (c.Sala != null)
            {
                Responder(c, Op.JoinGame, Err.NoPermitidoEnEsteEstado, "ya estás en una sala", null, cif, canal);
                return;
            }
            string invalida = ValidarEntrada(p);
            if (invalida != null)
            {
                Responder(c, Op.JoinGame, Err.OperacionInvalida, invalida, null, cif, canal);
                return;
            }
            string nombre = p.Cadena(Par.NombreSala);
            byte modo = p.Byte(Par.ModoUnion, 0);
            if (string.IsNullOrEmpty(nombre))
            {
                Responder(c, Op.JoinGame, Err.SalaNoExiste, "falta el nombre de la sala (255)", null, cif, canal);
                return;
            }
            Sala s = BuscarSala(nombre, c);
            if (s == null)
            {
                if (modo != 1)
                {
                    Responder(c, Op.JoinGame, Err.SalaNoExiste, "la sala no existe", null, cif, canal);
                    return;
                }
                if (BuscarSalaPorNombre(nombre) != null)
                {
                    Responder(c, Op.JoinGame, Err.SalaYaExiste, "ya existe una sala con ese nombre (otra versión)", null, cif, canal);
                    return;
                }
                string error = TopeAlEntrar(null, p, c);
                if (error != null)
                {
                    Responder(c, Op.JoinGame, Err.OperacionInvalida, error, null, cif, canal);
                    return;
                }
                s = NuevaSala(nombre, p, c, out error);
                if (s == null)
                {
                    Responder(c, Op.JoinGame, Err.OperacionInvalida, error, null, cif, canal);
                    return;
                }
                salas.Add(s);
                n.Info("sala '" + s.Nombre + "' creada por JoinOrCreate");
                Entrar(c, s, p, Op.JoinGame, cif, canal);
                return;
            }
            string motivo;
            short rc = PuedeEntrar(s, out motivo);
            if (rc != Err.Ok)
            {
                Responder(c, Op.JoinGame, rc, motivo, null, cif, canal);
                return;
            }
            string tope = TopeAlEntrar(s, p, c);
            if (tope != null)
            {
                Responder(c, Op.JoinGame, Err.OperacionInvalida, tope, null, cif, canal);
                return;
            }
            Entrar(c, s, p, Op.JoinGame, cif, canal);
        }

        private ValorGp PropsDeActor(Sala s, Actor a)
        {
            List<EntradaGp> extra = null;
            ValorGp ya;
            if (s.PublicarUserId && a.UserId != null && !a.Props.Obtener(PropActor.UserId, out ya))
            {
                extra = new List<EntradaGp>(1);
                extra.Add(new EntradaGp(ValorGp.DeByte(PropActor.UserId), ValorGp.DeString(a.UserId)));
            }
            return a.Props.ComoValor(extra);
        }

        /// <summary>Hashtable {int actorNr → Hashtable propiedades} (NetworkingPeer.ReadoutProperties hace (int)clave).</summary>
        private ValorGp TablaActores(Sala s)
        {
            EscritorGp e = new EscritorGp(64);
            e.CabeceraHashtable(s.Actores.Count);
            for (int i = 0; i < s.Actores.Count; i++)
            {
                e.ValorInt(s.Actores[i].Numero);
                e.Crudo(PropsDeActor(s, s.Actores[i]));
            }
            return ValorGp.De(e.ToArray());
        }

        private void Entrar(Conexion c, Sala s, PeticionGp p, byte op, bool cif, byte canal)
        {
            Actor a = new Actor(s.SiguienteActor++, c);
            List<EntradaGp> props = p.Hashtable(Par.PropsActor);
            if (props != null) a.Props.Fusionar(props);
            a.UserId = c.UserId;
            s.Actores.Add(a);
            c.Sala = s;
            c.Actor = a;
            ParametrosGp r;
            byte[] cuerpo;
            try
            {
                int[] numeros = s.NumerosActores();

                // 1) Respuesta: 254 obligatorio (cast (int)), 252 lista, 249 actores, 248 sala (NetworkingPeer.cs:708-777).
                r = new ParametrosGp()
                    .Poner(Par.ActorNr, ValorGp.DeInt(a.Numero))
                    .Poner(Par.PropsActor, TablaActores(s))
                    .Poner(Par.PropsSala, s.Props.ComoValor(null))
                    .Poner(Par.Actores, ValorGp.DeInts(numeros));

                // 2) Evento Join a todos, también al que entra: OnJoinedRoom solo salta con él y necesita 252 (NetworkingPeer.cs:1739-1774).
                ParametrosGp ev = new ParametrosGp()
                    .Poner(Par.ActorNr, ValorGp.DeInt(a.Numero))
                    .Poner(Par.PropsActor, PropsDeActor(s, a))
                    .Poner(Par.Actores, ValorGp.DeInts(numeros));
                cuerpo = MensajesGp.Evento(Ev.Join, ev);
            }
            catch (Exception)
            {
                // R3: si montar lo que se manda falla, se deshace la entrada: un actor a medias ocuparía plaza, recibiría los
                // eventos sin que nadie lo conozca y haría fallar a cada uno que entre después. Atender responde -1.
                s.Actores.Remove(a);
                c.Sala = null;
                c.Actor = null;
                if (s.Actores.Count == 0) salas.Remove(s);
                throw;
            }
            Responder(c, op, Err.Ok, null, r, cif, canal);
            Actor[] todos = s.Actores.ToArray();
            for (int i = 0; i < todos.Length; i++) todos[i].Con.Enviar(TipoMensaje.Evento, cuerpo, false, 0);

            // 3) La caché, en orden de llegada y con su emisor original, solo al que entra.
            for (int i = 0; i < s.CacheEventos.Count; i++)
            {
                EventoEnCache ec = s.CacheEventos[i];
                ParametrosGp pe = new ParametrosGp();
                if (ec.Datos != null) pe.Poner(Par.Datos, ValorGp.De(ec.Datos));
                pe.Poner(Par.ActorNr, ValorGp.DeInt(ec.Emisor));
                c.Enviar(TipoMensaje.Evento, MensajesGp.Evento(ec.Codigo, pe), ec.Cifrado && n.Op.CifrarSalida, ec.Canal);
            }
            n.Info("actor " + a.Numero + " entra en '" + s.Nombre + "' (" + s.Actores.Count + "/" + s.MaximoEfectivo(n.Op.TopeJugadoresPorSala) + ", " + c.Etiqueta + ", caché " + s.CacheEventos.Count + " eventos)");
        }

        // ------------------------------------------------------------------ servidor de juego: salir

        private void SacarDeSala(Conexion c, string motivo)
        {
            Sala s = c.Sala;
            Actor a = c.Actor;
            if (s == null || a == null) return;
            bool eraMaestroFijado = s.MaestroFijado != 0 && s.MaestroFijado == a.Numero;
            s.Actores.Remove(a);
            c.Sala = null;
            c.Actor = null;
            int quitados = 0;
            if (s.LimpiarCacheAlSalir)
            {
                int num = a.Numero;
                quitados = s.CacheEventos.RemoveAll(delegate (EventoEnCache ev) { return !ev.Global && ev.Emisor == num; });
                if (quitados > 0) RecalcularCache(s);
            }
            if (s.Actores.Count == 0)
            {
                salas.Remove(s);
                n.Info("actor " + a.Numero + " sale de '" + s.Nombre + "' (" + motivo + "): sala vacía, se borra");
                return;
            }
            ParametrosGp ev2 = new ParametrosGp().Poner(Par.ActorNr, ValorGp.DeInt(a.Numero));
            if (eraMaestroFijado)
            {
                // Solo si alguien fijó el maestro con la propiedad 248: entonces el cliente no lo recalcula y espera 203.
                int nuevo = s.NumeroMasBajo();
                s.MaestroFijado = nuevo;
                s.Props.Fijar(PropiedadesGp.ClaveByte(PropSala.Maestro), ValorGp.DeInt(nuevo));
                ev2.Poner(Par.NuevoMaestro, ValorGp.DeInt(nuevo));
            }
            byte[] cuerpo = MensajesGp.Evento(Ev.Leave, ev2);
            Actor[] quedan = s.Actores.ToArray();
            for (int i = 0; i < quedan.Length; i++) quedan[i].Con.Enviar(TipoMensaje.Evento, cuerpo, false, 0);
            n.Info("actor " + a.Numero + " sale de '" + s.Nombre + "' (" + motivo + "); quedan " + s.Actores.Count + ", maestro " + s.Maestro + ", caché -" + quitados);
        }

        // ------------------------------------------------------------------ servidor de juego: eventos

        private void Evento(Conexion c, PeticionGp p, bool llegoCifrada, byte canal)
        {
            bool cifResp = llegoCifrada && n.Op.CifrarSalida;
            Actor a = c.Actor;
            Sala s = c.Sala;
            if (a == null || s == null)
            {
                Responder(c, Op.RaiseEvent, Err.NoPermitidoEnEsteEstado, "no estás en ninguna sala", null, cifResp, canal);
                return;
            }
            ValorGp vCodigo = p.Valor(Par.Codigo);
            if (!vCodigo.EsTipo(TipoGp.Byte))
            {
                Responder(c, Op.RaiseEvent, Err.OperacionInvalida, "falta el código de evento (244)", null, cifResp, canal);
                return;
            }
            byte codigo = vCodigo.ComoByte();
            if (codigo > MaximoCodigoEvento)
            {
                // Un 254 reenviado haría creer a todos que el emisor se fue (NetworkingPeer.cs:1775); 255/253/230… revientan.
                Responder(c, Op.RaiseEvent, Err.OperacionInvalida, "el código de evento " + codigo + " está reservado al servidor", null, cifResp, canal);
                return;
            }
            // R2: la lista de destinos se recorre contra cada evento de la caché y contra los actores; se mide por su
            // longitud antes de leerla (79 n 69 … ocupa 4 + 4n bytes; 6E n …, 5 + 4n).
            ValorGp vDestinos = p.Valor(Par.Actores);
            if (vDestinos.Existe && !vDestinos.EsNulo && (vDestinos.Largo - 4) / 4 > n.Op.MaximoDestinosPorEvento)
            {
                Responder(c, Op.RaiseEvent, Err.OperacionInvalida, "la lista de destinos (252) tiene más de " + n.Op.MaximoDestinosPorEvento + " actores (MaximoDestinosPorEvento)", null, cifResp, canal);
                return;
            }
            byte cache = p.Byte(Par.Cache, Cache.NoGuardar);
            byte receptores = p.Byte(Par.Receptores, 0);
            byte grupo = p.Byte(Par.Grupo, 0);
            int[] destinos = p.Ints(Par.Actores);
            ValorGp datos = p.Valor(Par.Datos);
            bool hayDatos = datos.Existe;

            if (cache == Cache.Quitar)
            {
                // RemoveFromRoomCache: no se reenvía (un 202 con datos null rompería DoInstantiate en el cliente).
                int q = QuitarDeCache(s, codigo, destinos, hayDatos ? datos : new ValorGp());
                if (q > 0) RecalcularCache(s);
                if (n.ProtocoloActivo) n.Protocolo(c.Etiqueta + " caché: quitados " + q + " (código " + codigo + ")");
                return;
            }
            if (cache == Cache.QuitarDeAusentes)
            {
                int q = s.CacheEventos.RemoveAll(delegate (EventoEnCache ev) { return !ev.Global && s.BuscarActor(ev.Emisor) == null; });
                if (q > 0) RecalcularCache(s);
                if (n.ProtocoloActivo) n.Protocolo(c.Etiqueta + " caché: quitados " + q + " de actores ausentes");
                return;
            }
            if (cache == Cache.AnadirSala || cache == Cache.AnadirSalaGlobal)
            {
                EventoEnCache ec = new EventoEnCache();
                ec.Emisor = a.Numero;
                ec.Codigo = codigo;
                ec.Datos = hayDatos ? datos.Copiar() : null;
                ec.Global = cache == Cache.AnadirSalaGlobal;
                ec.Cifrado = llegoCifrada;
                ec.Canal = canal;
                if (s.CacheEventos.Count >= Sala.MaximoEventosEnCache || s.BytesEnCache + ec.Tamano > Sala.MaximoBytesEnCache)
                {
                    // Se reenvía igual; solo deja de guardarse (y se avisa una vez por sala).
                    if (!s.AvisoCacheLlena)
                    {
                        s.AvisoCacheLlena = true;
                        n.Info("sala '" + s.Nombre + "': caché llena (" + s.CacheEventos.Count + " eventos, " + s.BytesEnCache + " B); los nuevos ya no se guardan");
                    }
                }
                else if (!s.TieneAnfitrion() && BytesSalasSinAnfitrion() + ec.Tamano > n.Op.MaximoBytesSalasSinAnfitrion)
                {
                    // R1: lo mismo que con la caché llena, pero por el tope entre todas las salas sin el anfitrión.
                    if (!s.AvisoTopeGlobal)
                    {
                        s.AvisoTopeGlobal = true;
                        n.Info("sala '" + s.Nombre + "': los eventos con caché se reenvían sin guardarlos: las salas sin el anfitrión ya guardan " + BytesSalasSinAnfitrion() + " B (MaximoBytesSalasSinAnfitrion = " + n.Op.MaximoBytesSalasSinAnfitrion + ")");
                    }
                }
                else
                {
                    s.CacheEventos.Add(ec);
                    s.BytesEnCache += ec.Tamano;
                }
            }
            else if (cache != Cache.NoGuardar)
            {
                n.Info(c.Etiqueta + ": modo de caché " + cache + " no soportado; el evento " + codigo + " se reenvía sin guardar");
            }

            List<Actor> lista = Receptores(s, a, receptores, destinos, grupo);
            ParametrosGp ev2 = new ParametrosGp();
            if (hayDatos) ev2.Poner(Par.Datos, datos);
            ev2.Poner(Par.ActorNr, ValorGp.DeInt(a.Numero));
            byte[] cuerpo = MensajesGp.Evento(codigo, ev2);
            bool cifrar = llegoCifrada && n.Op.CifrarSalida;
            for (int i = 0; i < lista.Count; i++) lista[i].Con.Enviar(TipoMensaje.Evento, cuerpo, cifrar, canal);
            n.ContarEventos(lista.Count);
            if (n.ProtocoloActivo)
            {
                n.Protocolo(c.Etiqueta + " -> ev " + codigo + " a [" + Unir(lista) + "] (" + cuerpo.Length + " B, caché " + cache + ", receptores " + receptores + ", grupo " + grupo + (destinos != null ? ", destinos" : "") + ")");
            }
        }

        private static string Unir(List<Actor> l)
        {
            string[] s = new string[l.Count];
            for (int i = 0; i < l.Count; i++) s[i] = l[i].Numero.ToString();
            return string.Join(",", s);
        }

        /// <summary>
        /// Destinatarios de un RaiseEvent (PROTOCOLO-PHOTON.md §8.2): TargetActors manda sobre Receivers
        /// (e incluye al emisor si viene en la lista); All incluye al emisor; Others lo excluye;
        /// MasterClient es solo el maestro (aunque sea el emisor). El grupo de interés se aplica encima.
        /// </summary>
        private static List<Actor> Receptores(Sala s, Actor emisor, byte receptores, int[] destinos, byte grupo)
        {
            List<Actor> r = new List<Actor>(s.Actores.Count);
            if (destinos != null)
            {
                for (int i = 0; i < destinos.Length; i++)
                {
                    Actor x = s.BuscarActor(destinos[i]);
                    if (x != null && !r.Contains(x)) r.Add(x);
                }
            }
            else if (receptores == 1)
            {
                r.AddRange(s.Actores);
            }
            else if (receptores == 2)
            {
                Actor m = s.BuscarActor(s.Maestro);
                if (m != null) r.Add(m);
            }
            else
            {
                for (int i = 0; i < s.Actores.Count; i++)
                {
                    if (s.Actores[i] != emisor) r.Add(s.Actores[i]);
                }
            }
            if (grupo != 0) r.RemoveAll(delegate (Actor x) { return !x.RecibeGrupo(grupo); });
            return r;
        }

        /// <summary>
        /// RemoveFromRoomCache: casan los eventos del código pedido (0 = cualquiera), de los propietarios de 252 si viene
        /// (los globales son del actor 0), y, si viene 245 como Hashtable, los que contienen cada clave/valor del filtro
        /// en el primer nivel de sus datos. El filtro por contenido gasta como mucho PresupuestoFiltroCache (R2).
        /// </summary>
        private int QuitarDeCache(Sala s, byte codigo, int[] propietarios, ValorGp filtro)
        {
            List<EntradaGp> tablaFiltro = null;
            bool filtroCrudo = false;
            if (filtro.Existe && !filtro.EsNulo)
            {
                if (filtro.EsTipo(TipoGp.Hashtable))
                {
                    tablaFiltro = filtro.ComoHashtable();
                    if (tablaFiltro.Count > MaximoEntradasFiltro) return 0; // PUN filtra con 1 clave; uno enorme no casa con nada
                }
                else
                {
                    filtroCrudo = true;
                }
            }
            long presupuesto = PresupuestoFiltroCache;
            int mirados = 0;
            int total = s.CacheEventos.Count;
            int q = s.CacheEventos.RemoveAll(delegate (EventoEnCache ev)
            {
                if (codigo != 0 && ev.Codigo != codigo) return false;
                if (propietarios != null && Array.IndexOf(propietarios, ev.Propietario) < 0) return false;
                if (tablaFiltro != null)
                {
                    if (presupuesto <= 0) return false;
                    mirados++;
                    // Leer una Hashtable la primera vez cuesta lo que miden sus datos (cota); otro tipo no se lee. Las
                    // comparaciones, lo que miden las claves y los valores comparados.
                    bool leer = !ev.TablaLeida && ev.Datos != null && ev.Datos.Length > 0 && ev.Datos[0] == TipoGp.Hashtable;
                    if (leer && !Gastar(ref presupuesto, ev.Datos.Length)) return false;
                    List<EntradaGp> t = ev.Tabla();
                    return t != null && t.Count <= MaximoEntradasFiltro * 4 && Contiene(t, tablaFiltro, ref presupuesto);
                }
                if (filtroCrudo)
                {
                    if (presupuesto <= 0) return false;
                    mirados++;
                    if (ev.Datos == null) return false;
                    if (!Gastar(ref presupuesto, 1 + Math.Min(filtro.Largo, ev.Datos.Length))) return false;
                    return filtro.IgualA(ev.Datos);
                }
                return true;
            });
            if ((tablaFiltro != null || filtroCrudo) && presupuesto <= 0)
            {
                n.Info("sala '" + s.Nombre + "': RemoveFromRoomCache con un filtro demasiado costoso: se dejó de buscar tras mirar " + mirados + " de " + total + " eventos (presupuesto de " + PresupuestoFiltroCache + " comparaciones); los demás no se quitan");
            }
            return q;
        }

        /// <summary>¿Están todas las parejas del filtro en los datos? Cada comparación se paga antes de hacerla; sin presupuesto, no casa.</summary>
        private static bool Contiene(List<EntradaGp> datos, List<EntradaGp> filtro, ref long presupuesto)
        {
            for (int i = 0; i < filtro.Count; i++)
            {
                bool hallado = false;
                ValorGp fk = filtro[i].Clave;
                ValorGp fv = filtro[i].Valor;
                for (int j = 0; j < datos.Count && !hallado; j++)
                {
                    if (!Gastar(ref presupuesto, 1 + Math.Min(datos[j].Clave.Largo, fk.Largo))) return false;
                    if (!datos[j].Clave.IgualA(fk)) continue;
                    if (!Gastar(ref presupuesto, 1 + Math.Min(datos[j].Valor.Largo, fv.Largo))) return false;
                    if (datos[j].Valor.IgualA(fv)) hallado = true;
                }
                if (!hallado) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ servidor de juego: propiedades y grupos

        private void Propiedades(Conexion c, PeticionGp p, bool cif, byte canal)
        {
            Actor a = c.Actor;
            Sala s = c.Sala;
            if (a == null || s == null)
            {
                Responder(c, Op.SetProperties, Err.NoPermitidoEnEsteEstado, "no estás en ninguna sala", null, cif, canal);
                return;
            }
            ValorGp vCambios = p.Valor(Par.Propiedades);
            if (!vCambios.EsTipo(TipoGp.Hashtable))
            {
                Responder(c, Op.SetProperties, Err.OperacionInvalida, "faltan las propiedades (251)", null, cif, canal);
                return;
            }
            List<EntradaGp> cambios = vCambios.ComoHashtable();
            int objetivo = p.Int(Par.ActorNr, 0);
            List<EntradaGp> esperadas = p.Hashtable(Par.Esperadas);
            bool cas = esperadas != null && esperadas.Count > 0;
            string demasiadas = ComprobarClaves(cambios, "propiedades") ?? ComprobarClaves(esperadas, "valores esperados");
            if (demasiadas != null)
            {
                Responder(c, Op.SetProperties, Err.OperacionInvalida, demasiadas, null, cif, canal);
                return;
            }
            if (objetivo <= 0)
            {
                string error = Sala.ValidarBienConocidas(cambios) ?? ComprobarListadas(cambios);
                if (error == null && ClavesTrasFusion(s.Props, cambios) > MaximoClaves) error = "la sala tendría más de " + MaximoClaves + " propiedades";
                if (error != null)
                {
                    Responder(c, Op.SetProperties, Err.OperacionInvalida, error, null, cif, canal);
                    return;
                }
                if (cas && !s.Props.CoincidenEsperadas(esperadas))
                {
                    Responder(c, Op.SetProperties, Err.OperacionInvalida, "los valores esperados (231) no coinciden", null, cif, canal);
                    return;
                }
                string tope = FusionarConTope(s, s.Props, cambios);
                if (tope != null)
                {
                    Responder(c, Op.SetProperties, Err.OperacionInvalida, tope, null, cif, canal);
                    return;
                }
                s.ReleerBienConocidas();
                objetivo = 0;
            }
            else
            {
                Actor t = s.BuscarActor(objetivo);
                if (t == null)
                {
                    Responder(c, Op.SetProperties, Err.OperacionInvalida, "el actor " + objetivo + " no está en la sala", null, cif, canal);
                    return;
                }
                string error = Sala.ValidarActor(cambios);
                if (error == null && ClavesTrasFusion(t.Props, cambios) > MaximoClaves) error = "el actor tendría más de " + MaximoClaves + " propiedades";
                if (error != null)
                {
                    Responder(c, Op.SetProperties, Err.OperacionInvalida, error, null, cif, canal);
                    return;
                }
                if (cas && !t.Props.CoincidenEsperadas(esperadas))
                {
                    Responder(c, Op.SetProperties, Err.OperacionInvalida, "los valores esperados (231) no coinciden", null, cif, canal);
                    return;
                }
                string tope = FusionarConTope(s, t.Props, cambios);
                if (tope != null)
                {
                    Responder(c, Op.SetProperties, Err.OperacionInvalida, tope, null, cif, canal);
                    return;
                }
            }
            Responder(c, Op.SetProperties, Err.Ok, null, null, cif, canal);

            // Sin CAS el emisor ya aplicó el cambio en local: va a los demás. Con CAS espera el evento: va a todos (§8.5).
            ParametrosGp ev = new ParametrosGp()
                .Poner(Par.ObjetivoProps, ValorGp.DeInt(objetivo))
                .Poner(Par.Propiedades, vCambios)
                .Poner(Par.ActorNr, ValorGp.DeInt(a.Numero));
            byte[] cuerpo = MensajesGp.Evento(Ev.PropertiesChanged, ev);
            Actor[] todos = s.Actores.ToArray();
            int enviados = 0;
            for (int i = 0; i < todos.Length; i++)
            {
                if (todos[i] == a && !cas) continue;
                todos[i].Con.Enviar(TipoMensaje.Evento, cuerpo, false, 0);
                enviados++;
            }
            if (n.ProtocoloActivo) n.Protocolo(c.Etiqueta + " -> ev 253 (props de " + (objetivo == 0 ? "sala" : "actor " + objetivo) + ", " + cambios.Count + " claves, " + cuerpo.Length + " B) a " + enviados);
        }

        private void Grupos(Conexion c, PeticionGp p)
        {
            // Sin respuesta: PUN no la espera (una respuesta se registraría como «OperationResponse unhandled»).
            Actor a = c.Actor;
            if (a == null) return;
            ValorGp quitar = p.Valor(Par.GruposQuitar);
            ValorGp anadir = p.Valor(Par.GruposAnadir);
            // R2: byte[] ocupa 5 + n bytes; más de 256 grupos solo repite y cada uno es una vuelta con el cerrojo tomado.
            if ((quitar.Existe && !quitar.EsNulo && quitar.Largo > 5 + MaximoGrupos) || (anadir.Existe && !anadir.EsNulo && anadir.Largo > 5 + MaximoGrupos))
            {
                n.ContarError();
                n.Info(c.Etiqueta + ": ChangeGroups con más de " + MaximoGrupos + " grupos (" + Math.Max(quitar.Largo, anadir.Largo) + " B): se ignora");
                return;
            }
            if (quitar.Existe && !quitar.EsNulo)
            {
                byte[] g = quitar.ComoBytes();
                if (g.Length == 0)
                {
                    a.Grupos.Clear();
                    a.TodosLosGrupos = false;
                }
                for (int i = 0; i < g.Length; i++) a.Grupos.Remove(g[i]);
            }
            if (anadir.Existe && !anadir.EsNulo)
            {
                byte[] g = anadir.ComoBytes();
                if (g.Length == 0) a.TodosLosGrupos = true;
                for (int i = 0; i < g.Length; i++)
                {
                    if (g[i] != 0) a.Grupos.Add(g[i]);
                }
            }
            if (n.ProtocoloActivo) n.Protocolo(c.Etiqueta + " grupos de actor " + a.Numero + ": " + (a.TodosLosGrupos ? "todos" : a.Grupos.Count + " suscritos"));
        }

        // ------------------------------------------------------------------ estado

        public void LlenarEstado(EstadoServidor e)
        {
            for (int i = 0; i < salas.Count; i++)
            {
                Sala s = salas[i];
                EstadoSala es = new EstadoSala();
                es.Nombre = s.Nombre;
                es.Lobby = s.Lobby;
                es.VersionApp = s.VersionApp;
                es.Jugadores = s.Actores.Count;
                es.MaxJugadores = s.MaximoEfectivo(n.Op.TopeJugadoresPorSala);
                es.Abierta = s.Abierta;
                es.Visible = s.Visible;
                es.Maestro = s.Maestro;
                es.Actores = s.NumerosActores();
                es.EventosEnCache = s.CacheEventos.Count;
                es.BytesPropiedades = s.Props.BytesTotales;
                es.BytesPropiedadesActores = s.BytesPropiedades() - s.Props.BytesTotales;
                es.BytesEnCache = s.BytesEnCache;
                es.ConAnfitrion = s.TieneAnfitrion();
                e.Salas.Add(es);
            }
            e.BytesSalasSinAnfitrion = BytesSalasSinAnfitrion();
        }
    }
}
