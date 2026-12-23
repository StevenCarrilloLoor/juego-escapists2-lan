// Escritor del formato GpBinaryV16 para lo que genera el propio servidor (respuestas, eventos Join/Leave,
// listas de salas). Los tipos se escriben como los escribe el cliente (Protocol16.cs:329-771):
// int[] → 79 n 69 …, string[] → 79 n 73 …, bool[] → 79 n 6F …, porque así los lee PUN con sus casts.
using System;
using System.Collections.Generic;
using System.Text;

namespace ServidorLan.Gp
{
    internal sealed class EscritorGp
    {
        private byte[] buf;
        private int pos;

        public EscritorGp(int capacidad)
        {
            buf = new byte[capacidad < 16 ? 16 : capacidad];
        }

        public int Posicion { get { return pos; } }

        public byte[] ToArray()
        {
            byte[] r = new byte[pos];
            Buffer.BlockCopy(buf, 0, r, 0, pos);
            return r;
        }

        private void Asegurar(int n)
        {
            if (pos + n <= buf.Length) return;
            int nuevo = buf.Length * 2;
            while (nuevo < pos + n) nuevo *= 2;
            byte[] b = new byte[nuevo];
            Buffer.BlockCopy(buf, 0, b, 0, pos);
            buf = b;
        }

        public static void PonerInt(byte[] b, int pos, int v)
        {
            b[pos] = (byte)(v >> 24);
            b[pos + 1] = (byte)(v >> 16);
            b[pos + 2] = (byte)(v >> 8);
            b[pos + 3] = (byte)v;
        }

        public void Byte(byte v)
        {
            Asegurar(1);
            buf[pos++] = v;
        }

        public void Short(int v)
        {
            if (v < short.MinValue || v > short.MaxValue) throw new ArgumentOutOfRangeException("v", "no cabe en un short");
            Asegurar(2);
            buf[pos++] = (byte)(v >> 8);
            buf[pos++] = (byte)v;
        }

        public void Int(int v)
        {
            Asegurar(4);
            PonerInt(buf, pos, v);
            pos += 4;
        }

        public void Crudo(byte[] b, int inicio, int n)
        {
            Asegurar(n);
            Buffer.BlockCopy(b, inicio, buf, pos, n);
            pos += n;
        }

        public void Crudo(ValorGp v)
        {
            Crudo(v.Buf, v.Inicio, v.Largo);
        }

        // ---- Valores con tipo ----

        public void ValorNulo() { Byte(TipoGp.Nulo); }

        public void ValorByte(byte v) { Byte(TipoGp.Byte); Byte(v); }

        public void ValorBool(bool v) { Byte(TipoGp.Bool); Byte((byte)(v ? 1 : 0)); }

        public void ValorInt(int v) { Byte(TipoGp.Int); Int(v); }

        public void ValorString(string s)
        {
            Byte(TipoGp.String);
            CuerpoString(s);
        }

        private void CuerpoString(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s ?? string.Empty);
            if (b.Length > short.MaxValue) throw new ArgumentException("cadena de más de 32767 bytes UTF-8");
            Short(b.Length);
            Crudo(b, 0, b.Length);
        }

        public void ValorBytes(byte[] v)
        {
            Byte(TipoGp.Bytes);
            Int(v.Length);
            Crudo(v, 0, v.Length);
        }

        public void ValorInts(int[] v)
        {
            Byte(TipoGp.Arreglo);
            Short(v.Length);
            Byte(TipoGp.Int);
            for (int i = 0; i < v.Length; i++) Int(v[i]);
        }

        public void ValorStrings(string[] v)
        {
            Byte(TipoGp.Arreglo);
            Short(v.Length);
            Byte(TipoGp.String);
            for (int i = 0; i < v.Length; i++) CuerpoString(v[i]);
        }

        public void ValorBools(bool[] v)
        {
            Byte(TipoGp.Arreglo);
            Short(v.Length);
            Byte(TipoGp.Bool);
            for (int i = 0; i < v.Length; i++) Byte((byte)(v[i] ? 1 : 0));
        }

        public void CabeceraHashtable(int entradas)
        {
            Byte(TipoGp.Hashtable);
            Short(entradas);
        }

        public void Hashtable(List<EntradaGp> entradas)
        {
            CabeceraHashtable(entradas.Count);
            for (int i = 0; i < entradas.Count; i++)
            {
                Crudo(entradas[i].Clave);
                Crudo(entradas[i].Valor);
            }
        }
    }

    /// <summary>Tabla de parámetros en construcción; cada valor ya serializado con su tipo (opaco).</summary>
    internal sealed class ParametrosGp
    {
        private readonly List<byte> claves = new List<byte>(8);
        private readonly List<ValorGp> valores = new List<ValorGp>(8);

        public int Cuenta { get { return claves.Count; } }

        public ParametrosGp Poner(byte clave, ValorGp valor)
        {
            int i = claves.IndexOf(clave);
            if (i >= 0)
            {
                valores[i] = valor;
            }
            else
            {
                claves.Add(clave);
                valores.Add(valor);
            }
            return this;
        }

        public int Tamano()
        {
            int t = 2;
            for (int i = 0; i < valores.Count; i++) t += 1 + valores[i].Largo;
            return t;
        }

        public void Escribir(EscritorGp e)
        {
            e.Short(claves.Count);
            for (int i = 0; i < claves.Count; i++)
            {
                e.Byte(claves[i]);
                e.Crudo(valores[i]);
            }
        }

        /// <summary>Para el registro de protocolo: claves con tipo y tamaño, sin contenido.</summary>
        public string Describir()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < claves.Count; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(claves[i]).Append('=').Append(valores[i].Describir());
            }
            return sb.ToString();
        }
    }

    /// <summary>Cuerpos de mensaje (sin la cabecera F3+tipo del transporte).</summary>
    internal static class MensajesGp
    {
        /// <summary>Respuesta: código + short retorno + mensaje de depuración CON tipo (2A o 73…) + tabla (Protocol16.cs:271-280).</summary>
        public static byte[] Respuesta(byte codigo, short retorno, string depuracion, ParametrosGp p)
        {
            if (p == null) p = new ParametrosGp();
            EscritorGp e = new EscritorGp(8 + p.Tamano() + (depuracion == null ? 0 : depuracion.Length * 2 + 3));
            e.Byte(codigo);
            e.Short(retorno);
            if (string.IsNullOrEmpty(depuracion)) e.ValorNulo();
            else e.ValorString(depuracion);
            p.Escribir(e);
            return e.ToArray();
        }

        /// <summary>Evento: código + tabla (Protocol16.cs:282-299).</summary>
        public static byte[] Evento(byte codigo, ParametrosGp p)
        {
            EscritorGp e = new EscritorGp(4 + p.Tamano());
            e.Byte(codigo);
            p.Escribir(e);
            return e.ToArray();
        }
    }
}
