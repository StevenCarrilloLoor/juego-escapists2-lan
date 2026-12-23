// ServidorLan.Consola: el servidor suelto (servidor dedicado y pruebas).
//   ServidorLan.Consola.exe [--puerto 5055] [--puerto-juego 5056] [--escucha 0.0.0.0] [--anunciar IP]
//                           [--tope 4] [--protocolo] [--estado 30] [--segundos N] [--cualquier-direccion]
// Se para con Ctrl+C, con «q» + Intro, o al cumplirse --segundos.
using System;
using System.Globalization;
using System.Net;
using System.Threading;
using ServidorLan;

namespace ServidorLanConsola
{
    internal static class Programa
    {
        private static readonly object CerrojoConsola = new object();
        private static readonly ManualResetEvent Parar = new ManualResetEvent(false);

        private static void Escribir(string s)
        {
            lock (CerrojoConsola)
            {
                Console.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + s);
            }
        }

        private static int Main(string[] args)
        {
            OpcionesServidor o = new OpcionesServidor();
            o.Registro = Escribir;
            int segundosEstado = 30;
            int segundos = 0;
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i];
                    switch (a)
                    {
                        case "--puerto": o.PuertoMaestro = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                        case "--puerto-juego": o.PuertoJuego = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                        case "--escucha": o.DireccionEscucha = IPAddress.Parse(args[++i]); break;
                        case "--anunciar": o.DireccionJuegoAnunciada = args[++i]; break;
                        case "--tope": o.TopeJugadoresPorSala = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                        case "--protocolo": o.RegistroProtocolo = true; break;
                        case "--cualquier-direccion": o.SoloRedesPrivadas = false; break;
                        case "--estado": segundosEstado = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                        case "--segundos": segundos = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                        case "--ayuda":
                        case "-h":
                        case "/?":
                            Ayuda();
                            return 0;
                        default:
                            Console.Error.WriteLine("Opción desconocida: " + a);
                            Ayuda();
                            return 2;
                    }
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("Opciones no válidas: " + e.Message);
                Ayuda();
                return 2;
            }

            Servidor s = new Servidor(o);
            try
            {
                s.Iniciar();
            }
            catch (System.Net.Sockets.SocketException e)
            {
                Console.Error.WriteLine("No se pudo abrir el puerto " + o.PuertoMaestro + " o " + s.PuertoJuego + ": " + e.SocketErrorCode + ". ¿Hay otro servidor en marcha?");
                return 3;
            }

            Console.CancelKeyPress += delegate (object sender, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                Parar.Set();
            };
            Thread lectorTeclado = new Thread(delegate ()
            {
                try
                {
                    string linea;
                    while ((linea = Console.In.ReadLine()) != null)
                    {
                        linea = linea.Trim().ToLowerInvariant();
                        if (linea == "q" || linea == "salir") break;
                        if (linea == "e" || linea == "estado") Estado(s);
                        if (linea == "p") s.RegistroProtocolo = !s.RegistroProtocolo;
                    }
                    // Sin entrada (redirigida y agotada) no se para: solo «q», Ctrl+C o --segundos.
                    if (linea != null) Parar.Set();
                }
                catch (Exception)
                {
                }
            });
            lectorTeclado.IsBackground = true;
            lectorTeclado.Start();

            Escribir("Escribe q + Intro (o Ctrl+C) para parar; e = estado; p = registro de protocolo sí/no.");
            int inicio = Environment.TickCount;
            int ultimoEstado = Environment.TickCount;
            while (!Parar.WaitOne(250, false))
            {
                if (segundos > 0 && Environment.TickCount - inicio >= segundos * 1000) break;
                if (segundosEstado > 0 && Environment.TickCount - ultimoEstado >= segundosEstado * 1000)
                {
                    ultimoEstado = Environment.TickCount;
                    Estado(s);
                }
            }
            Estado(s);
            s.Detener();
            Escribir("Fin.");
            return 0;
        }

        private static void Estado(Servidor s)
        {
            EstadoServidor e = s.ObtenerEstado();
            Escribir(e.ToString());
            for (int i = 0; i < e.Salas.Count; i++) Escribir("  sala " + e.Salas[i]);
        }

        private static void Ayuda()
        {
            Console.WriteLine("ServidorLan.Consola — servidor compatible con Photon LoadBalancing (TCP) para The Escapists 2 en LAN.");
            Console.WriteLine("  --puerto N         puerto del maestro (5055)");
            Console.WriteLine("  --puerto-juego N   puerto del servidor de juego (puerto + 1)");
            Console.WriteLine("  --escucha IP       dirección local donde escuchar (0.0.0.0)");
            Console.WriteLine("  --anunciar IP      IP que se anuncia como servidor de juego (por defecto, la de cada conexión)");
            Console.WriteLine("  --tope N           máximo de jugadores por sala (4; 0 = el MaxPlayers de la sala)");
            Console.WriteLine("  --protocolo        registro de cada mensaje");
            Console.WriteLine("  --cualquier-direccion  aceptar conexiones de internet (por defecto solo este PC, redes privadas y VPN)");
            Console.WriteLine("  --estado S         escribir el estado cada S segundos (30; 0 = nunca)");
            Console.WriteLine("  --segundos N       parar solo tras N segundos (para pruebas)");
        }
    }
}
