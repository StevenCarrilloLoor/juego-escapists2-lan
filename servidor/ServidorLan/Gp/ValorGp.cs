// Valores del formato GpBinaryV16 (Protocol16) tratados como bytes opacos.
// El servidor no deserializa las cargas del juego (ARQUITECTURA D4): un ValorGp solo señala
// dónde empieza y cuánto mide un valor dentro de un búfer, con su byte de tipo incluido.
using System;
using System.Collections.Generic;
using System.Text;

namespace ServidorLan.Gp
{
    /// <summary>Códigos de tipo de Protocol16 (Protocol16.cs:10-33).</summary>
    internal static class TipoGp
    {
        public const byte Desconocido = 0x00;
        public const byte Nulo = 0x2A;        // '*'
        public const byte Diccionario = 0x44; // 'D'
        public const byte Arreglo = 0x79;     // 'y'
        public const byte Bool = 0x6F;        // 'o'
        public const byte Byte = 0x62;        // 'b'
        public const byte Bytes = 0x78;       // 'x'
        public const byte Objetos = 0x7A;     // 'z'
        public const byte Short = 0x6B;       // 'k'
        public const byte Float = 0x66;       // 'f'
        public const byte Double = 0x64;      // 'd'
        public const byte Hashtable = 0x68;   // 'h'
        public const byte Int = 0x69;         // 'i'
        public const byte Ints = 0x6E;        // 'n'
        public const byte Long = 0x6C;        // 'l'
        public const byte String = 0x73;      // 's'
        public const byte Strings = 0x61;     // 'a'
        public const byte Propio = 0x63;      // 'c'
        public const byte EventData = 0x65;   // 'e'
        public const byte Peticion = 0x71;    // 'q'
        public const byte Respuesta = 0x70;   // 'p'
    }

    /// <summary>Bytes que no siguen el formato: el que llama decide si cierra la conexión o responde un error.</summary>
    internal sealed class FormatoGpException : Exception
    {
        public FormatoGpException(string mensaje) : base(mensaje) { }
    }

    /// <summary>Un valor serializado CON su byte de tipo: Buf[Inicio] es el tipo y Largo cuenta ese byte.</summary>
    internal struct ValorGp
    {
        public readonly byte[] Buf;
        public readonly int Inicio;
        public readonly int Largo;

        public ValorGp(byte[] buf, int inicio, int largo)
        {
            Buf = buf;
            Inicio = inicio;
            Largo = largo;
        }

        /// <summary>Envuelve un búfer que contiene exactamente un valor con tipo.</summary>
        public static ValorGp De(byte[] crudo)
        {
            return new ValorGp(crudo, 0, crudo.Length);
        }

        public bool Existe { get { return Buf != null && Largo > 0; } }

        public byte Tipo { get { return Buf[Inicio]; } }

        public bool EsNulo { get { return Tipo == TipoGp.Nulo || Tipo == TipoGp.Desconocido; } }

        public byte[] Copiar()
        {
            byte[] r = new byte[Largo];
            Buffer.BlockCopy(Buf, Inicio, r, 0, Largo);
            return r;
        }

        public bool IgualA(ValorGp otro)
        {
            if (Largo != otro.Largo) return false;
            for (int i = 0; i < Largo; i++)
            {
                if (Buf[Inicio + i] != otro.Buf[otro.Inicio + i]) return false;
            }
            return true;
        }

        public bool IgualA(byte[] crudo)
        {
            return IgualA(De(crudo));
        }

        // ---- Lectura de valores simples (los únicos que el servidor interpreta) ----

        private void ExigirTipo(byte tipo, int cuerpoMinimo)
        {
            if (!Existe || Tipo != tipo)
            {
                throw new FormatoGpException("se esperaba el tipo 0x" + tipo.ToString("X2") + " y llegó " + (Existe ? "0x" + Tipo.ToString("X2") : "nada"));
            }
            if (Largo < 1 + cuerpoMinimo) throw new FormatoGpException("valor demasiado corto");
        }

        public byte ComoByte()
        {
            ExigirTipo(TipoGp.Byte, 1);
            return Buf[Inicio + 1];
        }

        public bool ComoBool()
        {
            ExigirTipo(TipoGp.Bool, 1);
            return Buf[Inicio + 1] != 0;
        }

        public int ComoInt()
        {
            ExigirTipo(TipoGp.Int, 4);
            return LectorGp.LeerInt(Buf, Inicio + 1);
        }

        public string ComoString()
        {
            ExigirTipo(TipoGp.String, 2);
            int n = LectorGp.LeerShort(Buf, Inicio + 1);
            if (n < 0 || 3 + n > Largo) throw new FormatoGpException("cadena con longitud fuera del valor");
            return Encoding.UTF8.GetString(Buf, Inicio + 3, n);
        }

        public byte[] ComoBytes()
        {
            ExigirTipo(TipoGp.Bytes, 4);
            int n = LectorGp.LeerInt(Buf, Inicio + 1);
            if (n < 0 || 5 + n > Largo) throw new FormatoGpException("byte[] con longitud fuera del valor");
            byte[] r = new byte[n];
            Buffer.BlockCopy(Buf, Inicio + 5, r, 0, n);
            return r;
        }

        /// <summary>int[] como lo emite el cliente (79 n 69 …) o como 6E.</summary>
        public int[] ComoInts()
        {
            if (Existe && Tipo == TipoGp.Ints)
            {
                int n = LectorGp.LeerInt(Buf, Inicio + 1);
                if (n < 0 || 5 + 4L * n > Largo) throw new FormatoGpException("int[] fuera del valor");
                int[] r = new int[n];
                for (int i = 0; i < n; i++) r[i] = LectorGp.LeerInt(Buf, Inicio + 5 + 4 * i);
                return r;
            }
            ExigirTipo(TipoGp.Arreglo, 3);
            int c = LectorGp.LeerShort(Buf, Inicio + 1);
            if (Buf[Inicio + 3] != TipoGp.Int) throw new FormatoGpException("arreglo que no es de int");
            if (c < 0 || 4 + 4L * c > Largo) throw new FormatoGpException("int[] fuera del valor");
            int[] a = new int[c];
            for (int i = 0; i < c; i++) a[i] = LectorGp.LeerInt(Buf, Inicio + 4 + 4 * i);
            return a;
        }

        /// <summary>string[] como lo emite el cliente (79 n 73 …) o como 61.</summary>
        public string[] ComoStrings()
        {
            int pos;
            int c;
            if (Existe && Tipo == TipoGp.Strings)
            {
                c = LectorGp.LeerShort(Buf, Inicio + 1);
                pos = Inicio + 3;
            }
            else
            {
                ExigirTipo(TipoGp.Arreglo, 3);
                c = LectorGp.LeerShort(Buf, Inicio + 1);
                if (Buf[Inicio + 3] != TipoGp.String) throw new FormatoGpException("arreglo que no es de string");
                pos = Inicio + 4;
            }
            if (c < 0) throw new FormatoGpException("cuenta negativa");
            int fin = Inicio + Largo;
            string[] r = new string[c];
            for (int i = 0; i < c; i++)
            {
                if (pos + 2 > fin) throw new FormatoGpException("string[] truncado");
                int n = LectorGp.LeerShort(Buf, pos);
                if (n < 0 || pos + 2 + n > fin) throw new FormatoGpException("string[] truncado");
                r[i] = Encoding.UTF8.GetString(Buf, pos + 2, n);
                pos += 2 + n;
            }
            return r;
        }

        /// <summary>Entradas de primer nivel de una Hashtable (68), cada clave y valor con su tipo.</summary>
        public List<EntradaGp> ComoHashtable()
        {
            ExigirTipo(TipoGp.Hashtable, 2);
            int n = LectorGp.LeerShort(Buf, Inicio + 1);
            if (n < 0) throw new FormatoGpException("Hashtable con cuenta negativa");
            int pos = Inicio + 3;
            int fin = Inicio + Largo;
            List<EntradaGp> r = new List<EntradaGp>(n);
            for (int i = 0; i < n; i++)
            {
                int k = pos;
                pos = LectorGp.SaltarConTipo(Buf, pos, fin, 1);
                int v = pos;
                pos = LectorGp.SaltarConTipo(Buf, pos, fin, 1);
                r.Add(new EntradaGp(new ValorGp(Buf, k, v - k), new ValorGp(Buf, v, pos - v)));
            }
            return r;
        }

        public bool EsTipo(byte tipo)
        {
            return Existe && Tipo == tipo;
        }

        /// <summary>Para el registro de protocolo: tipo y tamaño, nunca el contenido.</summary>
        public string Describir()
        {
            if (!Existe) return "-";
            return "0x" + Tipo.ToString("X2") + "/" + Largo + "B";
        }

        // ---- Construcción de valores simples (los que genera el servidor) ----

        public static ValorGp DeByte(byte v) { return De(new byte[] { TipoGp.Byte, v }); }

        public static ValorGp DeBool(bool v) { return De(new byte[] { TipoGp.Bool, (byte)(v ? 1 : 0) }); }

        public static ValorGp DeInt(int v)
        {
            byte[] b = new byte[5];
            b[0] = TipoGp.Int;
            EscritorGp.PonerInt(b, 1, v);
            return De(b);
        }

        public static ValorGp DeString(string s)
        {
            EscritorGp e = new EscritorGp(8 + s.Length * 2);
            e.ValorString(s);
            return De(e.ToArray());
        }

        public static ValorGp DeInts(int[] v)
        {
            EscritorGp e = new EscritorGp(4 + v.Length * 4);
            e.ValorInts(v);
            return De(e.ToArray());
        }

        public static ValorGp DeStrings(string[] v)
        {
            EscritorGp e = new EscritorGp(16);
            e.ValorStrings(v);
            return De(e.ToArray());
        }

        public static ValorGp DeBools(bool[] v)
        {
            EscritorGp e = new EscritorGp(4 + v.Length);
            e.ValorBools(v);
            return De(e.ToArray());
        }

        public static readonly ValorGp NuloGp = De(new byte[] { TipoGp.Nulo });
    }

    /// <summary>Una pareja clave/valor de una Hashtable, las dos con su byte de tipo.</summary>
    internal struct EntradaGp
    {
        public readonly ValorGp Clave;
        public readonly ValorGp Valor;

        public EntradaGp(ValorGp clave, ValorGp valor)
        {
            Clave = clave;
            Valor = valor;
        }
    }
}
