// Cifrado de carga útil de Photon, lado servidor (PROTOCOLO-PHOTON.md §4):
// Diffie-Hellman con el primo Oakley de 768 bits (RFC 2409, grupo 1) y generador 22, secreto de 160 bits;
// clave AES = SHA-256(secreto compartido en big-endian mínimo); Rijndael con bloque de 128 (AES-256),
// CBC, IV de 16 ceros, PKCS7, cada mensaje cifrado suelto. Igual que DiffieHellmanCryptoProvider del cliente.
using System;
using System.Security.Cryptography;

namespace ServidorLan.Cripto
{
    internal sealed class CifradoCarga
    {
        /// <summary>RFC 2409 §6.1, primer grupo Oakley (768 bits).</summary>
        private static readonly byte[] PrimoOakley768 = HexABytes(
            "FFFFFFFFFFFFFFFFC90FDAA22168C234C4C6628B80DC1CD1" +
            "29024E088A67CC74020BBEA63B139B22514A08798E3404DD" +
            "EF9519B3CD3A431B302B0A6DF25F14374FE1356D6D51C245" +
            "E485B576625E7EC6F44C42E9A63A3620FFFFFFFFFFFFFFFF");

        internal static readonly EnteroGrande Primo = EnteroGrande.DesdeBytesBE(PrimoOakley768);
        internal static readonly EnteroGrande Generador = EnteroGrande.DesdeInt(22);
        private static readonly EnteroGrande PrimoMenosUno = Primo.Restar(EnteroGrande.Uno);

        private static readonly RandomNumberGenerator Azar = new RNGCryptoServiceProvider();

        private readonly byte[] clave;
        // Dos instancias: una la usa solo el hilo lector (descifrar) y otra solo el escritor (cifrar).
        private readonly RijndaelManaged algCifrar;
        private readonly RijndaelManaged algDescifrar;

        private CifradoCarga(byte[] claveAes)
        {
            clave = claveAes;
            algCifrar = NuevoAlgoritmo(claveAes);
            algDescifrar = NuevoAlgoritmo(claveAes);
        }

        /// <summary>Solo para pruebas: crea el cifrado a partir de una clave AES ya derivada.</summary>
        internal static CifradoCarga DesdeClave(byte[] claveAes)
        {
            return new CifradoCarga((byte[])claveAes.Clone());
        }

        internal byte[] Clave { get { return (byte[])clave.Clone(); } }

        private static RijndaelManaged NuevoAlgoritmo(byte[] k)
        {
            RijndaelManaged r = new RijndaelManaged();
            r.Mode = CipherMode.CBC;
            r.Padding = PaddingMode.PKCS7;
            r.BlockSize = 128;
            r.Key = k;
            r.IV = new byte[16];
            return r;
        }

        /// <summary>Par de claves del servidor para una conexión.</summary>
        internal sealed class ParDh
        {
            public EnteroGrande Secreto;
            public byte[] ClavePublica;
        }

        internal static ParDh NuevoPar()
        {
            EnteroGrande s;
            lock (Azar)
            {
                do
                {
                    s = EnteroGrande.Aleatorio(160, Azar);
                }
                while (s.EsCero || s.CompararCon(PrimoMenosUno) >= 0);
            }
            ParDh par = new ParDh();
            par.Secreto = s;
            par.ClavePublica = EnteroGrande.ModPow(Generador, s, Primo).ABytesBE();
            return par;
        }

        /// <summary>
        /// Deriva el cifrado de la conexión a partir de la clave pública del cliente.
        /// Devuelve null si la clave del cliente no es válida (debe cumplir 1 &lt; y &lt; p-1).
        /// </summary>
        internal static CifradoCarga Derivar(ParDh par, byte[] clavePublicaCliente)
        {
            if (clavePublicaCliente == null || clavePublicaCliente.Length == 0 || clavePublicaCliente.Length > 97) return null;
            EnteroGrande y = EnteroGrande.DesdeBytesBE(clavePublicaCliente);
            if (y.CompararCon(EnteroGrande.Uno) <= 0 || y.CompararCon(PrimoMenosUno) >= 0) return null;
            byte[] compartido = EnteroGrande.ModPow(y, par.Secreto, Primo).ABytesBE();
            byte[] k;
            using (SHA256 sha = new SHA256Managed())
            {
                k = sha.ComputeHash(compartido);
            }
            return new CifradoCarga(k);
        }

        /// <summary>Lo llama solo el hilo escritor de la conexión.</summary>
        internal byte[] Cifrar(byte[] datos, int inicio, int n)
        {
            using (ICryptoTransform t = algCifrar.CreateEncryptor())
            {
                return t.TransformFinalBlock(datos, inicio, n);
            }
        }

        /// <summary>Lo llama solo el hilo lector de la conexión. Lanza CryptographicException si el relleno no cuadra.</summary>
        internal byte[] Descifrar(byte[] datos, int inicio, int n)
        {
            using (ICryptoTransform t = algDescifrar.CreateDecryptor())
            {
                return t.TransformFinalBlock(datos, inicio, n);
            }
        }

        private static byte[] HexABytes(string hex)
        {
            byte[] r = new byte[hex.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(hex.Substring(2 * i, 2), 16);
            return r;
        }
    }
}
