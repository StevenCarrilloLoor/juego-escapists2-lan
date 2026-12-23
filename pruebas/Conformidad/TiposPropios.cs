// Tipos propios con los mismos códigos que registran PUN y el juego (PROTOCOLO-PHOTON.md §3.4), para que las
// cargas de prueba lleven bytes 63 <código> … como las de verdad. El servidor no los conoce ni debe conocerlos.
using System;
using ExitGames.Client.Photon;

namespace Conformidad
{
    internal struct Vector3Falso
    {
        public float X, Y, Z;
        public Vector3Falso(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    internal sealed class JugadorFalso
    {
        public int Id;
        public JugadorFalso(int id) { Id = id; }
    }

    /// <summary>Como T17NetView.RPCWrapper (código 82): id, nombre y parámetros serializados con Protocol16 dentro.</summary>
    internal sealed class EnvoltorioRpc
    {
        public int Id;
        public string Metodo;
        public object[] Parametros;
    }

    /// <summary>Como SaveDataCollection (código 70): un bloque grande de bytes.</summary>
    internal sealed class DatosGuardado
    {
        public byte[] Bloque;
    }

    internal static class TiposPropios
    {
        private static bool hecho;

        public static void Registrar()
        {
            if (hecho) return;
            hecho = true;
            // 86 Vector3 (PUN, CustomTypes.cs:17): 3 float big-endian.
            PhotonPeer.RegisterType(typeof(Vector3Falso), 86, delegate (object o)
            {
                Vector3Falso v = (Vector3Falso)o;
                byte[] b = new byte[12];
                int i = 0;
                Protocol.Serialize(v.X, b, ref i);
                Protocol.Serialize(v.Y, b, ref i);
                Protocol.Serialize(v.Z, b, ref i);
                return b;
            }, delegate (byte[] b)
            {
                int i = 0;
                float x, y, z;
                Protocol.Deserialize(out x, b, ref i);
                Protocol.Deserialize(out y, b, ref i);
                Protocol.Deserialize(out z, b, ref i);
                return new Vector3Falso(x, y, z);
            });
            // 80 PhotonPlayer (PUN): un int.
            PhotonPeer.RegisterType(typeof(JugadorFalso), 80, delegate (object o)
            {
                byte[] b = new byte[4];
                int i = 0;
                Protocol.Serialize(((JugadorFalso)o).Id, b, ref i);
                return b;
            }, delegate (byte[] b)
            {
                int i = 0;
                int id;
                Protocol.Deserialize(out id, b, ref i);
                return new JugadorFalso(id);
            });
            // 85 ulong del juego (T17CustomTypes.cs:15-24): 8 bytes little-endian.
            PhotonPeer.RegisterType(typeof(ulong), 85, delegate (object o)
            {
                ulong v = (ulong)o;
                byte[] b = new byte[8];
                for (int k = 0; k < 8; k++) b[k] = (byte)(v >> (8 * k));
                return b;
            }, delegate (byte[] b)
            {
                ulong v = 0;
                for (int k = 0; k < 8; k++) v |= (ulong)b[k] << (8 * k);
                return v;
            });
            // 82 RPCWrapper del juego: Protocol16 anidado.
            PhotonPeer.RegisterType(typeof(EnvoltorioRpc), 82, delegate (object o)
            {
                EnvoltorioRpc r = (EnvoltorioRpc)o;
                return new Protocol16().Serialize(new object[] { r.Id, r.Metodo, r.Parametros });
            }, delegate (byte[] b)
            {
                object[] a = (object[])new Protocol16().Deserialize(b);
                EnvoltorioRpc r = new EnvoltorioRpc();
                r.Id = (int)a[0];
                r.Metodo = (string)a[1];
                r.Parametros = (object[])a[2];
                return r;
            });
            // 70 SaveDataCollection del juego: bloque de bytes.
            PhotonPeer.RegisterType(typeof(DatosGuardado), 70, delegate (object o)
            {
                return ((DatosGuardado)o).Bloque;
            }, delegate (byte[] b)
            {
                DatosGuardado d = new DatosGuardado();
                d.Bloque = b;
                return d;
            });
        }

        /// <summary>Bytes de un valor tal como los escribe el cliente (con su byte de tipo).</summary>
        public static byte[] Serializar(object o)
        {
            return new Protocol16().Serialize(o);
        }

        /// <summary>Carga parecida a una RPC del juego: Hashtable de PUN con tipos propios dentro.</summary>
        public static object CargaRpc(int viewId, int semilla)
        {
            Random r = new Random(semilla);
            Hashtable h = new Hashtable();
            h[(byte)0] = viewId;
            h[(byte)2] = Environment.TickCount;
            h[(byte)3] = "RPC_SetNetViewIDs";
            EnvoltorioRpc w = new EnvoltorioRpc();
            w.Id = semilla;
            w.Metodo = "RPC_Interno_ñandú";
            w.Parametros = new object[] { 7, "texto", new Vector3Falso(1.5f, -2f, 3.25f), (ulong)0x0123456789ABCDEFUL };
            byte[] blob = new byte[300 + r.Next(200)];
            r.NextBytes(blob);
            DatosGuardado d = new DatosGuardado();
            d.Bloque = blob;
            h[(byte)4] = new object[]
            {
                new Vector3Falso(r.Next(100), 2.5f, -7f),
                new JugadorFalso(2),
                (ulong)76561198000000000UL + (ulong)semilla,
                w,
                d,
                new Vector3Falso[] { new Vector3Falso(1, 2, 3), new Vector3Falso(4, 5, 6) },
                new int[] { 1, 2, 3, semilla },
                new string[] { "a", "b", "ñ" },
                new byte[] { 1, 2, 3 },
                null,
                true,
                (short)-3,
                1234567890123L,
                3.14159,
                new System.Collections.Generic.Dictionary<string, object> { { "clave", 1 }, { "otra", "valor" } },
            };
            return h;
        }
    }
}
