// El plugin de BepInEx: arma el modelo con sus piezas reales, pone los parches (inertes con el modo LAN apagado),
// mueve el modelo cada fotograma, vacía las colas de los otros hilos, pone la interfaz (Interfaz\) y el panel de
// depuración (PanelProvisional: apagado; F9).
using System;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Logging;
using EscapistsLAN.Logica;
using HarmonyLib;
using ServidorLan;
using UnityEngine;

namespace EscapistsLAN.Juego
{
    [BepInPlugin(Guid, "EscapistsLAN", VersionMod.Texto)]
    public sealed class PluginLan : BaseUnityPlugin
    {
        public const string Guid = "escapistslan";

        public static PluginLan Instancia;
        public static ManualLogSource Registro;

        public ModeloLan Modelo;
        public ConfiguracionLan Configuracion;
        public ServidorReal Servidor;
        public ConsultorReal Consultor;
        public RedLocalReal Red;
        public JuegoReal JuegoAdaptador;
        public PanelProvisional Panel;
        public Interfaz.InterfazLan Interfaz;
        public Interfaz.PausaLan Pausa;
        private readonly ColaSegura<string> ultimasDelServidor = new ColaSegura<string>(60);
        private float proximoAvisoDeColas;

        private void Awake()
        {
            Instancia = this;
            Registro = Logger;
            DontDestroyOnLoad(gameObject);
            Configuracion = new ConfiguracionLan(new AlmacenBepInEx(base.Config), Azar);
            Servidor = new ServidorReal(delegate { return Configuracion.RegistroDetallado; });
            Consultor = new ConsultorReal();
            Red = new RedLocalReal();
            JuegoAdaptador = new JuegoReal();
            Modelo = new ModeloLan(Configuracion, Servidor, Consultor, Red, JuegoAdaptador, new PortapapelesUnity(), VersionMod.Texto);
            Panel = new PanelProvisional(this);
            Interfaz = gameObject.AddComponent<Interfaz.InterfazLan>();
            Interfaz.Modelo = Modelo;
            Interfaz.Registro = Logger;
            Pausa = gameObject.AddComponent<Interfaz.PausaLan>();
            Pausa.Modelo = Modelo;
            Pausa.Registro = Logger;
            // LOCAL en el selector de MODO de la pausa con la partida LAN encendida = cerrarla (con su pregunta si hay gente).
            EstadoLan.CerrarLanDesdeLaPausa = delegate
            {
                VistaLan v = Modelo.Vista;
                if (v.Rol != RolLan.Anfitrion || v.Anfitrion != EstadoAnfitrion.Encendida) return false;
                Modelo.CerrarPartida(false);
                return true;
            };
            // El segundo Esc de una doble pulsación sobre un diálogo LAN no cierra ni abre la pausa del juego. Se llama en
            // cada fotograma de la prisión también con el modo LAN apagado (Parches, Pre_PausaSinSegundoEsc): sin lanzar.
            EstadoLan.EscRecienUsado = delegate { return Interfaz != null && Interfaz.EscRecienUsado(); };
            Harmony harmony = new Harmony(Guid);
            try
            {
                Parches.Poner(harmony);
            }
            catch (Exception e)
            {
                Logger.LogError("No se pudieron poner los parches: " + e);
            }
            try
            {
                EscapistsLAN.Interfaz.RatonLan.Poner(harmony, Interfaz, Pausa);
            }
            catch (Exception e)
            {
                Logger.LogWarning("Interfaz LAN: no se pudo corregir el primer clic del ratón: " + e.Message);
            }
            Logger.LogInfo("EscapistsLAN " + VersionMod.Texto + " cargado: modo LAN APAGADO (ficha «JUGAR POR LAN» en el menú; F9 panel de depuración). Parches: "
                           + Parches.Puestos.Count + " puestos, " + Parches.Fallidos.Count + " fallidos.");
            foreach (string f in Parches.Fallidos) Logger.LogWarning("Parche fallido: " + f);
        }

        /// <summary>8 bytes al azar de verdad para el identificador de red (una vez por instalación).</summary>
        private static byte[] Azar()
        {
            byte[] b = new byte[8];
            new RNGCryptoServiceProvider().GetBytes(b); // en .NET 2.0 no es IDisposable
            return b;
        }

        private void Update()
        {
            foreach (string l in Servidor.Registro.SacarTodo())
            {
                Logger.LogInfo(l);
                ultimasDelServidor.Poner(l);
            }
            foreach (ConsultorReal.Resultado r in Consultor.Resultados.SacarTodo())
            {
                // Cada resultado en su try: una excepción no se lleva los demás ni el resto del fotograma (segunda revisión, P6).
                try
                {
                    RespuestaConsulta x = r.Respuesta;
                    Logger.LogInfo("consulta " + r.Id + " a " + x.Direccion + ":" + x.Puerto + " → " + x.Resultado + " en " + x.Milisegundos + " ms (" + x.Detalle + ")");
                    Modelo.RecibirConsulta(r.Id, x);
                }
                catch (Exception e)
                {
                    Logger.LogError("ModeloLan.RecibirConsulta: " + e);
                }
            }
            if (Time.realtimeSinceStartup > proximoAvisoDeColas && Servidor.Registro.Descartados > 0)
            {
                proximoAvisoDeColas = Time.realtimeSinceStartup + 60;
                Logger.LogWarning("registro del servidor: " + Servidor.Registro.Descartados + " líneas descartadas (cola llena)");
            }
            try
            {
                Modelo.Actualizar(Time.realtimeSinceStartup);
            }
            catch (Exception e)
            {
                Logger.LogError("ModeloLan.Actualizar: " + e);
            }
            Panel.Teclas();
        }

        private void OnGUI()
        {
            Panel.Dibujar();
        }

        public string[] UltimasDelServidor()
        {
            return ultimasDelServidor.Copia();
        }

        private void OnApplicationQuit()
        {
            Salir("al cerrar el juego");
        }

        private void OnDestroy()
        {
            Salir("al destruir el plugin");
        }

        private bool salido;

        private void Salir(string cuando)
        {
            if (salido) return;
            salido = true;
            try
            {
                Modelo.AlSalirDelJuego();
                Logger.LogInfo("EscapistsLAN: servidor parado y modo LAN apagado " + cuando);
            }
            catch (Exception e)
            {
                Logger.LogError("al salir: " + e);
            }
        }
    }
}
