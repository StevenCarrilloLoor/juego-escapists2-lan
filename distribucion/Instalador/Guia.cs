// El instalador cuando se abre con doble clic: enseña en qué estado está el mod y un menú corto con números. No escribe órdenes
// quien no sabe de consolas. Usa el mismo Motor y las mismas preguntas del cortafuegos que las órdenes; aquí solo se elige.
// Ejecutar recibe la entrada, la salida y el entorno para que las pruebas lo recorran sin consola real ni Steam.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace EscapistsLAN.Instalador
{
    public static class Guia
    {
        private const int Ancho = 96;

        /// <summary>true si la consola es solo nuestra: se abrió con doble clic y se cerrará al terminar.</summary>
        public static bool AbiertoConDobleClic()
        {
            try
            {
                // Con la entrada redirigida la lanzó un guion: no hay nadie para contestar un menú.
                return !Console.IsInputRedirected && GetConsoleProcessList(new uint[2], 2) == 1;
            }
            catch (Exception)
            {
                return false;
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint GetConsoleProcessList(uint[] procesos, uint cuantos);

        /// <summary>El menú, hasta que la persona elige salir o se cierra la entrada. «carpeta» puede ser null: se busca en Steam.</summary>
        public static int Ejecutar(TextReader entrada, TextWriter salida, Entorno entorno, string carpeta)
        {
            Textos.EnGuia = true;
            try
            {
                return Menu(entrada, new EscritorAncho(salida, Ancho), entorno, carpeta);
            }
            finally
            {
                Textos.EnGuia = false;
            }
        }

        private delegate void Paso();

        private sealed class Opcion
        {
            public string Texto;
            public Paso Hacer;
        }

        private static int Menu(TextReader entrada, TextWriter salida, Entorno entorno, string carpeta)
        {
            Motor motor = new Motor(entorno);
            MotorCortafuegos cortafuegos = new MotorCortafuegos(entorno);
            salida.WriteLine(Textos.GuiaTitulo(entorno.Paquete.VersionMod));
            salida.WriteLine(Textos.GuiaQueEs);
            salida.WriteLine();
            if (carpeta == null)
            {
                List<string> halladas = new BuscadorJuego(entorno.Steam).Buscar();
                if (halladas.Count == 1) carpeta = halladas[0];
                else carpeta = PedirCarpeta(entrada, salida, halladas, Textos.GuiaNoEncontrado);
                if (carpeta == null) return 1;
            }

            while (true)
            {
                Diagnostico d;
                try
                {
                    d = motor.Analizar(carpeta);
                }
                catch (Exception ex)
                {
                    salida.WriteLine(Textos.GuiaSinLeer(carpeta, ex));
                    carpeta = PedirCarpeta(entrada, salida, new List<string>(), Textos.GuiaPideCarpeta);
                    if (carpeta == null) return 1;
                    continue;
                }
                if (!d.EsElJuego)
                {
                    salida.WriteLine(Textos.NoEsElJuego(carpeta));
                    carpeta = PedirCarpeta(entrada, salida, new List<string>(), Textos.GuiaPideCarpeta);
                    if (carpeta == null) return 1;
                    continue;
                }

                salida.WriteLine(Textos.JuegoEn(carpeta));
                salida.WriteLine(Textos.GuiaEstado(d, entorno.Paquete.VersionMod));
                salida.WriteLine();

                bool salir = false;
                string otra = null;
                string donde = carpeta;
                List<Opcion> opciones = new List<Opcion>();
                bool puesto = d.ModInstalado || d.Registro != null;
                if (d.JuegoAbierto)
                {
                    Anadir(opciones, Textos.GuiaYaLoCerre, delegate { });
                }
                else
                {
                    if (d.Accion == Accion.InstalarTodo || d.Accion == Accion.PonerMod)
                        Anadir(opciones, Textos.GuiaBotonInstalar(d, entorno.Paquete.VersionMod), delegate { Instalar(motor, donde, salida); });
                    if (d.Accion == Accion.NadaQueHacer && entorno.AbrirJuego != null)
                        Anadir(opciones, Textos.GuiaJugar, delegate
                        {
                            try
                            {
                                entorno.AbrirJuego();
                                salida.WriteLine(Textos.GuiaAbriendo);
                            }
                            catch (Exception ex)
                            {
                                salida.WriteLine(Textos.GuiaNoAbrio(ex));
                            }
                        });
                    if (cortafuegos.Disponible)
                    {
                        EstadoCortafuegos e = cortafuegos.Analizar(carpeta);
                        if (e.Error == null && d.Accion == Accion.NadaQueHacer && e.HayQueOfrecer)
                            Anadir(opciones, Textos.GuiaPermitirAmigos, delegate { Consola.OrdenCortafuegos(donde, null, false, entrada, salida, cortafuegos); });
                        if (e.Error == null && !puesto && e.Nuestras.Count > 0)
                            Anadir(opciones, Textos.GuiaQuitarPermiso, delegate { Consola.OrdenCortafuegos(donde, null, true, entrada, salida, cortafuegos); });
                    }
                    if (puesto)
                        Anadir(opciones, Textos.GuiaQuitar, delegate { Quitar(motor, cortafuegos, donde, entrada, salida); });
                }
                Anadir(opciones, Textos.GuiaOtraCarpeta, delegate { otra = PedirCarpeta(entrada, salida, new List<string>(), Textos.GuiaPideCarpeta); });
                Anadir(opciones, Textos.GuiaSalir, delegate { salir = true; });

                Opcion elegida = Elegir(opciones, entrada, salida);
                if (elegida == null) return 0;
                salida.WriteLine();
                elegida.Hacer();
                if (salir) return 0;
                if (otra != null) carpeta = otra;
                salida.WriteLine();
            }
        }

        private static void Anadir(List<Opcion> opciones, string texto, Paso hacer)
        {
            Opcion o = new Opcion();
            o.Texto = texto;
            o.Hacer = hacer;
            opciones.Add(o);
        }

        /// <summary>Pinta las opciones numeradas y espera un número válido; null si se cierra la entrada.</summary>
        private static Opcion Elegir(List<Opcion> opciones, TextReader entrada, TextWriter salida)
        {
            for (int i = 0; i < opciones.Count; i++) salida.WriteLine("  " + (i + 1) + ". " + opciones[i].Texto);
            salida.WriteLine();
            while (true)
            {
                salida.Write(Textos.GuiaEscribeNumero);
                salida.Flush();
                string linea = entrada.ReadLine();
                if (linea == null) return null;
                int n;
                if (int.TryParse(linea.Trim().TrimEnd('.'), out n) && n >= 1 && n <= opciones.Count) return opciones[n - 1];
                salida.WriteLine(Textos.GuiaNumeroMalo(opciones.Count));
            }
        }

        /// <summary>Pide la carpeta del juego (arrastrada o pegada) hasta que sea la buena; null si se deja en blanco.</summary>
        private static string PedirCarpeta(TextReader entrada, TextWriter salida, List<string> halladas, string explicacion)
        {
            if (halladas.Count > 1)
            {
                salida.WriteLine(Textos.GuiaVarias);
                List<Opcion> opciones = new List<Opcion>();
                foreach (string h in halladas) Anadir(opciones, h, null);
                Opcion o = Elegir(opciones, entrada, salida);
                return o == null ? null : o.Texto;
            }
            salida.WriteLine(explicacion);
            while (true)
            {
                salida.Write(Textos.GuiaCarpeta);
                salida.Flush();
                string linea = entrada.ReadLine();
                if (linea == null || linea.Trim().Length == 0) return null;
                string ruta;
                try
                {
                    ruta = Path.GetFullPath(linea.Trim().Trim('"')).TrimEnd('\\');
                    // Arrastrar el propio TheEscapists2.exe también vale.
                    if (File.Exists(ruta) && string.Equals(Path.GetFileName(ruta), Constantes.ExeJuego, StringComparison.OrdinalIgnoreCase))
                        ruta = Path.GetDirectoryName(ruta);
                }
                catch (Exception)
                {
                    salida.WriteLine(Textos.CarpetaMala(linea.Trim()));
                    continue;
                }
                if (BuscadorJuego.EsCarpetaDelJuego(ruta)) return ruta;
                salida.WriteLine(Textos.NoEsElJuego(ruta));
            }
        }

        private static void Instalar(Motor motor, string carpeta, TextWriter salida)
        {
            salida.WriteLine(Textos.GuiaInstalando);
            Resultado r = motor.Instalar(carpeta);
            foreach (string linea in r.Lineas) salida.WriteLine(linea);
            if (r.Codigo != 0) return;
            salida.WriteLine();
            salida.WriteLine(Textos.GuiaComoSeJuega);
        }

        private static void Quitar(Motor motor, MotorCortafuegos cortafuegos, string carpeta, TextReader entrada, TextWriter salida)
        {
            if (!Consola.Preguntar(Textos.GuiaPreguntaQuitar, entrada, salida))
            {
                salida.WriteLine(Textos.NoSeCambioNada);
                return;
            }
            bool borrarAjustes = File.Exists(Path.Combine(carpeta, Constantes.RutaAjustes)) && Consola.Preguntar(Textos.GuiaPreguntaAjustes, entrada, salida);
            RegistroInstalacion antes = RegistroInstalacion.Cargar(carpeta);
            Resultado r = motor.Quitar(carpeta, borrarAjustes);
            foreach (string linea in r.Lineas) salida.WriteLine(linea);
            if (r.Codigo == 0 && cortafuegos.Disponible) Consola.CortafuegosTrasQuitar(carpeta, null, antes, salida, cortafuegos);
        }

        /// <summary>Parte las líneas largas por palabras: la consola las corta por la mitad de una palabra.</summary>
        internal sealed class EscritorAncho : TextWriter
        {
            private readonly TextWriter destino;
            private readonly int ancho;

            public EscritorAncho(TextWriter destino, int ancho)
            {
                this.destino = destino;
                this.ancho = ancho;
            }

            public override Encoding Encoding { get { return destino.Encoding; } }
            public override void Flush() { destino.Flush(); }
            public override void Write(char c) { destino.Write(c); }
            public override void Write(string s) { destino.Write(Partir(s, ancho)); }
            public override void WriteLine() { destino.WriteLine(); }
            public override void WriteLine(string s) { destino.WriteLine(Partir(s, ancho)); }

            internal static string Partir(string s, int ancho)
            {
                if (s == null) return "";
                StringBuilder b = new StringBuilder();
                string[] lineas = s.Replace("\r\n", "\n").Split('\n');
                for (int i = 0; i < lineas.Length; i++)
                {
                    if (i > 0) b.Append("\r\n");
                    string l = lineas[i];
                    int sangria = l.Length - l.TrimStart(' ').Length;
                    while (l.Length > ancho)
                    {
                        int corte = l.LastIndexOf(' ', ancho);
                        if (corte <= sangria) break;
                        b.Append(l.Substring(0, corte)).Append("\r\n");
                        l = new string(' ', sangria) + l.Substring(corte + 1);
                    }
                    b.Append(l);
                }
                return b.ToString();
            }
        }
    }
}
