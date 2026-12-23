// Propiedades de sala o de actor guardadas como bytes en bruto por clave (PROTOCOLO-PHOTON.md §8.5):
// el juego mete JSON grandes y tipos propios; el servidor solo interpreta las claves bien conocidas.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace ServidorLan.Gp
{
    internal sealed class PropiedadesGp
    {
        // Clave y valor copiados (cada uno con su byte de tipo). Pocas claves (~25): búsqueda lineal.
        private readonly List<byte[]> claves = new List<byte[]>();
        private readonly List<byte[]> valores = new List<byte[]>();
        private long bytes; // suma de claves y valores, al día en cada cambio (los topes de bytes la miran a menudo)

        // R2: huella de cada clave, para que buscar no compare bytes con todas. Con N claves del mismo largo y el mismo
        // principio, comparar byte a byte costaba N × largo por búsqueda y N² × largo por fusión, con el cerrojo global
        // tomado (M16: 31 ms por SetProperties de 999 claves de 60 B en el CLR 4; con 1000 claves de 9 KB, segundos).
        // Hash polinómico módulo 2^31-1 con base y semilla al azar por proceso: dos claves distintas de largo L chocan con
        // probabilidad ≤ L/2^31, y el remoto no puede fabricar choques porque no conoce la base.
        private readonly List<uint> huellas = new List<uint>();
        private const ulong Primo = 2147483647;
        private static readonly ulong Base;
        private static readonly ulong Semilla;

        static PropiedadesGp()
        {
            byte[] b = new byte[16];
            new RNGCryptoServiceProvider().GetBytes(b);
            Base = 2 + BitConverter.ToUInt64(b, 0) % (Primo - 3);
            Semilla = BitConverter.ToUInt64(b, 8) % Primo;
        }

        private static uint Huella(ValorGp v)
        {
            ulong h = Semilla;
            for (int i = 0; i < v.Largo; i++)
            {
                ulong x = h * Base + v.Buf[v.Inicio + i] + 1; // < 2^62 + 2^8: cabe
                x = (x & Primo) + (x >> 31);
                x = (x & Primo) + (x >> 31);
                if (x >= Primo) x -= Primo;
                h = x;
            }
            return (uint)h;
        }

        public int Cuenta { get { return claves.Count; } }

        public long BytesTotales { get { return bytes; } }

        /// <summary>Estado guardado para deshacer una fusión que pasa un tope (los byte[] guardados nunca se modifican: basta copiar las listas).</summary>
        internal sealed class Copia
        {
            internal byte[][] Claves;
            internal byte[][] Valores;
            internal uint[] Huellas;
            internal long Bytes;
        }

        public Copia Guardar()
        {
            Copia c = new Copia();
            c.Claves = claves.ToArray();
            c.Valores = valores.ToArray();
            c.Huellas = huellas.ToArray();
            c.Bytes = bytes;
            return c;
        }

        public void Restaurar(Copia c)
        {
            claves.Clear();
            claves.AddRange(c.Claves);
            valores.Clear();
            valores.AddRange(c.Valores);
            huellas.Clear();
            huellas.AddRange(c.Huellas);
            bytes = c.Bytes;
        }

        /// <summary>Lo que ocuparían estas entradas en una tabla vacía (cota superior: una clave repetida cuenta dos veces).</summary>
        public static long BytesDe(List<EntradaGp> entradas)
        {
            long t = 0;
            if (entradas == null) return 0;
            for (int i = 0; i < entradas.Count; i++)
            {
                if (!entradas[i].Valor.EsNulo) t += entradas[i].Clave.Largo + entradas[i].Valor.Largo;
            }
            return t;
        }

        private int Indice(ValorGp clave, out uint huella)
        {
            huella = Huella(clave);
            for (int i = 0; i < claves.Count; i++)
            {
                if (huellas[i] == huella && clave.IgualA(claves[i])) return i;
            }
            return -1;
        }

        private int Indice(ValorGp clave)
        {
            uint h;
            return Indice(clave, out h);
        }

        /// <summary>Clave byte de una propiedad bien conocida, como la escribe el cliente: 62 xx.</summary>
        public static ValorGp ClaveByte(byte k)
        {
            return ValorGp.DeByte(k);
        }

        public bool Obtener(ValorGp clave, out ValorGp valor)
        {
            int i = Indice(clave);
            if (i < 0)
            {
                valor = new ValorGp();
                return false;
            }
            valor = ValorGp.De(valores[i]);
            return true;
        }

        public bool Obtener(byte claveByte, out ValorGp valor)
        {
            return Obtener(ClaveByte(claveByte), out valor);
        }

        /// <summary>Fija una propiedad; un valor nulo (2A) la borra, como hace Photon al fusionar.</summary>
        public void Fijar(ValorGp clave, ValorGp valor)
        {
            uint huella;
            int i = Indice(clave, out huella);
            if (valor.EsNulo)
            {
                if (i >= 0)
                {
                    bytes -= claves[i].Length + valores[i].Length;
                    claves.RemoveAt(i);
                    valores.RemoveAt(i);
                    huellas.RemoveAt(i);
                }
                return;
            }
            if (i >= 0)
            {
                bytes += valor.Largo - valores[i].Length;
                valores[i] = valor.Copiar();
            }
            else
            {
                bytes += clave.Largo + valor.Largo;
                claves.Add(clave.Copiar());
                valores.Add(valor.Copiar());
                huellas.Add(huella);
            }
        }

        public void Fusionar(List<EntradaGp> cambios)
        {
            for (int i = 0; i < cambios.Count; i++) Fijar(cambios[i].Clave, cambios[i].Valor);
        }

        /// <summary>Comprueba los valores esperados (CAS): cada clave debe existir con el mismo valor; una esperada nula casa con «no existe».</summary>
        public bool CoincidenEsperadas(List<EntradaGp> esperadas)
        {
            for (int i = 0; i < esperadas.Count; i++)
            {
                ValorGp actual;
                bool existe = Obtener(esperadas[i].Clave, out actual);
                if (esperadas[i].Valor.EsNulo)
                {
                    if (existe) return false;
                    continue;
                }
                if (!existe || !actual.IgualA(esperadas[i].Valor)) return false;
            }
            return true;
        }

        /// <summary>Escribe todas las propiedades (más las extra, que no se guardan) como Hashtable 68.</summary>
        public void EscribirHashtable(EscritorGp e, List<EntradaGp> extra)
        {
            int n = claves.Count + (extra == null ? 0 : extra.Count);
            e.CabeceraHashtable(n);
            for (int i = 0; i < claves.Count; i++)
            {
                e.Crudo(claves[i], 0, claves[i].Length);
                e.Crudo(valores[i], 0, valores[i].Length);
            }
            if (extra != null)
            {
                for (int i = 0; i < extra.Count; i++)
                {
                    e.Crudo(extra[i].Clave);
                    e.Crudo(extra[i].Valor);
                }
            }
        }

        public ValorGp ComoValor(List<EntradaGp> extra)
        {
            EscritorGp e = new EscritorGp((int)System.Math.Min(int.MaxValue / 2, BytesTotales + 16));
            EscribirHashtable(e, extra);
            return ValorGp.De(e.ToArray());
        }
    }
}
