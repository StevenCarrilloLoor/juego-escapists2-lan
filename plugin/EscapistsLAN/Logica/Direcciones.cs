// Direcciones del modo LAN: leer lo que escribe el invitado, darle forma, y clasificar y ordenar las del anfitrión
// (VPN primero). Los rangos salen de ServidorLan.RedesLan: una sola fuente de verdad con el filtro del servidor.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using ServidorLan;

namespace EscapistsLAN.Logica
{
    /// <summary>Dirección ya validada: IPv4 admitida por el modo LAN + puerto.</summary>
    public sealed class DireccionLan
    {
        public string Ip;
        public int Puerto;
        public TipoRed Red;
        /// <summary>De un rango «de internet»: puede ser una VPN con otro rango o un PC sin router. Se avisa, no se impide.</summary>
        public bool Rara;

        /// <summary>«100.64.1.2» o «100.64.1.2:5070»: el puerto solo si no es el de siempre.</summary>
        public string Texto
        {
            get { return Direcciones.Formatear(Ip, Puerto); }
        }
    }

    /// <summary>Qué red es una dirección del anfitrión, en palabras del jugador.</summary>
    public enum RedLocal
    {
        Tailscale,
        ZeroTier,
        Radmin,
        Hamachi,
        OtraVpn,
        WiFi,
        Cable,
        CableDirecto,
        Virtual,
        Otra,
    }

    public sealed class DireccionLocal
    {
        public string Ip;
        /// <summary>Lo que se dicta y se copia: la IP, y «:puerto» si no es el de siempre.</summary>
        public string Texto;
        public RedLocal Red;
        /// <summary>Nombre del adaptador tal como lo da Windows («Tailscale», «Wi-Fi», «ZeroTier One [8056…]»).</summary>
        public string NombreRed;
        public bool EsVpn;
        /// <summary>«Por tu VPN (Tailscale) · sirve desde cualquier casa», «Wi-Fi · solo en tu misma casa»…</summary>
        public string Explicacion;
    }

    public static class Direcciones
    {
        public const int PuertoPorDefecto = 5055;

        public static string Formatear(string ip, int puerto)
        {
            return puerto == PuertoPorDefecto ? ip : ip + ":" + puerto.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Lee «ip» o «ip:puerto». Devuelve null y el motivo en palabras si no vale. Solo IPv4 en números (sin nombres ni
        /// IPv6). Cualquier rango que no sea inválido vale (pedido del dueño, 27-nov: «cualquier VPN»); el de internet sale
        /// con Rara = true para que la vista avise sin impedir (una VPN puede usar cualquier rango).
        /// </summary>
        public static DireccionLan Leer(string texto, int puertoPorDefecto, out string motivo)
        {
            motivo = null;
            string t = (texto ?? string.Empty).Trim();
            if (t.Length == 0)
            {
                motivo = Textos.DireccionVacia;
                return null;
            }
            string ipTexto = t;
            int puerto = puertoPorDefecto;
            int dos = t.IndexOf(':');
            if (dos >= 0)
            {
                if (t.IndexOf(':', dos + 1) >= 0)
                {
                    motivo = Textos.DireccionIpv6;
                    return null;
                }
                ipTexto = t.Substring(0, dos).Trim();
                string p = t.Substring(dos + 1).Trim();
                int v;
                if (p.Length == 0 || p.Length > 5 || !int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out v) || v < 1 || v > 65535)
                {
                    motivo = Textos.PuertoNoValido;
                    return null;
                }
                puerto = v;
            }
            IPAddress ip;
            if (!RedesLan.IntentarLeerIPv4(ipTexto, out ip))
            {
                motivo = EsNombre(ipTexto) ? Textos.DireccionConNombre : Textos.DireccionMalEscrita;
                return null;
            }
            TipoRed red = RedesLan.Clasificar(ip);
            if (red == TipoRed.NoValida)
            {
                motivo = Textos.DireccionMalEscrita;
                return null;
            }
            DireccionLan d = new DireccionLan();
            d.Ip = ip.ToString();
            d.Puerto = puerto;
            d.Red = red;
            d.Rara = red == TipoRed.Publica;
            return d;
        }

        private static bool EsNombre(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsLetter(s[i])) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ direcciones del anfitrión

        private static bool Contiene(InterfazLocal i, string trozo)
        {
            return (i.Nombre != null && i.Nombre.IndexOf(trozo, StringComparison.OrdinalIgnoreCase) >= 0)
                || (i.Descripcion != null && i.Descripcion.IndexOf(trozo, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static readonly string[] Virtuales = { "virtualbox", "vmware", "hyper-v", "vethernet", "wsl", "docker", "loopback", "npcap", "vmnet" };
        /// <summary>
        /// Palabras de un adaptador de VPN (bloque V del dueño, 27-nov: «cualquier VPN»). Se comparan como palabras enteras
        /// del nombre y la descripción («tun» no es «Fortunate», ni «tap» «Adapter»).
        /// </summary>
        private static readonly string[] PalabrasVpn =
        {
            "wireguard", "wintun", "openvpn", "tap", "tun", "softether", "nebula", "netbird", "netmaker", "husarnet",
            "meshnet", "nordlynx", "tinc", "n2n", "vpn",
        };

        private static bool TienePalabra(InterfazLocal i, string palabra)
        {
            foreach (string texto in new string[] { i.Nombre, i.Descripcion })
            {
                if (string.IsNullOrEmpty(texto)) continue;
                int ini = -1;
                for (int k = 0; k <= texto.Length; k++)
                {
                    bool letra = k < texto.Length && char.IsLetterOrDigit(texto[k]);
                    if (letra && ini < 0) ini = k;
                    if (!letra && ini >= 0)
                    {
                        string p = texto.Substring(ini, k - ini).ToLowerInvariant();
                        // La palabra entera; «vpn» también al final de otra («protonvpn», «expressvpn»).
                        if (p == palabra || (palabra == "vpn" && p.EndsWith(palabra, StringComparison.Ordinal))) return true;
                        ini = -1;
                    }
                }
            }
            return false;
        }

        /// <summary>Parece un adaptador de VPN por su nombre, su descripción o su tipo (túnel; PPP si no es de internet).</summary>
        private static bool PareceVpn(InterfazLocal i, TipoRed rango)
        {
            for (int k = 0; k < PalabrasVpn.Length; k++)
            {
                if (TienePalabra(i, PalabrasVpn[k])) return true;
            }
            if (string.Equals(i.Tipo, "Tunnel", StringComparison.OrdinalIgnoreCase)) return true;
            // PPP es también el módem con IP pública (PPPoE): solo cuenta como VPN si su dirección no es de internet.
            return string.Equals(i.Tipo, "Ppp", StringComparison.OrdinalIgnoreCase) && rango != TipoRed.Publica;
        }

        /// <summary>
        /// De qué red es un adaptador: primero por su nombre (ZeroTier usa rangos privados), luego por su rango (Tailscale,
        /// Radmin, Hamachi) y por si parece otra VPN; si no, Wi-Fi, cable o virtual.
        /// </summary>
        public static RedLocal ClasificarInterfaz(InterfazLocal i, TipoRed rango)
        {
            if (Contiene(i, "tailscale")) return RedLocal.Tailscale;
            if (Contiene(i, "zerotier")) return RedLocal.ZeroTier;
            if (Contiene(i, "radmin")) return RedLocal.Radmin;
            if (Contiene(i, "hamachi")) return RedLocal.Hamachi;
            if (rango == TipoRed.Tailscale) return RedLocal.Tailscale;
            if (rango == TipoRed.Radmin) return RedLocal.Radmin;
            if (rango == TipoRed.Hamachi) return RedLocal.Hamachi;
            for (int k = 0; k < Virtuales.Length; k++)
            {
                if (Contiene(i, Virtuales[k])) return RedLocal.Virtual;
            }
            if (PareceVpn(i, rango)) return RedLocal.OtraVpn;
            if (rango == TipoRed.EnlaceLocal) return RedLocal.CableDirecto;
            if (string.Equals(i.Tipo, "Wireless80211", StringComparison.OrdinalIgnoreCase) || Contiene(i, "wi-fi") || Contiene(i, "wifi")
                || Contiene(i, "wlan") || Contiene(i, "wireless") || Contiene(i, "inalámbrica"))
            {
                return RedLocal.WiFi;
            }
            if (string.Equals(i.Tipo, "Ethernet", StringComparison.OrdinalIgnoreCase) || string.Equals(i.Tipo, "GigabitEthernet", StringComparison.OrdinalIgnoreCase)
                || string.Equals(i.Tipo, "FastEthernetT", StringComparison.OrdinalIgnoreCase) || Contiene(i, "ethernet"))
            {
                return RedLocal.Cable;
            }
            return RedLocal.Otra;
        }

        public static bool EsVpn(RedLocal r)
        {
            return r == RedLocal.Tailscale || r == RedLocal.ZeroTier || r == RedLocal.Radmin || r == RedLocal.Hamachi || r == RedLocal.OtraVpn;
        }

        private static int Orden(RedLocal r)
        {
            switch (r)
            {
                case RedLocal.Tailscale: return 0;
                case RedLocal.ZeroTier: return 1;
                case RedLocal.Radmin: return 2;
                case RedLocal.Hamachi: return 3;
                case RedLocal.OtraVpn: return 4;
                case RedLocal.WiFi: return 5;
                case RedLocal.Cable: return 6;
                case RedLocal.CableDirecto: return 7;
                case RedLocal.Otra: return 8;
                default: return 9; // Virtual
            }
        }

        /// <summary>
        /// Las direcciones que el anfitrión puede dictar, VPN primero (Tailscale, ZeroTier, Radmin, Hamachi, otras), luego
        /// Wi-Fi y cable, y al final redes virtuales. Una VPN sale con el rango que tenga (bloque V); una dirección de
        /// internet en un adaptador que no parece VPN (el PC conectado directo) no. Fuera también: bucle local,
        /// adaptadores caídos y repetidas.
        /// </summary>
        public static List<DireccionLocal> DelAnfitrion(List<InterfazLocal> interfaces, int puerto)
        {
            List<DireccionLocal> r = new List<DireccionLocal>();
            List<int> orden = new List<int>();
            Dictionary<string, bool> vistas = new Dictionary<string, bool>();
            if (interfaces == null) return r;
            foreach (InterfazLocal i in interfaces)
            {
                if (i == null || !i.Activa || string.Equals(i.Tipo, "Loopback", StringComparison.OrdinalIgnoreCase)) continue;
                IPAddress ip;
                if (!RedesLan.IntentarLeerIPv4(i.Ip, out ip)) continue;
                TipoRed rango = RedesLan.Clasificar(ip);
                if (rango == TipoRed.NoValida || rango == TipoRed.BucleLocal) continue;
                RedLocal red = ClasificarInterfaz(i, rango);
                if (rango == TipoRed.Publica && !EsVpn(red)) continue;
                string ipTexto = ip.ToString();
                if (vistas.ContainsKey(ipTexto)) continue;
                vistas[ipTexto] = true;
                DireccionLocal d = new DireccionLocal();
                d.Ip = ipTexto;
                d.Texto = Formatear(ipTexto, puerto);
                d.Red = red;
                d.NombreRed = string.IsNullOrEmpty(i.Nombre) ? i.Descripcion : i.Nombre;
                d.EsVpn = EsVpn(d.Red);
                d.Explicacion = Textos.ExplicarRed(d.Red, d.NombreRed);
                // Orden estable: por tipo de red y, dentro, como las dio Windows.
                int k = 0;
                while (k < r.Count && Orden(r[k].Red) <= Orden(d.Red)) k++;
                r.Insert(k, d);
            }
            return r;
        }

        public static bool HayVpn(List<DireccionLocal> l)
        {
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i].EsVpn) return true;
            }
            return false;
        }
    }

    /// <summary>Nombre del jugador en la partida LAN.</summary>
    public static class Nombres
    {
        /// <summary>El juego corta los nombres a 16 caracteres y les pone «...» (Gamer.m_GamerName): no se pasa de ahí.</summary>
        public const int Maximo = TextoSeguro.Maximo;

        /// <summary>
        /// Deja el nombre listo para viajar: sin comas ni saltos de línea (el juego reparte los jugadores en un texto separado
        /// por comas, NetUserManager.GamerRoomProperty), sin caracteres de control y con 16 como mucho. Y lo mismo que el
        /// texto que llega de fuera (C2): sin «&lt;», «&gt;», «[» ni «]», que en los diálogos del juego son marcas
        /// (TextoSeguro.Limpiar). null + motivo si no vale.
        /// </summary>
        public static string Limpiar(string texto, out string motivo)
        {
            motivo = null;
            string s = TextoSeguro.Limpiar(texto ?? string.Empty, true);
            if (s == null) motivo = Textos.NombreVacio;
            return s;
        }
    }
}
