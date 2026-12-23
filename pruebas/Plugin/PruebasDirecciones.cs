// Direcciones (lo que escribe el invitado y las del anfitrión), nombres y configuración guardada.
using System.Collections.Generic;
using EscapistsLAN.Logica;
using ServidorLan;

namespace PruebasPlugin
{
    internal static class PruebasDirecciones
    {
        public static void Registrar()
        {
            Programa.Registrar("P01 dirección del invitado: válidas, puerto y motivos en palabras", LeerDirecciones);
            Programa.Registrar("P02 direcciones del anfitrión: VPN primero, Wi-Fi y cable, fuera bucle e internet", DelAnfitrion);
            Programa.Registrar("P03 nombre: sin comas ni saltos, 16 como mucho, vacío no vale", NombresLimpios);
            Programa.Registrar("P04 configuración: id estable, puerto validado, recientes sin repetir", Configuracion);
        }

        private static void LeerDirecciones()
        {
            string m;
            DireccionLan d = Direcciones.Leer("100.101.102.103", 5055, out m);
            Afirmar.Cierto(d != null, "Tailscale válida: " + m);
            Afirmar.Igual("100.101.102.103", d.Ip, "ip");
            Afirmar.Igual(5055, d.Puerto, "puerto por defecto");
            Afirmar.Igual("100.101.102.103", d.Texto, "sin puerto si es el de siempre");
            Afirmar.Igual(TipoRed.Tailscale, d.Red, "red");
            d = Direcciones.Leer("  192.168.1.20:5070 ", 5055, out m);
            Afirmar.Cierto(d != null, "con puerto y espacios: " + m);
            Afirmar.Igual(5070, d.Puerto, "puerto escrito");
            Afirmar.Igual("192.168.1.20:5070", d.Texto, "texto con puerto");
            Afirmar.Cierto(Direcciones.Leer("127.0.0.1", 5055, out m) != null, "bucle local (laboratorio)");
            Afirmar.Cierto(Direcciones.Leer("26.10.20.30", 5055, out m) != null, "Radmin");
            Afirmar.Cierto(Direcciones.Leer("10.147.17.4", 5055, out m) != null, "ZeroTier");

            string[,] malas =
            {
                { "", Textos.DireccionVacia }, { "   ", Textos.DireccionVacia },
                // «8.8.8.8» salía de aquí con «es de internet»: el bloque V del dueño la admite con aviso (P37).
                { "1.2.3", Textos.DireccionMalEscrita }, { "256.1.1.1", Textos.DireccionMalEscrita },
                { "localhost", Textos.DireccionConNombre }, { "pc-de-ana", Textos.DireccionConNombre }, { "0.0.0.0", Textos.DireccionMalEscrita },
                { "100.64.1.2:", Textos.PuertoNoValido }, { "100.64.1.2:0", Textos.PuertoNoValido }, { "100.64.1.2:70000", Textos.PuertoNoValido },
                { "100.64.1.2:ab", Textos.PuertoNoValido }, { "fe80::1", Textos.DireccionIpv6 }, { ":5055", Textos.DireccionMalEscrita },
            };
            for (int i = 0; i < malas.GetLength(0); i++)
            {
                d = Direcciones.Leer(malas[i, 0], 5055, out m);
                Afirmar.Cierto(d == null, "«" + malas[i, 0] + "» no vale");
                Afirmar.Igual(malas[i, 1], m, "motivo de «" + malas[i, 0] + "»");
            }
            Afirmar.Igual("1.2.3.4", Direcciones.Formatear("1.2.3.4", 5055), "formatear sin puerto");
            Afirmar.Igual("1.2.3.4:5057", Direcciones.Formatear("1.2.3.4", 5057), "formatear con puerto");
        }

        private static List<InterfazLocal> Interfaces()
        {
            List<InterfazLocal> l = new List<InterfazLocal>();
            l.Add(new InterfazLocal("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz", "Wireless80211", "192.168.1.20"));
            l.Add(new InterfazLocal("VirtualBox Host-Only Network", "VirtualBox Host-Only Ethernet Adapter", "Ethernet", "192.168.56.1"));
            l.Add(new InterfazLocal("Loopback Pseudo-Interface 1", "Software Loopback Interface 1", "Loopback", "127.0.0.1"));
            l.Add(new InterfazLocal("Ethernet", "Realtek PCIe GbE Family Controller", "Ethernet", "192.168.1.30"));
            l.Add(new InterfazLocal("Radmin VPN", "Famatech Radmin VPN Ethernet Adapter", "Ethernet", "26.11.22.33"));
            l.Add(new InterfazLocal("ZeroTier One [8056c2e21c000001]", "ZeroTier Virtual Port", "Ethernet", "10.147.17.4"));
            l.Add(new InterfazLocal("Tailscale", "Tailscale Tunnel", "Unknown", "100.101.102.103"));
            l.Add(new InterfazLocal("Módem", "Adaptador con IP pública", "Ppp", "81.40.1.2"));
            l.Add(new InterfazLocal("Tailscale", "Tailscale Tunnel", "Unknown", "100.101.102.103")); // repetida
            InterfazLocal caida = new InterfazLocal("Ethernet 2", "Otra tarjeta", "Ethernet", "192.168.0.9");
            caida.Activa = false;
            l.Add(caida);
            return l;
        }

        private static void DelAnfitrion()
        {
            List<DireccionLocal> d = Direcciones.DelAnfitrion(Interfaces(), 5055);
            string orden = "";
            foreach (DireccionLocal x in d) orden += x.Red + " ";
            Afirmar.Igual("Tailscale ZeroTier Radmin WiFi Cable Virtual ", orden, "orden");
            Afirmar.Igual("100.101.102.103", d[0].Texto, "la de Tailscale en grande, sin puerto");
            Afirmar.Igual("Por tu VPN (Tailscale) · sirve desde cualquier casa", d[0].Explicacion, "explicación de Tailscale");
            Afirmar.Igual("Wi-Fi · solo en tu misma casa", d[3].Explicacion, "explicación del Wi-Fi");
            Afirmar.Cierto(d[1].EsVpn && d[2].EsVpn && !d[3].EsVpn && !d[5].EsVpn, "cuáles son VPN");
            Afirmar.Contiene("ZeroTier One", d[1].NombreRed, "nombre de la red");
            Afirmar.Cierto(Direcciones.HayVpn(d), "hay VPN");
            d = Direcciones.DelAnfitrion(Interfaces(), 5070);
            Afirmar.Igual("100.101.102.103:5070", d[0].Texto, "con otro puerto, se dicta con él");

            List<InterfazLocal> soloWifi = new List<InterfazLocal>();
            soloWifi.Add(new InterfazLocal("Wi-Fi", "Intel", "Wireless80211", "192.168.1.20"));
            d = Direcciones.DelAnfitrion(soloWifi, 5055);
            Afirmar.Igual(1, d.Count, "solo el Wi-Fi");
            Afirmar.Cierto(!Direcciones.HayVpn(d), "sin VPN");
            // Tailscale reconocido solo por el rango (adaptador sin nombre útil, como puede darlo Mono).
            List<InterfazLocal> sinNombre = new List<InterfazLocal>();
            sinNombre.Add(new InterfazLocal("{6A1B…}", "", "Unknown", "100.80.1.2"));
            sinNombre.Add(new InterfazLocal("{7C2D…}", "", "Unknown", "169.254.3.4"));
            d = Direcciones.DelAnfitrion(sinNombre, 5055);
            Afirmar.Igual(RedLocal.Tailscale, d[0].Red, "100.64/10 es Tailscale aunque no se llame así");
            Afirmar.Igual(RedLocal.CableDirecto, d[1].Red, "169.254 es cable directo");
            Afirmar.Igual(0, Direcciones.DelAnfitrion(null, 5055).Count, "sin interfaces");
        }

        private static void NombresLimpios()
        {
            string m;
            Afirmar.Igual("Ana", Nombres.Limpiar("  Ana  ", out m), "recorta");
            Afirmar.Igual("Ana Bea", Nombres.Limpiar("Ana,Bea", out m), "sin comas (separan los Gamers en la sala)");
            Afirmar.Igual("Ana Bea", Nombres.Limpiar("Ana\r\n\tBea", out m), "sin saltos ni tabuladores");
            Afirmar.Igual("1234567890123456", Nombres.Limpiar("12345678901234567890", out m), "16 como mucho");
            Afirmar.Igual(16, Nombres.Limpiar("Un nombre larguísimo de verdad", out m).Length, "16");
            Afirmar.Igual("Ñandú", Nombres.Limpiar("Ñandú", out m), "tildes y eñes se conservan");
            Afirmar.Cierto(Nombres.Limpiar("", out m) == null && m == Textos.NombreVacio, "vacío");
            Afirmar.Cierto(Nombres.Limpiar(" , ,\n", out m) == null, "solo separadores");
            Afirmar.Cierto(Nombres.Limpiar(null, out m) == null, "null");
        }

        private static void Configuracion()
        {
            AlmacenMemoria a = new AlmacenMemoria();
            int llamadas = 0;
            ConfiguracionLan c = new ConfiguracionLan(a, delegate { llamadas++; return new byte[] { 1, 2, 3, 4, 0xAB, 0xCD, 0xEF, 0x10 }; });
            Afirmar.Igual("LAN-01020304abcdef10", c.Id, "id creado");
            Afirmar.Igual("LAN-01020304abcdef10", c.Id, "id estable");
            Afirmar.Igual(1, llamadas, "el azar solo se pide una vez");
            ConfiguracionLan otra = new ConfiguracionLan(a, delegate { return new byte[8]; });
            Afirmar.Igual("LAN-01020304abcdef10", otra.Id, "el id sobrevive a reiniciar");
            a.Valores[ConfiguracionLan.ClaveId] = "76561197960265728";
            Afirmar.Cierto(ConfiguracionLan.EsIdValido(new ConfiguracionLan(a, delegate { return new byte[] { 9, 9, 9, 9, 9, 9, 9, 9 }; }).Id), "un id que no es nuestro se rehace");

            Afirmar.Igual(5055, c.Puerto, "puerto por defecto");
            foreach (string malo in new string[] { "abc", "80", "70000", "65535", "", "-5055" })
            {
                a.Valores[ConfiguracionLan.ClavePuerto] = malo;
                Afirmar.Igual(5055, c.Puerto, "puerto guardado «" + malo + "» → 5055");
            }
            c.Puerto = 5070;
            Afirmar.Igual(5070, c.Puerto, "puerto guardado");

            Afirmar.Cierto(c.Nombre == null, "sin nombre elegido → el de Steam");
            c.Nombre = "Ana";
            Afirmar.Igual("Ana", c.Nombre, "nombre guardado");
            a.Valores[ConfiguracionLan.ClaveNombre] = "Ana,\nmala";
            Afirmar.Igual("Ana mala", c.Nombre, "un nombre editado a mano se limpia al leerlo");

            Afirmar.Igual(0, c.Recientes().Count, "sin recientes");
            c.Recordar("100.64.1.2", "Ana; la | jefa", "Centre Perks");
            c.Recordar("192.168.1.20:5070", null, null);
            c.Recordar("100.64.1.2", null, "Gulag");
            List<Reciente> r = c.Recientes();
            Afirmar.Igual(2, r.Count, "sin repetir");
            Afirmar.Igual("100.64.1.2", r[0].Direccion, "la última, primero");
            Afirmar.Igual("Ana; la | jefa", r[0].NombreAnfitrion, "conserva lo que ya sabía, con ; y | escapados");
            Afirmar.Igual("Gulag", r[0].Prision, "y actualiza lo nuevo");
            Afirmar.Igual("192.168.1.20:5070", r[1].Direccion, "segunda");
            for (int i = 0; i < 8; i++) c.Recordar("10.0.0." + i, "H" + i, null);
            Afirmar.Igual(ConfiguracionLan.MaximoRecientes, c.Recientes().Count, "tope de recientes");
            Afirmar.Igual("10.0.0.7", c.Recientes()[0].Direccion, "la más reciente");

            Afirmar.Cierto(!c.RegistroDetallado, "registro detallado apagado por defecto");
            c.RegistroDetallado = true;
            Afirmar.Cierto(c.RegistroDetallado, "registro detallado");
            c.UltimaDireccion = "100.64.1.2";
            Afirmar.Igual("100.64.1.2", c.UltimaDireccion, "última dirección");
        }
    }
}
