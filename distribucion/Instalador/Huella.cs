using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace EscapistsLAN.Instalador
{
    /// <summary>SHA-256 en hexadecimal minúscula: la huella con la que el registro reconoce un archivo como suyo.</summary>
    public static class Huella
    {
        public static string Sha256(byte[] datos)
        {
            using (SHA256 h = SHA256.Create())
            {
                return Hex(h.ComputeHash(datos));
            }
        }

        public static string DeArchivo(string ruta)
        {
            using (FileStream f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (SHA256 h = SHA256.Create())
            {
                return Hex(h.ComputeHash(f));
            }
        }

        private static string Hex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
