// Pruebas N30-N49: las piezas por separado (VDF, buscador de Steam, cfg, PE, registro, diario, procesos) y la consola con
// la entrada y la salida sustituidas (confirmación por teclado).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.CodeDom.Compiler;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using EscapistsLAN.Instalador;
using Microsoft.CSharp;

namespace PruebasInstalador
{
    /// <summary>Una entrada que falla si alguien intenta leerla: demuestra que no se pidió confirmación.</summary>
    internal sealed class EntradaProhibida : TextReader
    {
        public override string ReadLine()
        {
            throw new FalloPrueba("Se intentó leer del teclado donde no hacía falta.");
        }

        public override int Read()
        {
            throw new FalloPrueba("Se intentó leer del teclado donde no hacía falta.");
        }
    }

    internal static class PruebasPartes
    {
        public static void Registrar()
        {
            Programa.Registrar("N30 libraryfolders.vdf en formato nuevo: varias bibliotecas y rutas con barras dobles", N30);
            Programa.Registrar("N31 libraryfolders.vdf en formato antiguo: solo las claves numéricas", N31);
            Programa.Registrar("N32 buscar el juego: registro, bibliotecas, appmanifest e installdir; sin repetir ni inventar", N32);
            Programa.Registrar("N33 ConfigBepInEx: ya está (sin tocar), sin sección, claves que faltan y valores distintos", N33);
            Programa.Registrar("N34 ConfigBepInEx: comentarios no cuentan, finales de línea y BOM se conservan", N34);
            Programa.Registrar("N35 Pe.Maquina: 32 bits, 64 bits y archivos que no son PE", N35);
            Programa.Registrar("N36 registro de instalación: ida y vuelta y rechazo de basura", N36);
            Programa.Registrar("N37 el diario se niega a tocar steam_api.dll, el exe, TheEscapists2_Data y lo de fuera", N37);
            Programa.Registrar("N38 ProcesosReales mira la carpeta del proceso: solo cuenta el de esta carpeta", N38);
            Programa.Registrar("N39 un paquete sin recursos falla con un mensaje claro", N39);
            Programa.Registrar("N40 la versión del ensamblado coincide con Constantes.VersionInstalador", N40);
            Programa.Registrar("N41 instalar sin --carpeta con la entrada cerrada no hace nada y sale con 1", N41);
            Programa.Registrar("N42 quitar sin --carpeta con la entrada cerrada o «n» no hace nada y sale con 1", N42);
            Programa.Registrar("N43 sin --carpeta, responder s instala y quitar (con espacios y mayúscula)", N43);
            Programa.Registrar("N44 con --carpeta no se pide confirmación", N44);
            Programa.Registrar("N45 sin --carpeta y sin juego en Steam: se dice y no se hace nada", N45);
            Programa.Registrar("N46 sin --carpeta con el juego en dos sitios: no se elige por el jugador", N46);
            Programa.Registrar("N47 argumentos raros: orden desconocida, opción desconocida, falta la ruta y ayuda", N47);
            Programa.Registrar("N48 comprobar sin --carpeta busca el juego y no pregunta", N48);
            Programa.Registrar("N49 la ruta de --carpeta puede llevar comillas y barra final", N49);
        }

        // ---- VDF y buscador ----

        private const string VdfNuevo =
            "// libraryfolders.vdf de prueba\r\n\"libraryfolders\"\r\n{\r\n\t\"0\"\r\n\t{\r\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\r\n\t\t\"label\"\t\t\"\"\r\n"
            + "\t\t\"contentid\"\t\t\"123456789\"\r\n\t\t\"apps\"\r\n\t\t{\r\n\t\t\t\"228980\"\t\t\"123\"\r\n\t\t}\r\n\t}\r\n"
            + "\t\"1\"\r\n\t{\r\n\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\r\n\t\t\"label\"\t\t\"Juegos\"\r\n\t\t\"apps\"\r\n\t\t{\r\n\t\t\t\"641990\"\t\t\"1234567\"\r\n\t\t}\r\n\t}\r\n"
            + "\t\"2\"\r\n\t{\r\n\t\t\"path\"\t\t\"E:\\\\Juegos Steam\\\\Biblioteca 3\"\r\n\t}\r\n}\r\n";

        private const string VdfAntiguo =
            "\"LibraryFolders\"\r\n{\r\n\t\"TimeNextStatsReport\"\t\t\"1700000000\"\r\n\t\"ContentStatsID\"\t\t\"-1234567890123456789\"\r\n"
            + "\t\"1\"\t\t\"D:\\\\SteamLibrary\"\r\n\t\"2\"\t\t\"E:\\\\Otra Biblioteca\"\r\n}\r\n";

        private static void N30()
        {
            List<string> r = BuscadorJuego.LeerBibliotecas(VdfNuevo);
            Afirmar.Igual(3, r.Count, "bibliotecas: " + string.Join(" | ", r.ToArray()));
            Afirmar.Igual("C:\\Program Files (x86)\\Steam", r[0], "primera");
            Afirmar.Igual("D:\\SteamLibrary", r[1], "segunda");
            Afirmar.Igual("E:\\Juegos Steam\\Biblioteca 3", r[2], "tercera");
            Afirmar.Igual(0, BuscadorJuego.LeerBibliotecas("").Count, "texto vacío");
            Afirmar.Igual(0, BuscadorJuego.LeerBibliotecas("esto no es un vdf { } \"").Count, "basura");
        }

        private static void N31()
        {
            List<string> r = BuscadorJuego.LeerBibliotecas(VdfAntiguo);
            Afirmar.Igual(2, r.Count, "bibliotecas: " + string.Join(" | ", r.ToArray()));
            Afirmar.Igual("D:\\SteamLibrary", r[0], "primera");
            Afirmar.Igual("E:\\Otra Biblioteca", r[1], "segunda");
        }

        private static string Barras(string ruta)
        {
            return ruta.Replace("\\", "\\\\");
        }

        private static void N32()
        {
            string steam = Mundo.CarpetaNueva("steam");
            string lib2 = Mundo.CarpetaNueva("biblioteca2");
            string juego = Path.Combine(lib2, "steamapps\\common\\The Escapists 2");
            Mundo.Poner(juego, Constantes.ExeJuego, "exe");
            Mundo.Poner(juego, Constantes.EnsamblajeJuego, "asm");
            Mundo.Poner(steam, "steamapps\\libraryfolders.vdf",
                "\"libraryfolders\"\r\n{\r\n\t\"0\"\r\n\t{\r\n\t\t\"path\"\t\t\"" + Barras(steam) + "\"\r\n\t}\r\n\t\"1\"\r\n\t{\r\n\t\t\"path\"\t\t\"" + Barras(lib2) + "\"\r\n\t}\r\n}\r\n");
            Mundo.Poner(lib2, "steamapps\\appmanifest_641990.acf",
                "\"AppState\"\r\n{\r\n\t\"appid\"\t\t\"641990\"\r\n\t\"installdir\"\t\t\"The Escapists 2\"\r\n}\r\n");
            // En la biblioteca principal hay un manifiesto que apunta a una carpeta que no existe: no cuenta.
            Mundo.Poner(steam, "steamapps\\appmanifest_641990.acf",
                "\"AppState\"\r\n{\r\n\t\"appid\"\t\t\"641990\"\r\n\t\"installdir\"\t\t\"Fantasma\"\r\n}\r\n");

            SteamFalso s = new SteamFalso();
            s.Usuario = steam.Replace('\\', '/');   // el registro de Steam guarda la ruta con barras normales
            s.Maquina = steam;
            List<string> r = new BuscadorJuego(s).Buscar();
            Afirmar.Igual(1, r.Count, "carpetas encontradas: " + string.Join(" | ", r.ToArray()));
            Afirmar.Igual(juego, r[0], "carpeta del juego");

            // Solo la clave de la máquina, sin la del usuario.
            SteamFalso solo = new SteamFalso();
            solo.Maquina = steam;
            Afirmar.Igual(juego, new BuscadorJuego(solo).Buscar()[0], "solo con InstallPath");

            // Sin manifiesto del juego en ninguna biblioteca: nada (aunque la carpeta exista con ese nombre).
            File.Delete(Path.Combine(lib2, "steamapps\\appmanifest_641990.acf"));
            Afirmar.Igual(0, new BuscadorJuego(s).Buscar().Count, "sin manifiesto");

            // Sin Steam en el registro: nada.
            Afirmar.Igual(0, new BuscadorJuego(new SteamFalso()).Buscar().Count, "sin Steam");
        }

        // ---- cfg ----

        private static void N33()
        {
            string bien = "[A]\r\nx = 1\r\n\r\n[Preloader.Entrypoint]\r\nAssembly = UnityEngine.dll\r\nType = Application\r\nMethod = .cctor\r\n";
            Afirmar.Cierto(ConfigBepInEx.TieneEntrada(bien), "ya tiene las claves");
            Afirmar.Igual(bien, ConfigBepInEx.Asegurar(bien), "si ya está, no cambia ni un byte");

            // Sin la sección: se añade al final, con los finales de línea del archivo.
            string sin = "[A]\r\nx = 1\r\n";
            string r1 = ConfigBepInEx.Asegurar(sin);
            Afirmar.Igual(sin + "\r\n[Preloader.Entrypoint]\r\nAssembly = UnityEngine.dll\r\nType = Application\r\nMethod = .cctor\r\n", r1, "sección añadida");

            // Con la sección en medio, una clave con otro valor y dos que faltan: se corrige y se añaden dentro de la sección.
            string medio = "[A]\n\n[Preloader.Entrypoint]\n## c\nAssembly = Otra.dll\n\n[Z]\nk = 1\n";
            string r2 = ConfigBepInEx.Asegurar(medio);
            Afirmar.Igual("[A]\n\n[Preloader.Entrypoint]\n## c\nAssembly = UnityEngine.dll\nType = Application\nMethod = .cctor\n\n[Z]\nk = 1\n", r2, "claves dentro de la sección");

            // La sección existe pero vacía y es la última.
            string vacia = "[A]\r\nx = 1\r\n\r\n[Preloader.Entrypoint]\r\n";
            string r3 = ConfigBepInEx.Asegurar(vacia);
            Afirmar.Igual("[A]\r\nx = 1\r\n\r\n[Preloader.Entrypoint]\r\nAssembly = UnityEngine.dll\r\nType = Application\r\nMethod = .cctor\r\n", r3, "sección vacía al final");

            // Las tres claves puestas en OTRA sección no valen.
            string otra = "[Otra]\r\nAssembly = UnityEngine.dll\r\nType = Application\r\nMethod = .cctor\r\n";
            Afirmar.Cierto(!ConfigBepInEx.TieneEntrada(otra), "las claves de otra sección no cuentan");
            Afirmar.Cierto(ConfigBepInEx.TieneEntrada(ConfigBepInEx.Asegurar(otra)), "y se arregla");

            // Archivo vacío.
            Afirmar.Cierto(ConfigBepInEx.TieneEntrada(ConfigBepInEx.Asegurar("")), "cfg vacío");
        }

        private static void N34()
        {
            // Una línea comentada con la clave no cuenta como clave.
            string comentada = "[Preloader.Entrypoint]\r\n# Assembly = UnityEngine.dll\r\n## Type = Application\r\n; Method = .cctor\r\n";
            Afirmar.Cierto(!ConfigBepInEx.TieneEntrada(comentada), "comentarios no cuentan");
            string r = ConfigBepInEx.Asegurar(comentada);
            Afirmar.Cierto(ConfigBepInEx.TieneEntrada(r), "se añade de verdad");
            Afirmar.Contiene("# Assembly = UnityEngine.dll\r\n## Type = Application\r\n; Method = .cctor\r\n", r, "los comentarios se conservan");

            // BOM: se detecta y se vuelve a poner.
            byte[] conBom = new byte[] { 0xEF, 0xBB, 0xBF, (byte)'[', (byte)'A', (byte)']', (byte)'\n' };
            bool bom;
            string t = ConfigBepInEx.Decodificar(conBom, out bom);
            Afirmar.Cierto(bom, "BOM detectado");
            Afirmar.Igual("[A]\n", t, "texto sin la marca");
            byte[] vuelta = ConfigBepInEx.Codificar(t, bom);
            Afirmar.Igual(conBom.Length, vuelta.Length, "mismo tamaño tras volver a codificar");
            for (int i = 0; i < vuelta.Length; i++) Afirmar.Igual(conBom[i], vuelta[i], "byte " + i);
            ConfigBepInEx.Decodificar(new byte[] { (byte)'a' }, out bom);
            Afirmar.Cierto(!bom, "sin BOM");

            // Nuestros valores: el cfg completo los conserva y una versión con otro valor no.
            Afirmar.Cierto(ConfigBepInEx.ConservaNuestrosValores(ConfigBepInEx.TextoNuestro()), "el nuestro conserva los nuestros");
            Afirmar.Cierto(ConfigBepInEx.ConservaNuestrosValores(ConfigBepInEx.TextoNuestro() + "\r\n[Extra]\r\nOtro = 1\r\n"), "con claves añadidas por BepInEx");
            Afirmar.Cierto(!ConfigBepInEx.ConservaNuestrosValores(ConfigBepInEx.TextoNuestro().Replace("Type = Application", "Type = Camera")), "con un valor cambiado no");
            Afirmar.Cierto(!ConfigBepInEx.ConservaNuestrosValores("[Preloader.Entrypoint]\r\nAssembly = UnityEngine.dll\r\n"), "con claves que faltan no");
        }

        // ---- PE ----

        private static void N35()
        {
            string dir = Mundo.CarpetaNueva("pe");
            Mundo.Poner(dir, "x86.dll", Mundo.PeFalso(Pe.Maquina32, "a"));
            Mundo.Poner(dir, "x64.dll", Mundo.PeFalso(Pe.Maquina64, "b"));
            Mundo.Poner(dir, "texto.dll", "esto no es un PE");
            Mundo.Poner(dir, "vacio.dll", new byte[0]);
            byte[] malo = Mundo.PeFalso(Pe.Maquina32, "c");
            malo[0x3C] = 0xFF;
            malo[0x3D] = 0xFF;   // e_lfanew fuera del archivo
            Mundo.Poner(dir, "malo.dll", malo);
            byte[] sinPe = Mundo.PeFalso(Pe.Maquina32, "d");
            sinPe[0x80] = (byte)'X';
            Mundo.Poner(dir, "sinpe.dll", sinPe);
            Afirmar.Igual((int?)Pe.Maquina32, Pe.Maquina(Path.Combine(dir, "x86.dll")), "32 bits");
            Afirmar.Igual((int?)Pe.Maquina64, Pe.Maquina(Path.Combine(dir, "x64.dll")), "64 bits");
            Afirmar.Igual((int?)null, Pe.Maquina(Path.Combine(dir, "texto.dll")), "texto");
            Afirmar.Igual((int?)null, Pe.Maquina(Path.Combine(dir, "vacio.dll")), "vacío");
            Afirmar.Igual((int?)null, Pe.Maquina(Path.Combine(dir, "malo.dll")), "e_lfanew fuera");
            Afirmar.Igual((int?)null, Pe.Maquina(Path.Combine(dir, "sinpe.dll")), "sin firma PE");

            // La de verdad: el winhttp.dll de BepInEx que descargó el laboratorio es de 32 bits (si la descarga está).
            string real = "D:\\EscapistsLaboratorio\\descargas\\bepinex\\winhttp.dll";
            if (File.Exists(real)) Afirmar.Igual((int?)Pe.Maquina32, Pe.Maquina(real), "winhttp.dll real de BepInEx");
        }

        // ---- registro ----

        private static void N36()
        {
            RegistroInstalacion r = new RegistroInstalacion();
            r.Instalador = "0.1.0";
            r.ModVersion = "0.1.0";
            r.FechaUtc = "2026-11-27T18:30:00Z";
            r.BepInExNuestro = true;
            r.BepInExVersion = "5.4.23.6";
            r.CopiasCfg.Add("BepInEx\\config\\BepInEx.cfg.antes-de-escapistslan-20261127-183000");
            r.AnadirCarpeta("BepInEx");
            r.AnadirCarpeta("BepInEx\\core");
            r.Poner("winhttp.dll", "aa", Constantes.RolBepInEx);
            r.Poner("BepInEx\\core\\BepInEx.dll", "bb", Constantes.RolBepInEx);
            r.Poner(Constantes.RutaMod, "cc", Constantes.RolMod);
            string json = r.ATexto();
            Afirmar.Contiene("\"ruta\": \"BepInEx/core/BepInEx.dll\"", json, "en el archivo las rutas llevan barra normal");
            RegistroInstalacion v = RegistroInstalacion.DeTexto(json);
            Afirmar.Cierto(v != null, "se lee lo que se escribe");
            Afirmar.Igual(json, v.ATexto(), "ida y vuelta");
            Afirmar.Cierto(v.BepInExNuestro, "booleano");
            Afirmar.Igual("BepInEx\\core\\BepInEx.dll", v.Archivos[1].Ruta, "las rutas vuelven con barra invertida");
            Afirmar.Igual("BepInEx\\core", v.Carpetas[1], "carpetas");
            Afirmar.Igual(1, v.CopiasCfg.Count, "copias");
            Afirmar.Igual(null, RegistroInstalacion.DeTexto(""), "vacío");
            Afirmar.Igual(null, RegistroInstalacion.DeTexto("[1,2]"), "no es un objeto");
            Afirmar.Igual(null, RegistroInstalacion.DeTexto("{ roto"), "JSON roto");
            Afirmar.Igual(null, RegistroInstalacion.DeTexto("{\"archivos\": [1]}"), "archivos que no son objetos");
            Afirmar.Igual(null, RegistroInstalacion.DeTexto("{\"archivos\": [{\"ruta\": \"x\"}]}"), "entrada sin huella");
            // Un registro vacío pero válido.
            Afirmar.Cierto(RegistroInstalacion.DeTexto("{}") != null, "objeto vacío vale");
        }

        // ---- diario ----

        private static void Lanza<T>(Action accion, string que) where T : Exception
        {
            try
            {
                accion();
            }
            catch (T)
            {
                return;
            }
            throw new FalloPrueba(que + ": debía lanzar " + typeof(T).Name);
        }

        private static void N37()
        {
            string juego = Mundo.JuegoFalso();
            List<string> antes = Mundo.Foto(juego, true);
            Diario d = new Diario(juego);
            byte[] x = new byte[] { 1, 2, 3 };
            string[] prohibidas = new string[]
            {
                "steam_api.dll", "TheEscapists2.exe", "TheEscapists2_Data\\nuevo.txt", "TheEscapists2_Data\\Managed\\Assembly-CSharp.dll",
                "TheEscapists2_Data\\Managed\\UnityEngine.dll", "THEESCAPISTS2_DATA\\resources.assets"
            };
            foreach (string rel in prohibidas)
            {
                string ruta = Path.Combine(juego, rel);
                Lanza<InvalidOperationException>(delegate { d.Escribir(ruta, x, null); }, "escribir " + rel);
                Lanza<InvalidOperationException>(delegate { d.Borrar(ruta); }, "borrar " + rel);
            }
            Lanza<InvalidOperationException>(delegate { d.AsegurarDirectorio(Path.Combine(juego, "TheEscapists2_Data\\Nueva")); }, "crear carpeta en _Data");
            Lanza<InvalidOperationException>(delegate { d.BorrarDirectorioVacio(Path.Combine(juego, "TheEscapists2_Data")); }, "borrar _Data");
            string fuera = Path.Combine(Mundo.Base, "fuera-" + Guid.NewGuid().ToString("N") + ".txt");
            Lanza<InvalidOperationException>(delegate { d.Escribir(fuera, x, null); }, "escribir fuera del juego");
            Lanza<InvalidOperationException>(delegate { d.Escribir(Path.Combine(juego, "..\\fuera2.txt"), x, null); }, "escribir con ..");
            Afirmar.NoExiste(fuera, "nada se escribió fuera");
            Afirmar.MismaFoto(antes, Mundo.Foto(juego, true), "el diario no tocó nada");
            // Lo permitido sí funciona y se deshace.
            d.Escribir(Path.Combine(juego, "BepInEx\\x.txt"), x, null);
            Afirmar.Existe(Path.Combine(juego, "BepInEx\\x.txt"), "escribir donde se puede");
            d.Revertir();
            Afirmar.MismaFoto(antes, Mundo.Foto(juego, true), "revertir deja la carpeta como estaba");
        }

        // ---- procesos ----

        private static void N38()
        {
            // Un proceso de verdad con un nombre que no es el del juego: así no se confunde con una instancia del laboratorio.
            string nombre = "EscapistsLanPruebaProceso" + Guid.NewGuid().ToString("N").Substring(0, 6);
            string dirA = Mundo.CarpetaNueva("proc-a");
            string dirB = Mundo.CarpetaNueva("proc-b");
            string exe = Path.Combine(dirA, nombre + ".exe");
            CompilerParameters cp = new CompilerParameters();
            cp.GenerateExecutable = true;
            cp.OutputAssembly = exe;
            using (CSharpCodeProvider prov = new CSharpCodeProvider())
            {
                CompilerResults cr = prov.CompileAssemblyFromSource(cp, "class P { static void Main() { System.Threading.Thread.Sleep(120000); } }");
                if (cr.Errors.HasErrors) throw new FalloPrueba("no pude compilar el proceso de pega: " + cr.Errors[0].ErrorText);
            }
            ProcesosReales procesos = new ProcesosReales(nombre);
            Afirmar.Cierto(!procesos.JuegoAbiertoEn(dirA), "antes de arrancar no hay proceso");
            Process p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true });
            try
            {
                bool visto = false;
                for (int i = 0; i < 50 && !visto; i++)
                {
                    Thread.Sleep(100);
                    visto = procesos.JuegoAbiertoEn(dirA);
                }
                Afirmar.Cierto(visto, "con el proceso en marcha en esa carpeta, se ve abierto");
                Afirmar.Cierto(!procesos.JuegoAbiertoEn(dirB), "el mismo proceso no cuenta para OTRA carpeta");
                Afirmar.Cierto(procesos.JuegoAbiertoEn(dirA + "\\"), "la barra final de la carpeta no cambia la respuesta");
            }
            finally
            {
                // Es el proceso que lanzó esta misma prueba: se cierra por su PID exacto.
                try { if (!p.HasExited) p.Kill(); p.WaitForExit(5000); } catch (Exception) { }
                p.Dispose();
            }
            Afirmar.Cierto(!procesos.JuegoAbiertoEn(dirA), "tras cerrarlo ya no se ve abierto");
            // Y con el nombre de verdad: ninguna carpeta falsa cuenta como abierta aunque haya instancias del laboratorio en marcha.
            Afirmar.Cierto(!new ProcesosReales().JuegoAbiertoEn(dirB), "ninguna instancia del juego está en una carpeta falsa");
        }

        private static void N39()
        {
            try
            {
                new PaqueteIncrustado();
            }
            catch (InvalidOperationException e)
            {
                Afirmar.Igual(Textos.PaqueteIncompleto, e.Message, "mensaje");
                return;
            }
            throw new FalloPrueba("un ensamblado sin recursos debía fallar");
        }

        private static void N40()
        {
            object[] a = typeof(Constantes).Assembly.GetCustomAttributes(typeof(AssemblyFileVersionAttribute), false);
            Afirmar.Igual(1, a.Length, "atributos de versión de archivo");
            Afirmar.Igual(Constantes.VersionInstalador + ".0", ((AssemblyFileVersionAttribute)a[0]).Version, "Info.cs y Constantes.cs dicen lo mismo");
        }

        // ---- consola ----

        /// <summary>Un Steam falso con el juego en su sitio: devuelve el entorno y la carpeta del juego.</summary>
        private static Entorno ConSteam(out string juego, out SteamFalso steam, ProcesosFalsos procesos, PaqueteDePrueba paquete)
        {
            string raiz = Mundo.CarpetaNueva("steam");
            juego = Path.Combine(raiz, "steamapps\\common\\The Escapists 2");
            Mundo.Poner(juego, Constantes.ExeJuego, "exe de pega");
            Mundo.Poner(juego, Constantes.SteamApi, "steam_api de pega");
            Mundo.Poner(juego, Constantes.EnsamblajeJuego, "asm de pega");
            Mundo.Poner(raiz, "steamapps\\libraryfolders.vdf", "\"libraryfolders\"\r\n{\r\n\t\"0\"\r\n\t{\r\n\t\t\"path\"\t\t\"" + Barras(raiz) + "\"\r\n\t}\r\n}\r\n");
            Mundo.Poner(raiz, "steamapps\\appmanifest_641990.acf", "\"AppState\"\r\n{\r\n\t\"installdir\"\t\t\"The Escapists 2\"\r\n}\r\n");
            steam = new SteamFalso();
            steam.Usuario = raiz.Replace('\\', '/');
            return Mundo.CrearEntorno(paquete, procesos, steam);
        }

        private static int Consola(string[] args, string entrada, Entorno e, out string salida)
        {
            StringWriter w = new StringWriter();
            int codigo = EscapistsLAN.Instalador.Consola.Ejecutar(args, new StringReader(entrada), w, e);
            salida = w.ToString();
            return codigo;
        }

        private static void N41()
        {
            string juego;
            SteamFalso steam;
            Entorno e = ConSteam(out juego, out steam, new ProcesosFalsos(), new PaqueteDePrueba());
            List<string> antes = Mundo.Foto(juego, true);
            string salida;
            Afirmar.Igual(1, Consola(new string[] { "instalar" }, "", e, out salida), "entrada cerrada: " + salida);
            Afirmar.Contiene(juego, salida, "enseña la ruta que encontró");
            Afirmar.Contiene("Escribe s y pulsa Intro", salida, "pide confirmación");
            Afirmar.Contiene(Textos.NoSeCambioNada, salida, "dice que no cambió nada");
            Afirmar.NoContiene(Textos.Listo, salida, "no dice que acabó");
            Afirmar.MismaFoto(antes, Mundo.Foto(juego, true), "instalar con la entrada cerrada");
            Afirmar.NoExiste(Path.Combine(juego, "BepInEx"), "no se creó BepInEx");
            Afirmar.NoExiste(Path.Combine(juego, "winhttp.dll"), "no se creó winhttp.dll");
            // Otras respuestas tampoco.
            foreach (string respuesta in new string[] { "\r\n", "n\r\n", "no\r\n", "sí\r\n", "si\r\n", "y\r\n", "ss\r\n", "1\r\n" })
            {
                Afirmar.Igual(1, Consola(new string[] { "instalar" }, respuesta, e, out salida), "respuesta «" + respuesta.Trim() + "»");
                Afirmar.MismaFoto(antes, Mundo.Foto(juego, true), "instalar con la respuesta «" + respuesta.Trim() + "»");
            }
        }

        private static void N42()
        {
            string juego;
            SteamFalso steam;
            Entorno e = ConSteam(out juego, out steam, new ProcesosFalsos(), new PaqueteDePrueba());
            string salida;
            Afirmar.Igual(0, Consola(new string[] { "instalar", "--carpeta", juego }, "", e, out salida), "preparación: instalar");
            List<string> instalado = Mundo.Foto(juego, true);
            Afirmar.Igual(1, Consola(new string[] { "quitar" }, "", e, out salida), "quitar con la entrada cerrada: " + salida);
            Afirmar.Contiene(juego, salida, "enseña la ruta");
            Afirmar.MismaFoto(instalado, Mundo.Foto(juego, true), "quitar con la entrada cerrada");
            Afirmar.Igual(1, Consola(new string[] { "quitar", "--borrar-ajustes" }, "n\r\n", e, out salida), "quitar y responder n");
            Afirmar.MismaFoto(instalado, Mundo.Foto(juego, true), "quitar respondiendo n");
        }

        private static void N43()
        {
            string juego;
            SteamFalso steam;
            Entorno e = ConSteam(out juego, out steam, new ProcesosFalsos(), new PaqueteDePrueba());
            List<string> original = Mundo.Foto(juego, true);
            string salida;
            Afirmar.Igual(0, Consola(new string[] { "instalar" }, "  S  \r\n", e, out salida), "instalar respondiendo S: " + salida);
            Afirmar.Existe(Path.Combine(juego, "winhttp.dll"), "se instaló");
            Afirmar.Contiene(Textos.Listo, salida, "dice que acabó");
            Afirmar.Igual(0, Consola(new string[] { "quitar" }, "s\r\n", e, out salida), "quitar respondiendo s: " + salida);
            Afirmar.MismaFoto(original, Mundo.Foto(juego, true), "instalar y quitar con confirmación");
        }

        private static void N44()
        {
            string juego;
            SteamFalso steam;
            Entorno e = ConSteam(out juego, out steam, new ProcesosFalsos(), new PaqueteDePrueba());
            StringWriter w = new StringWriter();
            int c = EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { "instalar", "--carpeta", juego }, new EntradaProhibida(), w, e);
            Afirmar.Igual(0, c, "instalar --carpeta: " + w);
            w = new StringWriter();
            c = EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { "quitar", "--carpeta=" + juego }, new EntradaProhibida(), w, e);
            Afirmar.Igual(0, c, "quitar --carpeta=: " + w);
            w = new StringWriter();
            c = EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { "comprobar", "--carpeta", juego }, new EntradaProhibida(), w, e);
            Afirmar.Igual(0, c, "comprobar --carpeta: " + w);
        }

        private static void N45()
        {
            Entorno e = Mundo.CrearEntorno(new PaqueteDePrueba(), new ProcesosFalsos(), new SteamFalso());
            string salida;
            foreach (string orden in new string[] { "instalar", "quitar", "comprobar" })
            {
                Afirmar.Igual(1, Consola(new string[] { orden }, "s\r\n", e, out salida), orden + " sin Steam");
                Afirmar.Contiene(Textos.JuegoNoEncontrado, salida, "mensaje de " + orden);
            }
        }

        private static void N46()
        {
            string juego;
            SteamFalso steam;
            Entorno e = ConSteam(out juego, out steam, new ProcesosFalsos(), new PaqueteDePrueba());
            // Una segunda biblioteca con otra copia del juego.
            string lib2 = Mundo.CarpetaNueva("biblioteca2");
            string juego2 = Path.Combine(lib2, "steamapps\\common\\The Escapists 2");
            Mundo.Poner(juego2, Constantes.ExeJuego, "exe");
            Mundo.Poner(juego2, Constantes.EnsamblajeJuego, "asm");
            Mundo.Poner(lib2, "steamapps\\appmanifest_641990.acf", "\"AppState\"\r\n{\r\n\t\"installdir\"\t\t\"The Escapists 2\"\r\n}\r\n");
            string raiz = steam.Usuario.Replace('/', '\\');
            Mundo.Poner(raiz, "steamapps\\libraryfolders.vdf",
                "\"libraryfolders\"\r\n{\r\n\t\"0\"\r\n\t{\r\n\t\t\"path\"\t\t\"" + Barras(raiz) + "\"\r\n\t}\r\n\t\"1\"\r\n\t{\r\n\t\t\"path\"\t\t\"" + Barras(lib2) + "\"\r\n\t}\r\n}\r\n");
            List<string> antes1 = Mundo.Foto(juego, true), antes2 = Mundo.Foto(juego2, true);
            string salida;
            Afirmar.Igual(1, Consola(new string[] { "instalar" }, "s\r\n", e, out salida), "dos copias: " + salida);
            Afirmar.Contiene(juego, salida, "enseña la primera");
            Afirmar.Contiene(juego2, salida, "enseña la segunda");
            Afirmar.Contiene("--carpeta", salida, "dice cómo elegir");
            Afirmar.MismaFoto(antes1, Mundo.Foto(juego, true), "primera copia");
            Afirmar.MismaFoto(antes2, Mundo.Foto(juego2, true), "segunda copia");
            // Comprobar sí funciona (no cambia nada): usa la primera.
            Afirmar.Igual(0, Consola(new string[] { "comprobar" }, "", e, out salida), "comprobar con dos copias");
        }

        private static void N47()
        {
            Entorno e = Mundo.CrearEntorno(new PaqueteDePrueba(), new ProcesosFalsos(), new SteamFalso());
            string juego = Mundo.JuegoFalso();
            List<string> antes = Mundo.Foto(juego, true);
            string salida;
            Afirmar.Igual(1, Consola(new string[0], "", e, out salida), "sin argumentos");
            Afirmar.Contiene("comprobar", salida, "enseña la ayuda");
            Afirmar.Igual(0, Consola(new string[] { "--ayuda" }, "", e, out salida), "--ayuda");
            Afirmar.Contiene("--borrar-ajustes", salida, "la ayuda lista las opciones");
            Afirmar.Igual(1, Consola(new string[] { "borrar" }, "", e, out salida), "orden desconocida");
            Afirmar.Contiene(Textos.OrdenDesconocida("borrar"), salida, "mensaje");
            Afirmar.Igual(1, Consola(new string[] { "instalar", "--carpeta" }, "", e, out salida), "falta la ruta");
            Afirmar.Contiene(Textos.FaltaLaRuta, salida, "mensaje");
            Afirmar.Igual(1, Consola(new string[] { "instalar", "--carpeta", juego, "--borrar-ajustes" }, "", e, out salida), "--borrar-ajustes solo vale con quitar");
            Afirmar.Igual(1, Consola(new string[] { "instalar", "--rapido" }, "", e, out salida), "opción desconocida");
            Afirmar.Igual(1, Consola(new string[] { "INSTALAR", "--carpeta", "<>|" }, "", e, out salida), "ruta con caracteres no válidos");
            Afirmar.MismaFoto(antes, Mundo.Foto(juego, true), "ningún argumento raro cambia nada");
            // Las órdenes se aceptan en mayúsculas.
            Afirmar.Igual(0, Consola(new string[] { "COMPROBAR", "--carpeta", juego }, "", e, out salida), "COMPROBAR en mayúsculas");
        }

        private static void N48()
        {
            string juego;
            SteamFalso steam;
            Entorno e = ConSteam(out juego, out steam, new ProcesosFalsos(), new PaqueteDePrueba());
            List<string> antes = Mundo.Foto(juego, true);
            StringWriter w = new StringWriter();
            int c = EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { "comprobar" }, new EntradaProhibida(), w, e);
            Afirmar.Igual(0, c, "comprobar sin carpeta: " + w);
            Afirmar.Contiene(Textos.JuegoEn(juego), w.ToString(), "dice dónde encontró el juego");
            Afirmar.NoContiene("Escribe s", w.ToString(), "no pregunta");
            Afirmar.MismaFoto(antes, Mundo.Foto(juego, true), "comprobar solo lee");
        }

        private static void N49()
        {
            string juego = Mundo.JuegoFalso();
            Entorno e = Mundo.CrearEntorno(new PaqueteDePrueba(), new ProcesosFalsos(), new SteamFalso());
            string salida;
            Afirmar.Igual(0, Consola(new string[] { "instalar", "--carpeta", "\"" + juego + "\\\"" }, "", e, out salida), "ruta con comillas y barra final: " + salida);
            Afirmar.Existe(Path.Combine(juego, "winhttp.dll"), "se instaló en la carpeta correcta");
            Afirmar.Igual(0, Consola(new string[] { "quitar", "--carpeta", juego + "\\." }, "", e, out salida), "ruta con «\\.» al final: " + salida);
            Afirmar.NoExiste(Path.Combine(juego, "BepInEx"), "se quitó");
        }
    }
}
