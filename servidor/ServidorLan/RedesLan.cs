// Qué direcciones IPv4 cuentan como «red local o VPN» para el modo LAN. Una sola fuente de verdad: la usan el servidor
// (filtro de conexiones entrantes) y el plugin (validar lo que escribe el invitado y clasificar las IP del anfitrión).
using System;
using System.Net;
using System.Net.Sockets;

namespace ServidorLan
{
    /// <summary>De qué tipo de red es una dirección, por su rango.</summary>
    public enum TipoRed
    {
        /// <summary>No es una IPv4 utilizable (0.0.0.0, difusión, multidifusión, IPv6...).</summary>
        NoValida,
        /// <summary>127.0.0.0/8: este mismo PC.</summary>
        BucleLocal,
        /// <summary>10/8, 172.16/12, 192.168/16 (RFC 1918): Wi-Fi o cable de casa, y ZeroTier (usa estos rangos).</summary>
        Privada,
        /// <summary>169.254/16: cable directo entre dos PC sin router.</summary>
        EnlaceLocal,
        /// <summary>100.64/10 (CGNAT): Tailscale.</summary>
        Tailscale,
        /// <summary>26/8: Radmin VPN.</summary>
        Radmin,
        /// <summary>25/8: LogMeIn Hamachi.</summary>
        Hamachi,
        /// <summary>Cualquier otra: internet. El modo LAN no la acepta.</summary>
        Publica,
    }

    public static class RedesLan
    {
        /// <summary>Clasifica una dirección por su rango. Las IPv6 (y las IPv4 mapeadas a IPv6) salen NoValida, salvo ::1.</summary>
        public static TipoRed Clasificar(IPAddress ip)
        {
            if (ip == null) return TipoRed.NoValida;
            if (ip.AddressFamily == AddressFamily.InterNetworkV6) return IPAddress.IsLoopback(ip) ? TipoRed.BucleLocal : TipoRed.NoValida;
            if (ip.AddressFamily != AddressFamily.InterNetwork) return TipoRed.NoValida;
            byte[] b = ip.GetAddressBytes();
            if (b[0] == 0 || b[0] >= 224) return TipoRed.NoValida;            // 0/8, multidifusión, reservadas y difusión
            if (b[0] == 127) return TipoRed.BucleLocal;
            if (b[0] == 10) return TipoRed.Privada;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return TipoRed.Privada;
            if (b[0] == 192 && b[1] == 168) return TipoRed.Privada;
            if (b[0] == 169 && b[1] == 254) return TipoRed.EnlaceLocal;
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return TipoRed.Tailscale;
            if (b[0] == 26) return TipoRed.Radmin;
            if (b[0] == 25) return TipoRed.Hamachi;
            return TipoRed.Publica;
        }

        /// <summary>¿Se admite en el modo LAN? Bucle local, privadas, enlace local y VPN conocidas; nunca internet.</summary>
        public static bool EsPermitida(IPAddress ip)
        {
            TipoRed t = Clasificar(ip);
            return t != TipoRed.NoValida && t != TipoRed.Publica;
        }

        /// <summary>¿El rango es el de una VPN conocida? (ZeroTier usa rangos privados: se reconoce por el nombre del adaptador.)</summary>
        public static bool EsRangoDeVpn(TipoRed t)
        {
            return t == TipoRed.Tailscale || t == TipoRed.Radmin || t == TipoRed.Hamachi;
        }

        /// <summary>IPv4 literal de cuatro números (sin nombres DNS: «localhost» se resolvería a ::1 primero, SERVIDOR.md).</summary>
        public static bool IntentarLeerIPv4(string texto, out IPAddress ip)
        {
            ip = null;
            if (string.IsNullOrEmpty(texto)) return false;
            string[] partes = texto.Split('.');
            if (partes.Length != 4) return false;
            byte[] b = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                string p = partes[i];
                if (p.Length == 0 || p.Length > 3) return false;
                int v = 0;
                for (int j = 0; j < p.Length; j++)
                {
                    char c = p[j];
                    if (c < '0' || c > '9') return false;
                    v = v * 10 + (c - '0');
                }
                if (v > 255) return false;
                b[i] = (byte)v;
            }
            ip = new IPAddress(b);
            return true;
        }
    }
}
