// La versión de consola del instalador: lee las órdenes, pide confirmación cuando hay que buscar el juego sola y llama a Motor.
// Ejecutar recibe la entrada, la salida y el entorno para que las pruebas lo lancen sin consola real ni Steam.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EscapistsLAN.Instalador
{
    public static class Consola
    {
        public static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
            }
            catch (Exception)
            {
                // Sin consola asociada: se sigue con la codificación que haya.
            }
            Entorno entorno;
            try
            {
                entorno = Entorno.Real();
            }
            catch (Exception ex)
            {
                Console.Out.WriteLine(Textos.ErrorInesperado(ex));
                if (args.Length == 0 && Guia.AbiertoConDobleClic()) EsperarParaCerrar();
                return 2;
            }
            // Con doble clic no hay órdenes y la ventana se cerraría al instante: menú en vez de ayuda.
            if (args.Length == 0 && Guia.AbiertoConDobleClic())
            {
                try
                {
                    Console.Title = "Escapists 2 LAN";
                    return Guia.Ejecutar(Console.In, Console.Out, entorno, null);
                }
                catch (Exception ex)
                {
                    Console.Out.WriteLine(Textos.ErrorInesperado(ex));
                    EsperarParaCerrar();
                    return 2;
                }
            }
            return Ejecutar(args, Console.In, Console.Out, entorno);
        }

        private static void EsperarParaCerrar()
        {
            Console.Out.WriteLine();
            Console.Out.Write(Textos.GuiaIntroParaCerrar);
            Console.In.ReadLine();
        }

        /// <summary>Devuelve el código de salida: 0 hecho, 1 no se hizo nada (rechazado o cancelado), 2 falló y se deshizo.</summary>
        public static int Ejecutar(string[] args, TextReader entrada, TextWriter salida, Entorno entorno)
        {
            try
            {
                return EjecutarInterno(args, entrada, salida, entorno);
            }
            catch (Exception ex)
            {
                salida.WriteLine(Textos.ErrorInesperado(ex));
                return 2;
            }
        }

        private static int EjecutarInterno(string[] args, TextReader entrada, TextWriter salida, Entorno entorno)
        {
            // El paso de administrador (lanzado por este mismo exe con el aviso de Windows): no lee ni escribe en la consola.
            if (args.Length > 0 && args[0] == OrdenElevada.Orden) return OrdenElevada.Ejecutar(args, entorno);
            if (args.Length == 0)
            {
                salida.WriteLine(Textos.Ayuda());
                return 1;
            }
            string orden = args[0].ToLowerInvariant();
            if (orden == "ayuda" || orden == "--ayuda" || orden == "--help" || orden == "-h" || orden == "-?" || orden == "/?")
            {
                salida.WriteLine(Textos.Ayuda());
                return 0;
            }
            if (orden == "licencias")
            {
                salida.WriteLine(PaqueteIncrustado.Licencias());
                return 0;
            }
            if (orden == "menu")
            {
                // El menú del doble clic, pedido a mano; con --carpeta para probarlo sobre una carpeta concreta.
                if (args.Length == 1) return Guia.Ejecutar(entrada, salida, entorno, null);
                if (args.Length == 3 && args[1] == "--carpeta") return Guia.Ejecutar(entrada, salida, entorno, Path.GetFullPath(args[2]).TrimEnd('\\'));
                salida.WriteLine(Textos.OpcionDesconocida(args[1]));
                return 1;
            }
            if (orden != "comprobar" && orden != "instalar" && orden != "quitar" && orden != "cortafuegos")
            {
                salida.WriteLine(Textos.OrdenDesconocida(args[0]));
                return 1;
            }

            string carpetaArg = null;
            bool borrarAjustes = false, conCortafuegos = false, sinCortafuegos = false, quitarRegla = false;
            for (int i = 1; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--carpeta")
                {
                    if (i + 1 >= args.Length)
                    {
                        salida.WriteLine(Textos.FaltaLaRuta);
                        return 1;
                    }
                    carpetaArg = args[++i];
                }
                else if (a.StartsWith("--carpeta=", StringComparison.Ordinal))
                {
                    carpetaArg = a.Substring("--carpeta=".Length);
                }
                else if (a == "--borrar-ajustes" && orden == "quitar")
                {
                    borrarAjustes = true;
                }
                else if (a == "--cortafuegos" && orden == "instalar")
                {
                    conCortafuegos = true;
                }
                else if (a == "--sin-cortafuegos" && orden == "instalar")
                {
                    sinCortafuegos = true;
                }
                else if (a == "--quitar" && orden == "cortafuegos")
                {
                    quitarRegla = true;
                }
                else
                {
                    salida.WriteLine(Textos.OpcionDesconocida(a));
                    return 1;
                }
            }
            if (conCortafuegos && sinCortafuegos)
            {
                salida.WriteLine(Textos.OpcionesIncompatibles("--cortafuegos", "--sin-cortafuegos"));
                return 1;
            }
            MotorCortafuegos cortafuegos = new MotorCortafuegos(entorno);
            if (orden == "cortafuegos" && !cortafuegos.Disponible)
            {
                salida.WriteLine(Textos.CortafuegosNoDisponible);
                return 1;
            }

            string carpeta;
            bool pedirConfirmacion = false;
            if (carpetaArg != null)
            {
                try
                {
                    carpeta = Path.GetFullPath(carpetaArg.Trim().Trim('"')).TrimEnd('\\');
                }
                catch (Exception)
                {
                    salida.WriteLine(Textos.CarpetaMala(carpetaArg));
                    return 1;
                }
            }
            else
            {
                List<string> halladas = new BuscadorJuego(entorno.Steam).Buscar();
                if (halladas.Count == 0)
                {
                    salida.WriteLine(Textos.JuegoNoEncontrado);
                    return 1;
                }
                if (halladas.Count > 1 && orden != "comprobar")
                {
                    salida.WriteLine(Textos.VariasCarpetas(halladas));
                    return 1;
                }
                carpeta = halladas[0];
                pedirConfirmacion = orden != "comprobar";
            }

            if (pedirConfirmacion)
            {
                string pregunta;
                if (orden == "instalar") pregunta = Textos.PreguntaInstalar(carpeta);
                else if (orden == "quitar") pregunta = Textos.PreguntaQuitar(carpeta);
                else pregunta = quitarRegla ? Textos.PreguntaCerrarCortafuegos(carpeta) : Textos.PreguntaAbrirCortafuegos(carpeta);
                if (!Preguntar(pregunta, entrada, salida))
                {
                    salida.WriteLine(Textos.NoSeCambioNada);
                    return 1;
                }
            }
            // La ruta tal como la dio el jugador, para repetírsela en las órdenes que le sugerimos (null si se buscó en Steam).
            string carpetaDada = carpetaArg != null ? carpeta : null;

            if (orden == "cortafuegos") return OrdenCortafuegos(carpeta, carpetaDada, quitarRegla, entrada, salida, cortafuegos);

            Motor motor = new Motor(entorno);
            Resultado r;
            RegistroInstalacion antesDeQuitar = null;
            if (orden == "comprobar") r = motor.Comprobar(carpeta);
            else if (orden == "instalar") r = motor.Instalar(carpeta);
            else
            {
                if (BuscadorJuego.EsCarpetaDelJuego(carpeta)) antesDeQuitar = RegistroInstalacion.Cargar(carpeta);
                r = motor.Quitar(carpeta, borrarAjustes);
            }
            foreach (string linea in r.Lineas) salida.WriteLine(linea);

            // El cortafuegos va después y no cambia el código de salida: la orden principal ya terminó.
            if (r.Codigo == 0 && cortafuegos.Disponible)
            {
                if (orden == "comprobar")
                {
                    foreach (string linea in Textos.LineasCortafuegos(cortafuegos.Analizar(carpeta), carpetaDada)) salida.WriteLine(linea);
                }
                else if (orden == "instalar" && !sinCortafuegos)
                {
                    OfrecerCortafuegos(carpeta, carpetaDada, conCortafuegos, entrada, salida, cortafuegos);
                }
                else if (orden == "quitar")
                {
                    CortafuegosTrasQuitar(carpeta, carpetaDada, antesDeQuitar, salida, cortafuegos);
                }
            }
            return r.Codigo;
        }

        /// <summary>Antes del aviso de Windows, se dice que va a salir; no si la ruta no la aceptaría el paso elevado (ni se lanzará).</summary>
        private static void AvisarDelPermiso(string carpeta, TextWriter salida)
        {
            if (OrdenElevada.RutaDeExeValida(MotorCortafuegos.ExeDe(carpeta))) salida.WriteLine(Textos.AvisoPermiso);
        }

        /// <summary>Pregunta de sí o no: solo «s» (sin importar espacios ni mayúsculas) es sí; la entrada cerrada es no.</summary>
        internal static bool Preguntar(string pregunta, TextReader entrada, TextWriter salida)
        {
            salida.Write(pregunta);
            salida.Flush();
            string respuesta = entrada.ReadLine();
            salida.WriteLine();
            return respuesta != null && respuesta.Trim().ToLowerInvariant() == "s";
        }

        /// <summary>Al final de «instalar»: si al juego le falta nuestra regla o hay reglas que lo bloquean, se ofrece arreglarlo.
        /// Por defecto no. Con --cortafuegos la primera pregunta se da por contestada; quitar bloqueos siempre se pregunta aparte.</summary>
        private static void OfrecerCortafuegos(string carpeta, string carpetaDada, bool siSinPreguntar, TextReader entrada, TextWriter salida, MotorCortafuegos mc)
        {
            EstadoCortafuegos e = mc.Analizar(carpeta);
            if (e.Error != null)
            {
                salida.WriteLine(Textos.CortafuegosIlegible(e.Error));
                return;
            }
            // Ya pasa (por la nuestra o por otras sin bloqueos): ni pregunta ni eleva, salvo que se pidiera --cortafuegos.
            if (!e.HayQueOfrecer && !(siSinPreguntar && e.HaceFaltaRegla))
            {
                salida.WriteLine(e.NuestraBien == null && e.AbiertoPorOtras ? Textos.YaPasaPorOtra(e) : Textos.CortafuegosYaAbierto);
                return;
            }
            if (e.Bloqueos.Count > 0) salida.WriteLine(Textos.HayBloqueos(e, null));
            bool ponerRegla = e.HaceFaltaRegla;
            // Con un bloqueo nunca «ya dejan entrar… no hace falta más» (L2): lo que estorba es el bloqueo.
            if (ponerRegla && e.OtrasQuePermiten.Count > 0 && !e.AbiertoPorOtras && e.Bloqueos.Count == 0) salida.WriteLine(Textos.OtrasPermiten(e));
            if (ponerRegla && !siSinPreguntar && !Preguntar(Textos.PreguntaCortafuegos, entrada, salida))
            {
                ponerRegla = false;
                if (e.Bloqueos.Count == 0)
                {
                    salida.WriteLine(Textos.CortafuegosNoTocado(carpetaDada));
                    return;
                }
                // Dijo que no a abrir, pero hay bloqueos: se le ofrece igual quitarlos, con su pregunta aparte (L2).
            }
            bool quitarBloqueos = e.Bloqueos.Count > 0 && Preguntar(Textos.PreguntaQuitarBloqueos(e.Bloqueos.Count), entrada, salida);
            if (!ponerRegla && !quitarBloqueos)
            {
                salida.WriteLine(Textos.CortafuegosNoTocado(carpetaDada));
                return;
            }
            AvisarDelPermiso(carpeta, salida);
            foreach (string linea in mc.Abrir(carpeta, ponerRegla, quitarBloqueos, true, carpetaDada).Lineas) salida.WriteLine(linea);
        }

        /// <summary>Tras «quitar»: la regla que puso este instalador se quita (con el aviso de Windows); si no da permiso, la
        /// desinstalación ya terminó y se dice cómo quitarla. Una regla nuestra que no apuntó esta instalación solo se avisa.</summary>
        internal static void CortafuegosTrasQuitar(string carpeta, string carpetaDada, RegistroInstalacion antes, TextWriter salida, MotorCortafuegos mc)
        {
            bool eraNuestra = antes != null && antes.CortafuegosRegla;
            EstadoCortafuegos e = mc.Analizar(carpeta);
            if (e.Error != null)
            {
                if (eraNuestra)
                {
                    salida.WriteLine(Textos.CortafuegosIlegible(e.Error));
                    salida.WriteLine(Textos.ReglaSigue(false, carpetaDada));
                }
            }
            else if (e.Nuestras.Count > 0 && eraNuestra)
            {
                AvisarDelPermiso(carpeta, salida);
                foreach (string linea in mc.QuitarRegla(carpeta, true, carpetaDada).Lineas) salida.WriteLine(linea);
            }
            else if (e.Nuestras.Count > 0)
            {
                salida.WriteLine(Textos.ReglaConNuestroNombreSinApuntar(carpetaDada));
            }
            if (antes != null && antes.BloqueosQuitados.Count > 0) salida.WriteLine(Textos.BloqueosNoSeRecrean(antes.BloqueosQuitados));
        }

        /// <summary>La orden «cortafuegos» (con --quitar, la contraria). Abrir necesita el mod instalado por este instalador:
        /// así lo que se hace queda apuntado en instalacion.json y «quitar» lo deshace.</summary>
        internal static int OrdenCortafuegos(string carpeta, string carpetaDada, bool quitarRegla, TextReader entrada, TextWriter salida, MotorCortafuegos mc)
        {
            if (!BuscadorJuego.EsCarpetaDelJuego(carpeta))
            {
                salida.WriteLine(Textos.NoEsElJuego(carpeta));
                return 1;
            }
            Resultado r;
            if (quitarRegla)
            {
                EstadoCortafuegos e = mc.Analizar(carpeta);
                if (e.Error == null && e.Nuestras.Count > 0) AvisarDelPermiso(carpeta, salida);
                r = mc.QuitarRegla(carpeta, false, carpetaDada);
            }
            else
            {
                if (RegistroInstalacion.Cargar(carpeta) == null)
                {
                    salida.WriteLine(Textos.ModNoInstaladoParaCortafuegos);
                    return 1;
                }
                EstadoCortafuegos e = mc.Analizar(carpeta);
                if (e.Error != null)
                {
                    salida.WriteLine(Textos.CortafuegosIlegible(e.Error));
                    return 1;
                }
                if (!e.HayQueOfrecer)
                {
                    salida.WriteLine(e.NuestraBien == null && e.AbiertoPorOtras ? Textos.YaPasaPorOtra(e) : Textos.CortafuegosYaAbierto);
                    return 0;
                }
                if (e.Bloqueos.Count > 0) salida.WriteLine(Textos.HayBloqueos(e, null));
                if (e.HaceFaltaRegla && e.OtrasQuePermiten.Count > 0 && e.Bloqueos.Count == 0) salida.WriteLine(Textos.OtrasPermiten(e));
                bool quitarBloqueos = e.Bloqueos.Count > 0 && Preguntar(Textos.PreguntaQuitarBloqueos(e.Bloqueos.Count), entrada, salida);
                if (!e.HaceFaltaRegla && !quitarBloqueos)
                {
                    salida.WriteLine(Textos.NoSeCambioNada);
                    return 1;
                }
                AvisarDelPermiso(carpeta, salida);
                r = mc.Abrir(carpeta, e.HaceFaltaRegla, quitarBloqueos, false, carpetaDada);
            }
            foreach (string linea in r.Lineas) salida.WriteLine(linea);
            return r.Codigo;
        }
    }
}
