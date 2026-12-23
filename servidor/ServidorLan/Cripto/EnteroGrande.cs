// Enteros grandes sin signo, lo justo para el Diffie-Hellman del cliente (768 bits):
// conversión big-endian, comparación, resta y potencia modular por Montgomery (CIOS).
// Hace falta porque el perfil .NET 3.5 del Mono del juego no trae System.Numerics.
using System;
using System.Security.Cryptography;

namespace ServidorLan.Cripto
{
    internal sealed class EnteroGrande
    {
        // Limbs de 32 bits, el menos significativo primero, sin ceros por arriba (cero = longitud 0).
        private readonly uint[] l;

        private EnteroGrande(uint[] limbs)
        {
            int n = limbs.Length;
            while (n > 0 && limbs[n - 1] == 0) n--;
            if (n == limbs.Length)
            {
                l = limbs;
            }
            else
            {
                l = new uint[n];
                Array.Copy(limbs, l, n);
            }
        }

        public static readonly EnteroGrande Cero = new EnteroGrande(new uint[0]);
        public static readonly EnteroGrande Uno = new EnteroGrande(new uint[] { 1 });

        public static EnteroGrande DesdeInt(uint v)
        {
            return new EnteroGrande(new uint[] { v });
        }

        /// <summary>Big-endian sin signo; los ceros de la izquierda se ignoran.</summary>
        public static EnteroGrande DesdeBytesBE(byte[] b)
        {
            int n = (b.Length + 3) / 4;
            uint[] r = new uint[n];
            for (int i = 0; i < b.Length; i++)
            {
                int desdeAbajo = b.Length - 1 - i;
                r[desdeAbajo / 4] |= (uint)b[i] << (8 * (desdeAbajo % 4));
            }
            return new EnteroGrande(r);
        }

        /// <summary>Big-endian mínimo (sin ceros a la izquierda); el cero es {0}, como BigInteger.GetBytes del cliente.</summary>
        public byte[] ABytesBE()
        {
            if (l.Length == 0) return new byte[1];
            int bits = Bits;
            int nb = (bits + 7) / 8;
            byte[] r = new byte[nb];
            for (int i = 0; i < nb; i++)
            {
                int desdeAbajo = nb - 1 - i;
                r[i] = (byte)(l[desdeAbajo / 4] >> (8 * (desdeAbajo % 4)));
            }
            return r;
        }

        public bool EsCero { get { return l.Length == 0; } }

        public bool EsImpar { get { return l.Length > 0 && (l[0] & 1) == 1; } }

        public int Bits
        {
            get
            {
                if (l.Length == 0) return 0;
                uint alto = l[l.Length - 1];
                int b = 0;
                while (alto != 0)
                {
                    b++;
                    alto >>= 1;
                }
                return (l.Length - 1) * 32 + b;
            }
        }

        private bool Bit(int i)
        {
            int w = i / 32;
            if (w >= l.Length) return false;
            return ((l[w] >> (i % 32)) & 1) == 1;
        }

        public int CompararCon(EnteroGrande o)
        {
            return Comparar(l, o.l);
        }

        private static int Comparar(uint[] a, uint[] b)
        {
            int na = a.Length;
            while (na > 0 && a[na - 1] == 0) na--;
            int nb = b.Length;
            while (nb > 0 && b[nb - 1] == 0) nb--;
            if (na != nb) return na < nb ? -1 : 1;
            for (int i = na - 1; i >= 0; i--)
            {
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            }
            return 0;
        }

        /// <summary>this - o, con this ≥ o.</summary>
        public EnteroGrande Restar(EnteroGrande o)
        {
            if (CompararCon(o) < 0) throw new ArgumentException("resta negativa");
            uint[] r = (uint[])l.Clone();
            RestarEnSitio(r, o.l);
            return new EnteroGrande(r);
        }

        /// <summary>a -= b sobre la longitud de a (módulo 2^(32·n)).</summary>
        private static void RestarEnSitio(uint[] a, uint[] b)
        {
            long prestado = 0;
            for (int i = 0; i < a.Length; i++)
            {
                long d = (long)a[i] - (i < b.Length ? b[i] : 0u) - prestado;
                if (d < 0)
                {
                    d += 0x100000000L;
                    prestado = 1;
                }
                else
                {
                    prestado = 0;
                }
                a[i] = (uint)d;
            }
        }

        /// <summary>Número aleatorio de como mucho 'bits' bits, del generador criptográfico.</summary>
        public static EnteroGrande Aleatorio(int bits, RandomNumberGenerator rng)
        {
            byte[] b = new byte[(bits + 7) / 8];
            rng.GetBytes(b);
            int sobra = b.Length * 8 - bits;
            if (sobra > 0) b[0] &= (byte)(0xFF >> sobra);
            return DesdeBytesBE(b);
        }

        /// <summary>base^exp mod m, con m impar y mayor que 1, y base de como mucho tantos limbs como m.</summary>
        public static EnteroGrande ModPow(EnteroGrande b, EnteroGrande e, EnteroGrande m)
        {
            if (!m.EsImpar) throw new ArgumentException("el módulo debe ser impar (Montgomery)");
            if (m.CompararCon(Uno) == 0) return Cero;
            int n = m.l.Length;
            if (b.l.Length > n) throw new ArgumentException("la base tiene más limbs que el módulo");
            uint[] mod = m.l;
            uint minv = InversoNegado(mod[0]);
            uint[] r2 = CalcularR2(mod, n);
            uint[] uno = new uint[n];
            uno[0] = 1;
            uint[] bb = new uint[n];
            Array.Copy(b.l, bb, b.l.Length);
            uint[] x = MontMul(uno, r2, mod, minv, n);   // R mod m (1 en forma Montgomery)
            uint[] bm = MontMul(bb, r2, mod, minv, n);   // base·R mod m
            for (int i = e.Bits - 1; i >= 0; i--)
            {
                x = MontMul(x, x, mod, minv, n);
                if (e.Bit(i)) x = MontMul(x, bm, mod, minv, n);
            }
            return new EnteroGrande(MontMul(x, uno, mod, minv, n));
        }

        /// <summary>-m0^-1 mod 2^32 por Newton (cada paso dobla los bits correctos).</summary>
        private static uint InversoNegado(uint m0)
        {
            uint x = m0; // correcto en 3 bits para m0 impar
            for (int i = 0; i < 5; i++) x = unchecked(x * (2u - m0 * x));
            return unchecked(0u - x);
        }

        /// <summary>R² mod m con R = 2^(32·n), por duplicaciones con resta condicional (sin división).</summary>
        private static uint[] CalcularR2(uint[] m, int n)
        {
            uint[] r = new uint[n];
            r[0] = 1;
            int pasos = 64 * n;
            for (int k = 0; k < pasos; k++)
            {
                uint acarreo = 0;
                for (int j = 0; j < n; j++)
                {
                    uint v = r[j];
                    r[j] = (v << 1) | acarreo;
                    acarreo = v >> 31;
                }
                if (acarreo != 0 || Comparar(r, m) >= 0) RestarEnSitio(r, m);
            }
            return r;
        }

        /// <summary>a·b·R^-1 mod m (CIOS). Requiere a·b menor que m·R; el resultado queda en [0, m).</summary>
        private static uint[] MontMul(uint[] a, uint[] b, uint[] m, uint minv, int n)
        {
            uint[] t = new uint[n + 2];
            for (int i = 0; i < n; i++)
            {
                ulong c = 0;
                ulong bi = b[i];
                for (int j = 0; j < n; j++)
                {
                    ulong s = (ulong)t[j] + (ulong)a[j] * bi + c;
                    t[j] = (uint)s;
                    c = s >> 32;
                }
                ulong s2 = (ulong)t[n] + c;
                t[n] = (uint)s2;
                t[n + 1] = (uint)(s2 >> 32);

                uint mm = unchecked(t[0] * minv);
                ulong s3 = (ulong)t[0] + (ulong)mm * m[0];
                c = s3 >> 32;
                for (int j = 1; j < n; j++)
                {
                    ulong s = (ulong)t[j] + (ulong)mm * m[j] + c;
                    t[j - 1] = (uint)s;
                    c = s >> 32;
                }
                ulong s4 = (ulong)t[n] + c;
                t[n - 1] = (uint)s4;
                t[n] = t[n + 1] + (uint)(s4 >> 32);
                t[n + 1] = 0;
            }
            uint[] res = new uint[n];
            Array.Copy(t, res, n);
            if (t[n] != 0 || Comparar(res, m) >= 0) RestarEnSitio(res, m);
            return res;
        }

        public override string ToString()
        {
            byte[] b = ABytesBE();
            return BitConverter.ToString(b).Replace("-", "");
        }
    }
}
