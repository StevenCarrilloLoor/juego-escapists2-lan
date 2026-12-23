// Estado de una sala: actores, propiedades en bruto, caché de eventos, grupos de interés.
// Todo se toca con Nucleo.Cerrojo tomado.
using System.Collections.Generic;
using ServidorLan.Gp;
using ServidorLan.Red;

namespace ServidorLan.Lb
{
    internal sealed class Actor
    {
        public readonly int Numero;
        public readonly Conexion Con;
        public readonly PropiedadesGp Props = new PropiedadesGp();
        public string UserId;
        public readonly HashSet<byte> Grupos = new HashSet<byte>();
        public bool TodosLosGrupos;

        public Actor(int numero, Conexion con)
        {
            Numero = numero;
            Con = con;
        }

        /// <summary>El grupo 0 lo reciben todos; los demás, solo quien se suscribió con ChangeGroups.</summary>
        public bool RecibeGrupo(byte grupo)
        {
            return grupo == 0 || TodosLosGrupos || Grupos.Contains(grupo);
        }
    }

    internal sealed class EventoEnCache
    {
        public int Emisor;
        public byte Codigo;
        public byte[] Datos;      // valor 245 con su tipo, o null si el evento no traía datos
        public bool Global;       // AddToRoomCacheGlobal: no se borra al salir el emisor
        public bool Cifrado;      // llegó cifrado: se entrega cifrado al que entra tarde
        public byte Canal;

        /// <summary>
        /// A quién pertenece para los filtros por actor de RemoveFromRoomCache: los globales son de la sala (actor 0).
        /// PUN borra un objeto de escena con TargetActors = {0} (NetworkingPeer.cs:2448-2492, CreatorActorNr = 0).
        /// </summary>
        public int Propietario { get { return Global ? 0 : Emisor; } }

        public long Tamano { get { return 64 + (Datos == null ? 0 : Datos.Length); } }
        private List<EntradaGp> tabla;
        private bool tablaLeida;

        /// <summary>Ya se leyó la tabla de los datos (leerla otra vez no cuesta nada).</summary>
        public bool TablaLeida { get { return tablaLeida; } }

        /// <summary>Entradas de primer nivel si los datos son una Hashtable (para los filtros de RemoveFromRoomCache).</summary>
        public List<EntradaGp> Tabla()
        {
            if (!tablaLeida)
            {
                tablaLeida = true;
                if (Datos != null && Datos.Length > 0 && Datos[0] == TipoGp.Hashtable)
                {
                    try
                    {
                        tabla = ValorGp.De(Datos).ComoHashtable();
                    }
                    catch (FormatoGpException)
                    {
                        tabla = null;
                    }
                }
            }
            return tabla;
        }
    }

    internal sealed class Sala
    {
        public readonly string Nombre;
        public readonly string Lobby;
        public readonly byte TipoLobby;
        public readonly string VersionApp;
        public readonly long Orden;

        public readonly List<Actor> Actores = new List<Actor>(4);
        public readonly PropiedadesGp Props = new PropiedadesGp();
        public readonly List<EventoEnCache> CacheEventos = new List<EventoEnCache>();
        public int SiguienteActor = 1;

        // Propiedades bien conocidas, descodificadas de Props cada vez que cambian.
        public bool Abierta = true;
        public bool Visible = true;
        public byte MaxJugadores;
        public string[] ListadasEnLobby = new string[0];
        public bool LimpiarCacheAlSalir = true;
        public bool PublicarUserId;
        /// <summary>Maestro fijado por la propiedad 248 (SetMasterClient). 0 = lo decide el cliente: el actor de número más bajo.</summary>
        public int MaestroFijado;

        public Sala(string nombre, string lobby, byte tipoLobby, string versionApp, long orden)
        {
            Nombre = nombre;
            Lobby = lobby ?? string.Empty;
            TipoLobby = tipoLobby;
            VersionApp = versionApp;
            Orden = orden;
        }

        public Actor BuscarActor(int numero)
        {
            for (int i = 0; i < Actores.Count; i++)
            {
                if (Actores[i].Numero == numero) return Actores[i];
            }
            return null;
        }

        /// <summary>Cliente maestro: el fijado si sigue en la sala; si no, el actor activo de número más bajo (lo mismo que calcula PUN, NetworkingPeer.CheckMasterClient).</summary>
        public int Maestro
        {
            get
            {
                if (MaestroFijado != 0 && BuscarActor(MaestroFijado) != null) return MaestroFijado;
                return NumeroMasBajo();
            }
        }

        public int NumeroMasBajo()
        {
            int m = 0;
            for (int i = 0; i < Actores.Count; i++)
            {
                if (m == 0 || Actores[i].Numero < m) m = Actores[i].Numero;
            }
            return m;
        }

        /// <summary>Hay alguien de este PC (127.0.0.1) en la sala: no cuenta ni se frena con MaximoBytesSalasSinAnfitrion.</summary>
        public bool TieneAnfitrion()
        {
            for (int i = 0; i < Actores.Count; i++)
            {
                if (Actores[i].Con.EsAnfitrion) return true;
            }
            return false;
        }

        /// <summary>Bytes de propiedades de la sala y de todos sus actores (lo que mide MaximoBytesPropiedadesPorSala).</summary>
        public long BytesPropiedades()
        {
            long t = Props.BytesTotales;
            for (int i = 0; i < Actores.Count; i++) t += Actores[i].Props.BytesTotales;
            return t;
        }

        public int[] NumerosActores()
        {
            int[] r = new int[Actores.Count];
            for (int i = 0; i < Actores.Count; i++) r[i] = Actores[i].Numero;
            return r;
        }

        public int MaximoEfectivo(int tope)
        {
            int m = MaxJugadores;
            if (tope > 0 && (m == 0 || m > tope)) m = tope;
            return m;
        }

        public bool Llena(int tope)
        {
            int m = MaximoEfectivo(tope);
            return m > 0 && Actores.Count >= m;
        }

        /// <summary>
        /// Comprueba el tipo de las claves bien conocidas antes de aplicar cambios: el cliente hace casts
        /// directos (RoomInfo.cs:107-156) y un tipo equivocado le lanzaría InvalidCastException.
        /// Devuelve null si todo cuadra, o el motivo del rechazo.
        /// </summary>
        public static string ValidarBienConocidas(List<EntradaGp> cambios)
        {
            for (int i = 0; i < cambios.Count; i++)
            {
                ValorGp k = cambios[i].Clave;
                ValorGp v = cambios[i].Valor;
                if (!k.EsTipo(TipoGp.Byte) || k.Largo != 2) continue;
                byte clave = k.Buf[k.Inicio + 1];
                // Un null en una bien conocida viaja tal cual a los demás y su (byte)/(bool) revienta (RoomInfo.cs:123-153).
                if (v.EsNulo && clave >= PropSala.UsuariosEsperados) return "la propiedad de sala " + clave + " no se puede borrar";
                if (v.EsNulo) continue;
                byte tipo;
                switch (clave)
                {
                    case PropSala.MaxJugadores:
                    case PropSala.NumJugadores:
                        tipo = TipoGp.Byte;
                        break;
                    case PropSala.Visible:
                    case PropSala.Abierta:
                    case PropSala.Quitada:
                    case PropSala.LimpiarCache:
                        tipo = TipoGp.Bool;
                        break;
                    case PropSala.Maestro:
                        tipo = TipoGp.Int;
                        break;
                    case PropSala.ListadasEnLobby:
                    case PropSala.UsuariosEsperados:
                        if (v.EsTipo(TipoGp.Strings)) continue;
                        if (v.EsTipo(TipoGp.Arreglo) && v.Largo >= 4 && v.Buf[v.Inicio + 3] == TipoGp.String) continue;
                        return "la propiedad de sala " + clave + " debe ser string[]";
                    default:
                        continue;
                }
                if (!v.EsTipo(tipo)) return "la propiedad de sala " + clave + " debe ser de tipo 0x" + tipo.ToString("X2");
            }
            return null;
        }

        /// <summary>
        /// Lo mismo para las propiedades de actor (PhotonPlayer.InternalCacheProperties, PhotonPlayer.cs:156-175):
        /// 255 y 253 son string (null vale), 254 es bool y no puede ser null.
        /// </summary>
        public static string ValidarActor(List<EntradaGp> cambios)
        {
            for (int i = 0; i < cambios.Count; i++)
            {
                ValorGp k = cambios[i].Clave;
                ValorGp v = cambios[i].Valor;
                if (!k.EsTipo(TipoGp.Byte) || k.Largo != 2) continue;
                byte clave = k.Buf[k.Inicio + 1];
                if ((clave == PropActor.Apodo || clave == PropActor.UserId) && !v.EsNulo && !v.EsTipo(TipoGp.String)) return "la propiedad de actor " + clave + " debe ser string";
                if (clave == PropActor.Inactivo && !v.EsTipo(TipoGp.Bool)) return "la propiedad de actor 254 debe ser bool";
            }
            return null;
        }

        // Caché: límites para que un cliente no agote la memoria del anfitrión (proceso de 32 bits).
        public const int MaximoEventosEnCache = 10000;
        public const long MaximoBytesEnCache = 64L * 1024 * 1024;
        public long BytesEnCache;
        public bool AvisoCacheLlena;
        public bool AvisoTopeGlobal;

        /// <summary>Vuelve a leer las propiedades bien conocidas tras un cambio.</summary>
        public void ReleerBienConocidas()
        {
            ValorGp v;
            Abierta = !Props.Obtener(PropSala.Abierta, out v) || !v.EsTipo(TipoGp.Bool) || v.ComoBool();
            Visible = !Props.Obtener(PropSala.Visible, out v) || !v.EsTipo(TipoGp.Bool) || v.ComoBool();
            MaxJugadores = Props.Obtener(PropSala.MaxJugadores, out v) && v.EsTipo(TipoGp.Byte) ? v.ComoByte() : (byte)0;
            ListadasEnLobby = new string[0];
            if (Props.Obtener(PropSala.ListadasEnLobby, out v))
            {
                try
                {
                    ListadasEnLobby = v.ComoStrings();
                }
                catch (FormatoGpException)
                {
                    ListadasEnLobby = new string[0];
                }
            }
            if (Props.Obtener(PropSala.LimpiarCache, out v) && v.EsTipo(TipoGp.Bool)) LimpiarCacheAlSalir = v.ComoBool();
            if (Props.Obtener(PropSala.Maestro, out v) && v.EsTipo(TipoGp.Int)) MaestroFijado = v.ComoInt();
        }
    }
}
