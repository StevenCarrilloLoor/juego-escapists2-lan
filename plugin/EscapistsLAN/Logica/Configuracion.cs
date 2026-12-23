// Configuración del modo LAN guardada en BepInEx\config (SPEC-PLUGIN.md §2): nombre, identificador, puerto, última
// dirección, recientes y registro detallado. Valida todo lo que lee: un fichero editado a mano no tumba el plugin.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EscapistsLAN.Logica
{
    /// <summary>Una partida en la que se entró: para «Recientes» y «Volver a entrar».</summary>
    public sealed class Reciente
    {
        public string Direccion;
        public string NombreAnfitrion;
        public string Prision;
    }

    public sealed class ConfiguracionLan
    {
        public const string ClaveNombre = "Nombre";
        public const string ClaveId = "Identificador";
        public const string ClavePuerto = "Puerto";
        public const string ClaveUltima = "UltimaDireccion";
        public const string ClaveRecientes = "Recientes";
        public const string ClaveDetallado = "RegistroDetallado";
        public const int MaximoRecientes = 5;
        /// <summary>
        /// Topes de lo que se guarda de cada reciente (C2): la dirección más larga es «255.255.255.255:65535»; el nombre del
        /// anfitrión, 16 (TextoSeguro); la prisión (traducida en este PC), de sobra para cualquier idioma.
        /// </summary>
        public const int MaximoDireccion = 21, MaximoPrision = 64;
        /// <summary>Direcciones remotas que el anfitrión dejó entrar a mano («Dejarle entrar»), separadas por comas.</summary>
        public const string ClavePermitidas = "DireccionesPermitidas";
        public const int MaximoPermitidas = 8;
        /// <summary>Puertos que puede usar el anfitrión: el servidor abre este y el siguiente.</summary>
        public const int PuertoMinimo = 1024, PuertoMaximo = 65534;

        private readonly IAlmacen almacen;
        private readonly Func<byte[]> azar;

        /// <param name="azar">8 bytes al azar para crear el identificador la primera vez (en las pruebas, fijos).</param>
        public ConfiguracionLan(IAlmacen almacen, Func<byte[]> azar)
        {
            this.almacen = almacen;
            this.azar = azar;
        }

        /// <summary>Nombre elegido; null si el jugador aún no eligió (entonces se usa el de Steam).</summary>
        public string Nombre
        {
            get
            {
                string m;
                string n = almacen.Leer(ClaveNombre, string.Empty);
                return string.IsNullOrEmpty(n) ? null : Nombres.Limpiar(n, out m);
            }
            set { almacen.Escribir(ClaveNombre, value ?? string.Empty); }
        }

        /// <summary>
        /// Identificador de red estable de este jugador («LAN-» + 16 hex), creado la primera vez. Va en lugar del SteamID en lo
        /// que viaja a la sala (D7); nunca sustituye a GetUniqueID (carpeta y clave de los guardados).
        /// </summary>
        public string Id
        {
            get
            {
                string id = almacen.Leer(ClaveId, string.Empty);
                if (EsIdValido(id)) return id;
                byte[] b = azar();
                StringBuilder sb = new StringBuilder("LAN-");
                for (int i = 0; i < 8; i++) sb.Append((i < b.Length ? b[i] : (byte)0).ToString("x2", CultureInfo.InvariantCulture));
                id = sb.ToString();
                almacen.Escribir(ClaveId, id);
                return id;
            }
        }

        public static bool EsIdValido(string id)
        {
            if (id == null || id.Length != 20 || !id.StartsWith("LAN-", StringComparison.Ordinal)) return false;
            for (int i = 4; i < id.Length; i++)
            {
                char c = id[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }

        public int Puerto
        {
            get
            {
                int p;
                string s = almacen.Leer(ClavePuerto, Direcciones.PuertoPorDefecto.ToString(CultureInfo.InvariantCulture));
                if (!int.TryParse(s.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out p) || !PuertoValido(p)) return Direcciones.PuertoPorDefecto;
                return p;
            }
            set { almacen.Escribir(ClavePuerto, value.ToString(CultureInfo.InvariantCulture)); }
        }

        public static bool PuertoValido(int p)
        {
            return p >= PuertoMinimo && p <= PuertoMaximo;
        }

        public string UltimaDireccion
        {
            get
            {
                string s = almacen.Leer(ClaveUltima, string.Empty).Trim();
                return s.Length == 0 ? null : s;
            }
            set { almacen.Escribir(ClaveUltima, value ?? string.Empty); }
        }

        public bool RegistroDetallado
        {
            get { return string.Equals(almacen.Leer(ClaveDetallado, "false").Trim(), "true", StringComparison.OrdinalIgnoreCase); }
            set { almacen.Escribir(ClaveDetallado, value ? "true" : "false"); }
        }

        // ------------------------------------------------------------------ recientes

        /// <summary>
        /// De la más reciente a la más antigua, sin direcciones repetidas. Un .cfg viejo o editado a mano no mete nada raro:
        /// el nombre sale limpio (TextoSeguro, C2), la prisión acotada y una dirección que no cabe en ninguna se salta.
        /// </summary>
        public List<Reciente> Recientes()
        {
            List<Reciente> r = new List<Reciente>();
            string s = almacen.Leer(ClaveRecientes, string.Empty);
            foreach (string linea in s.Split('|'))
            {
                if (linea.Length == 0) continue;
                string[] c = linea.Split(';');
                if (c.Length < 1 || Desescapar(c[0]).Trim().Length == 0 || Desescapar(c[0]).Trim().Length > MaximoDireccion) continue;
                Reciente x = new Reciente();
                x.Direccion = Desescapar(c[0]).Trim();
                x.NombreAnfitrion = c.Length > 1 ? TextoSeguro.Limpiar(Desescapar(c[1])) : null;
                x.Prision = c.Length > 2 ? Nulo(Acotar(Desescapar(c[2]), MaximoPrision)) : null;
                bool repetida = false;
                for (int i = 0; i < r.Count; i++) if (r[i].Direccion == x.Direccion) repetida = true;
                if (!repetida) r.Add(x);
                if (r.Count >= MaximoRecientes) break;
            }
            return r;
        }

        /// <summary>
        /// Pone (o sube) una partida al principio; conserva lo que ya se sabía de ella si ahora no viene. Con tope (C2): el
        /// nombre del anfitrión llega por la red y se leía y partía de nuevo en cada Reconstruir, varias veces por segundo.
        /// </summary>
        public void Recordar(string direccion, string nombreAnfitrion, string prision)
        {
            if (string.IsNullOrEmpty(direccion) || direccion.Length > MaximoDireccion) return;
            List<Reciente> l = Recientes();
            Reciente nueva = new Reciente();
            nueva.Direccion = direccion;
            nueva.NombreAnfitrion = TextoSeguro.Limpiar(nombreAnfitrion);
            nueva.Prision = Nulo(Acotar(prision, MaximoPrision));
            for (int i = l.Count - 1; i >= 0; i--)
            {
                if (l[i].Direccion != direccion) continue;
                if (nueva.NombreAnfitrion == null) nueva.NombreAnfitrion = l[i].NombreAnfitrion;
                if (nueva.Prision == null) nueva.Prision = l[i].Prision;
                l.RemoveAt(i);
            }
            l.Insert(0, nueva);
            if (l.Count > MaximoRecientes) l.RemoveRange(MaximoRecientes, l.Count - MaximoRecientes);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < l.Count; i++)
            {
                if (i > 0) sb.Append('|');
                sb.Append(Escapar(l[i].Direccion)).Append(';').Append(Escapar(l[i].NombreAnfitrion)).Append(';').Append(Escapar(l[i].Prision));
            }
            almacen.Escribir(ClaveRecientes, sb.ToString());
        }

        // ------------------------------------------------------------------ direcciones que el anfitrión dejó entrar (bloque V)

        /// <summary>De la más reciente a la más antigua; solo IPv4 en números y sin repetir (un .cfg editado a mano no rompe nada).</summary>
        public List<string> Permitidas()
        {
            List<string> r = new List<string>();
            foreach (string t in almacen.Leer(ClavePermitidas, string.Empty).Split(','))
            {
                System.Net.IPAddress ip;
                if (!ServidorLan.RedesLan.IntentarLeerIPv4(t.Trim(), out ip)) continue;
                string s = ip.ToString();
                if (!r.Contains(s)) r.Add(s);
                if (r.Count >= MaximoPermitidas) break;
            }
            return r;
        }

        /// <summary>«Dejarle entrar»: la sube al principio y guarda como mucho MaximoPermitidas.</summary>
        public void Permitir(string ip)
        {
            System.Net.IPAddress dir;
            if (!ServidorLan.RedesLan.IntentarLeerIPv4((ip ?? string.Empty).Trim(), out dir)) return;
            List<string> l = Permitidas();
            l.Remove(dir.ToString());
            l.Insert(0, dir.ToString());
            if (l.Count > MaximoPermitidas) l.RemoveRange(MaximoPermitidas, l.Count - MaximoPermitidas);
            almacen.Escribir(ClavePermitidas, string.Join(",", l.ToArray()));
        }

        /// <summary>Quita una dirección de las permitidas (el laboratorio la deja como estaba tras caso=rechazado).</summary>
        public void Olvidar(string ip)
        {
            List<string> l = Permitidas();
            if (!l.Remove((ip ?? string.Empty).Trim())) return;
            almacen.Escribir(ClavePermitidas, string.Join(",", l.ToArray()));
        }

        private static string Nulo(string s)
        {
            return string.IsNullOrEmpty(s) ? null : s;
        }

        /// <summary>Corta a <paramref name="maximo"/> caracteres sin partir uno de dos mitades.</summary>
        private static string Acotar(string s, int maximo)
        {
            if (s == null || s.Length <= maximo) return s;
            int n = char.IsHighSurrogate(s[maximo - 1]) ? maximo - 1 : maximo;
            return s.Substring(0, n);
        }

        /// <summary>«|» separa partidas y «;» campos: se escapan con %7C, %3B y %25; los saltos de línea se quitan.</summary>
        private static string Escapar(string s)
        {
            if (s == null) return string.Empty;
            return s.Replace("%", "%25").Replace("|", "%7C").Replace(";", "%3B").Replace("\r", " ").Replace("\n", " ");
        }

        private static string Desescapar(string s)
        {
            return s.Replace("%7C", "|").Replace("%3B", ";").Replace("%25", "%");
        }
    }
}
