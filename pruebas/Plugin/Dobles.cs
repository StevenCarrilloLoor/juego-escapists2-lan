// Dobles de lo que el modelo necesita del mundo (Logica\Contratos.cs). Apuntan cada orden para que la prueba la mire.
using System.Collections.Generic;
using System.Net.Sockets;
using EscapistsLAN.Logica;
using ServidorLan;

namespace PruebasPlugin
{
    internal sealed class AlmacenMemoria : IAlmacen
    {
        public readonly Dictionary<string, string> Valores = new Dictionary<string, string>();
        public int Escrituras;
        /// <summary>Si no es null, escribir esta clave lanza IOException (como el .cfg de BepInEx bloqueado un momento).</summary>
        public string FallarEn;
        /// <summary>Se llama cada vez que una escritura falla por FallarEn (para contar reintentos).</summary>
        public System.Action AlFallar;

        public string Leer(string clave, string porDefecto)
        {
            string v;
            return Valores.TryGetValue(clave, out v) ? v : porDefecto;
        }

        public void Escribir(string clave, string valor)
        {
            if (clave == FallarEn)
            {
                if (AlFallar != null) AlFallar();
                throw new System.IO.IOException("el fichero está en uso (prueba)");
            }
            Valores[clave] = valor;
            Escrituras++;
        }
    }

    internal sealed class ServidorFalso : IServidorEmbebido
    {
        public readonly List<string> Llamadas = new List<string>();
        /// <summary>Si no es null, Arrancar lanza SocketException con este código (y no arranca).</summary>
        public SocketError? Fallo;
        public int Puerto;
        public string VersionJuego, VersionMod, Nombre;
        private bool enMarcha;

        public bool EnMarcha { get { return enMarcha; } set { enMarcha = value; } }

        public void Arrancar(int puerto, string versionJuego, string versionMod, string nombreAnfitrion)
        {
            Llamadas.Add("Arrancar " + puerto);
            if (Fallo.HasValue) throw new SocketException((int)Fallo.Value);
            enMarcha = true;
            Puerto = puerto;
            VersionJuego = versionJuego;
            VersionMod = versionMod;
            Nombre = nombreAnfitrion;
        }

        public void Detener()
        {
            Llamadas.Add("Detener");
            enMarcha = false;
        }

        public void CambiarNombre(string nombreAnfitrion)
        {
            Llamadas.Add("Nombre " + nombreAnfitrion);
            Nombre = nombreAnfitrion;
        }

        /// <summary>Lo que devuelve Estado() con el servidor en marcha (la prueba rellena rechazos y consultas).</summary>
        public EstadoServidor EstadoFalso = new EstadoServidor();
        public List<string> LocalesDeConfianza;
        public List<string> Permitidas;

        public EstadoServidor Estado()
        {
            return enMarcha ? EstadoFalso : null;
        }

        /// <summary>Cuántas veces se fijaron las locales de confianza (no van a Llamadas: esa lista cuenta arranques y paradas).</summary>
        public int VecesLocales;

        public void FijarLocalesDeConfianza(IList<string> ips)
        {
            LocalesDeConfianza = new List<string>(ips);
            VecesLocales++;
        }

        public void FijarPermitidas(IList<string> ips)
        {
            Permitidas = new List<string>(ips);
        }
    }

    internal sealed class Pedido
    {
        public int Id;
        public string Ip;
        public int Puerto;
        public string Nombre;
    }

    internal sealed class ConsultorFalso : IConsultor
    {
        public readonly List<Pedido> Pedidos = new List<Pedido>();

        public void Pedir(int id, string ip, int puerto, string nombre)
        {
            Pedido p = new Pedido();
            p.Id = id;
            p.Ip = ip;
            p.Puerto = puerto;
            p.Nombre = nombre;
            Pedidos.Add(p);
        }

        public Pedido Ultimo { get { return Pedidos.Count == 0 ? null : Pedidos[Pedidos.Count - 1]; } }
    }

    internal sealed class RedFalsa : IRedLocal
    {
        public List<InterfazLocal> Lista = new List<InterfazLocal>();
        public int Lecturas;

        public List<InterfazLocal> Interfaces()
        {
            Lecturas++;
            return new List<InterfazLocal>(Lista);
        }
    }

    internal sealed class PortapapelesFalso : IPortapapeles
    {
        public string Texto;

        public bool Copiar(string texto)
        {
            Texto = texto;
            return true;
        }
    }

    internal sealed class JuegoFalso : IJuegoLan
    {
        public InstantaneaJuego Foto = new InstantaneaJuego();
        /// <summary>Aviso de error que el juego «mostrará» en la próxima lectura (se consume, como en el juego).</summary>
        public string ErrorPendiente;
        public string Version = "Escapists2_Desktop_Crossplay_Final_1.0.666175";
        public string Steam = "Nombre De Steam";
        public bool UnirseDevuelve = true;
        public readonly List<string> Ordenes = new List<string>();
        public bool LanActivo;
        public string LanDestino, LanNombre, LanId;
        public int Lecturas;
        public readonly Dictionary<int, string> Modos = new Dictionary<int, string>();
        public readonly Dictionary<string, string> Prisiones = new Dictionary<string, string>();

        public JuegoFalso()
        {
            Foto.Modo = ModeloLan.ModoMenu;
            Foto.TipoPartida = ModeloLan.TipoCooperativa;
            Modos[13] = "SHOW_FRONTEND";
            Modos[14] = "START_LEVEL_LOAD";
            Modos[38] = "WAIT_FOR_PLAYERS";
            Modos[40] = "IN_LEVEL";
            Prisiones["Text.Prison.CentrePerks"] = "Centre Perks";
        }

        public InstantaneaJuego Leer()
        {
            Lecturas++;
            InstantaneaJuego f = new InstantaneaJuego();
            f.Modo = Foto.Modo;
            f.Conectado = Foto.Conectado;
            f.EnSala = Foto.EnSala;
            f.Sala = Foto.Sala;
            f.SoyMaestro = Foto.SoyMaestro;
            f.Jugando = Foto.Jugando;
            f.Prision = Foto.Prision;
            f.Jugadores = new List<JugadorJuego>(Foto.Jugadores);
            f.TipoPartida = Foto.TipoPartida;
            f.UltimoError = ErrorPendiente;
            ErrorPendiente = null;
            return f;
        }

        public string VersionJuego() { return Version; }

        public string NombreSteam() { return Steam; }

        public string NombreModo(int modo)
        {
            string s;
            return Modos.TryGetValue(modo, out s) ? s : null;
        }

        /// <summary>Cada clave que el modelo pidió traducir (F9: lo que llega a Localization.Get en el juego real).</summary>
        public readonly List<string> Traducidas = new List<string>();

        public string TraducirPrision(string clave)
        {
            Traducidas.Add(clave);
            string s;
            return clave != null && Prisiones.TryGetValue(clave, out s) ? s : null;
        }

        public void ActivarLan(string ip, int puerto, string nombre, string id)
        {
            Ordenes.Add("ActivarLan " + ip + ":" + puerto);
            LanActivo = true;
            LanDestino = ip + ":" + puerto;
            LanNombre = nombre;
            LanId = id;
        }

        public void CambiarIdentidad(string nombre, string id)
        {
            Ordenes.Add("CambiarIdentidad " + nombre);
            LanNombre = nombre;
            LanId = id;
        }

        public void DesactivarLan()
        {
            Ordenes.Add("DesactivarLan");
            LanActivo = false;
        }

        public bool Unirse(string sala)
        {
            Ordenes.Add("Unirse " + sala);
            return UnirseDevuelve;
        }

        /// <summary>Lo que contesta SalirDeLaPartida: false = «está cargando, pídelo luego» (como JuegoReal en plena carga).</summary>
        public bool SalirDevuelve = true;

        public bool SalirDeLaPartida()
        {
            Ordenes.Add("Salir");
            return SalirDevuelve;
        }

        public void VolverALocal()
        {
            Ordenes.Add("VolverALocal");
        }

        public bool PasarAEnLineaDevuelve = true;

        public bool PasarAEnLinea()
        {
            Ordenes.Add("PasarAEnLinea");
            return PasarAEnLineaDevuelve;
        }

        public void CancelarSubida()
        {
            Ordenes.Add("CancelarSubida");
        }

        /// <summary>Avisos pendientes que el modelo mandó olvidar (no va a Ordenes: no es una orden al juego).</summary>
        public int AvisosDescartados;

        public void DescartarAviso()
        {
            AvisosDescartados++;
            ErrorPendiente = null;
        }

        public int Cuenta(string prefijo)
        {
            int n = 0;
            foreach (string o in Ordenes) if (o.StartsWith(prefijo)) n++;
            return n;
        }

        /// <summary>Pone al juego dentro de una sala con estos jugadores (el primero es el local).</summary>
        public void EnSala(string sala, string modo, params JugadorJuego[] js)
        {
            Foto.EnSala = true;
            Foto.Conectado = true;
            Foto.Sala = sala;
            Foto.Modo = modo;
            Foto.Jugadores = new List<JugadorJuego>(js);
        }

        /// <summary>Sigue en el mismo modo (p. ej. en su prisión) pero sin sala ni conexión: como tras PAUSA → MODO → LOCAL.</summary>
        public void SinRed()
        {
            Foto.EnSala = false;
            Foto.Conectado = false;
            Foto.Sala = null;
            Foto.Jugadores = new List<JugadorJuego>();
        }

        public void AlMenu()
        {
            Foto.EnSala = false;
            Foto.Conectado = false;
            Foto.Sala = null;
            Foto.Modo = ModeloLan.ModoMenu;
            Foto.Jugadores = new List<JugadorJuego>();
        }
    }
}
