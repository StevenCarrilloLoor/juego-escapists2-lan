// Pruebas N54-N76: la opción del cortafuegos de Windows. Todo va contra dobles (CortafuegosFalso y ElevadorFalso): ninguna
// prueba crea, cambia ni borra una regla de verdad ni enseña el aviso de administrador. N70 y N71 lanzan el exe de verdad
// solo con órdenes que leen o que se niegan antes de tocar nada.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using EscapistsLAN.Instalador;

namespace PruebasInstalador
{
    /// <summary>Un cortafuegos en memoria: una lista de reglas, contadores de lo que se le pidió y fallos a voluntad.</summary>
    internal sealed class CortafuegosFalso : ICortafuegos
    {
        public readonly List<ReglaCortafuegos> Reglas = new List<ReglaCortafuegos>();
        public bool FallaAlLeer;
        public bool FallaAlLeerTrasCambiar;   // lee bien hasta que alguien añade o quita (el servicio «se para» después)
        public int? ErrorAlEscribir;          // HRESULT que lanza al añadir o quitar
        public int Lecturas, Anadidas, Quitadas;

        public IList<ReglaCortafuegos> ReglasDe(string exe)
        {
            Lecturas++;
            if (FallaAlLeer || (FallaAlLeerTrasCambiar && Anadidas + Quitadas > 0))
                throw new COMException("el servicio del cortafuegos no responde (de pega)", unchecked((int)0x800706D9));
            List<ReglaCortafuegos> r = new List<ReglaCortafuegos>();
            foreach (ReglaCortafuegos x in Reglas)
                if (EstadoCortafuegos.Interesa(x.Nombre, x.Programa, exe)) r.Add(x.Copia());
            return r;
        }

        public void Anadir(ReglaCortafuegos regla)
        {
            if (ErrorAlEscribir.HasValue) throw new COMException("acceso denegado (de pega)", ErrorAlEscribir.Value);
            Anadidas++;
            Reglas.Add(regla.Copia());
        }

        public void Quitar(ReglaCortafuegos regla)
        {
            if (ErrorAlEscribir.HasValue) throw new COMException("acceso denegado (de pega)", ErrorAlEscribir.Value);
            int i = Reglas.FindIndex(delegate(ReglaCortafuegos x) { return x.MismaQue(regla); });
            if (i < 0) return;
            Reglas.RemoveAt(i);
            Quitadas++;
        }

        public int Escrituras { get { return Anadidas + Quitadas; } }

        public bool Tiene(ReglaCortafuegos r)
        {
            return Reglas.Exists(delegate(ReglaCortafuegos x) { return x.MismaQue(r); });
        }
    }

    /// <summary>El «aviso de administrador» de pega. Si se acepta, parte la línea de órdenes como la partiría Windows
    /// (CommandLineToArgvW) y ejecuta la orden interna en este proceso, contra el mismo cortafuegos falso y como administrador.</summary>
    internal sealed class ElevadorFalso : IElevador
    {
        public readonly CortafuegosFalso Cortafuegos;
        public bool Administrador;      // lo que contesta EsAdministrador (el proceso de quien lanza no lo es)
        public bool Rechaza;            // la persona pulsa «No» en el aviso
        public int? CodigoFijo;         // el paso elevado acaba con este código sin hacer nada
        public int? CodigoDespues;      // el paso elevado hace su trabajo y aun así acaba con este código
        public bool HaceSuTrabajoYNoAcaba; // el paso elevado hace su trabajo, pero quien lo lanzó deja de esperar (2 minutos)
        public readonly List<string> Lineas = new List<string>();
        public readonly List<string> SalidasDelHijo = new List<string>();

        public ElevadorFalso(CortafuegosFalso cortafuegos)
        {
            Cortafuegos = cortafuegos;
        }

        public int Lanzamientos { get { return Lineas.Count; } }

        public int? LanzarElevado(string[] argumentos)
        {
            string linea = LineaDeOrdenes.Unir(argumentos);
            Lineas.Add(linea);
            if (Rechaza) return null;
            if (CodigoFijo.HasValue) return CodigoFijo.Value;
            Entorno hijo = new Entorno();
            hijo.Cortafuegos = Cortafuegos;
            ElevadorFalso admin = new ElevadorFalso(Cortafuegos);
            admin.Administrador = true;
            hijo.Elevador = admin;
            StringWriter w = new StringWriter();
            int c = EscapistsLAN.Instalador.Consola.Ejecutar(Argv.Partir(linea), new EntradaProhibida(), w, hijo);
            SalidasDelHijo.Add(w.ToString());
            if (HaceSuTrabajoYNoAcaba) throw new TimeoutException("el paso de administrador no ha terminado en 2 minutos (de pega).");
            return CodigoDespues.HasValue ? CodigoDespues.Value : c;
        }

        public bool EsAdministrador()
        {
            return Administrador;
        }
    }

    /// <summary>CommandLineToArgvW de shell32: cómo parte Windows una línea de órdenes.</summary>
    internal static class Argv
    {
        [DllImport("shell32.dll", SetLastError = true)]
        private static extern IntPtr CommandLineToArgvW([MarshalAs(UnmanagedType.LPWStr)] string linea, out int n);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr p);

        public static string[] Partir(string argumentos)
        {
            int n;
            IntPtr p = CommandLineToArgvW("programa.exe " + argumentos, out n);
            if (p == IntPtr.Zero) throw new FalloPrueba("CommandLineToArgvW falló");
            try
            {
                string[] r = new string[n - 1];
                for (int i = 1; i < n; i++) r[i - 1] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, i * IntPtr.Size));
                return r;
            }
            finally
            {
                LocalFree(p);
            }
        }
    }

    /// <summary>Una carpeta de juego falsa con un entorno que lleva el cortafuegos y el elevador de pega.</summary>
    internal sealed class Banco
    {
        public string Juego;
        public Entorno Entorno;
        public CortafuegosFalso Fw;
        public ElevadorFalso Elevador;

        public string Exe { get { return MotorCortafuegos.ExeDe(Juego); } }

        public static Banco Nuevo()
        {
            return Nuevo(Mundo.JuegoFalso(), new PaqueteDePrueba());
        }

        public static Banco Nuevo(string juego, PaqueteDePrueba paquete)
        {
            Banco b = new Banco();
            b.Juego = juego;
            b.Fw = new CortafuegosFalso();
            b.Elevador = new ElevadorFalso(b.Fw);
            b.Entorno = Mundo.CrearEntorno(paquete);
            b.Entorno.Cortafuegos = b.Fw;
            b.Entorno.Elevador = b.Elevador;
            return b;
        }

        public int Correr(string entrada, out string salida, params string[] args)
        {
            StringWriter w = new StringWriter();
            int c = EscapistsLAN.Instalador.Consola.Ejecutar(args, new StringReader(entrada), w, Entorno);
            salida = w.ToString();
            return c;
        }

        /// <summary>Con una entrada que falla si se lee: demuestra que no se preguntó nada.</summary>
        public int SinTeclado(out string salida, params string[] args)
        {
            StringWriter w = new StringWriter();
            int c = EscapistsLAN.Instalador.Consola.Ejecutar(args, new EntradaProhibida(), w, Entorno);
            salida = w.ToString();
            return c;
        }

        /// <summary>Instala el mod sin tocar el cortafuegos.</summary>
        public void Instalar()
        {
            string s;
            Afirmar.Igual(0, SinTeclado(out s, "instalar", "--carpeta", Juego, "--sin-cortafuegos"), "preparación: instalar --sin-cortafuegos: " + s);
        }

        public EstadoCortafuegos Estado()
        {
            return EstadoCortafuegos.Analizar(Exe, Fw.ReglasDe(Exe));
        }

        public RegistroInstalacion Registro()
        {
            return RegistroInstalacion.Cargar(Juego);
        }
    }

    internal static class PruebasCortafuegos
    {
        public static void Registrar()
        {
            Programa.Registrar("N54 estado del cortafuegos: nuestra regla, sus fallos, bloqueos y rutas en otra caja", N54);
            Programa.Registrar("N55 comprobar cuenta el cortafuegos en cada situación y nunca lo cambia ni pide permiso", N55);
            Programa.Registrar("N56 instalar pregunta por el cortafuegos: solo «s» lo abre; no, vacío o entrada cerrada no", N56);
            Programa.Registrar("N57 instalar no pregunta si ya está abierto, si no se puede leer o si la instalación no acabó bien", N57);
            Programa.Registrar("N58 opciones --cortafuegos y --sin-cortafuegos, sus incompatibles y la ayuda", N58);
            Programa.Registrar("N59 regla presente pero mal (desactivada, solo privada, de otro exe): se ofrece y se arregla", N59);
            Programa.Registrar("N60 reglas que bloquean: se dicen y solo se quitan con su sí aparte, y solo las que tocan", N60);
            Programa.Registrar("N61 permiso de administrador rechazado: el mod se queda, el cortafuegos igual y se dice", N61);
            Programa.Registrar("N62 quitar con regla propia la quita; con permiso rechazado termina igual y dice cómo", N62);
            Programa.Registrar("N63 quitar sin regla propia no pide permiso y avisa si hay una que no es suya", N63);
            Programa.Registrar("N64 orden cortafuegos: necesita el mod, ya abierto, --quitar y sin --carpeta pregunta", N64);
            Programa.Registrar("N65 la orden elevada vuelve a validar todo y no toca nada si algo no cuadra", N65);
            Programa.Registrar("N66 rutas con «&», comillas, espacios y % llegan intactas al paso elevado", N66);
            Programa.Registrar("N67 si el cortafuegos falla al cambiar, se dice el error y no se apunta nada", N67);
            Programa.Registrar("N68 instalacion.json guarda la regla y los bloqueos quitados y una reinstalación los conserva", N68);
            Programa.Registrar("N69 con los dobles nunca se construye el cortafuegos ni el elevador de verdad", N69);
            Programa.Registrar("N70 exe real: comprobar lee el cortafuegos de verdad (solo lectura) y la pregunta sale", N70);
            Programa.Registrar("N71 exe real: la orden elevada sin administrador o con rutas malas se niega", N71);
            Programa.Registrar("N72 otra regla ya deja pasar al juego (privada y pública sumadas): instalar ni pregunta ni eleva; comprobar lo dice", N72);
            Programa.Registrar("N73 otra regla que no cubre (solo privada, desactivada, puertos, UDP, otro exe): se pregunta como antes", N73);
            Programa.Registrar("N74 cubierto por otra regla pero con un bloqueo: todo como antes", N74);
            Programa.Registrar("N75 cubierto por otra regla y --cortafuegos: se crea la nuestra porque se pidió", N75);
            Programa.Registrar("N76 orden cortafuegos con otra regla que ya deja pasar: no hace falta y no eleva", N76);
            Programa.Registrar("N77 S1: una ruta con «%» no vale y el exe validado nunca se expande al comparar", N77);
            Programa.Registrar("N78 S3/L1: puertos remotos, direcciones locales, interfaces, servicio, «segura» o app acotan: ni bien ni «ya deja pasar»", N78);
            Programa.Registrar("N79 L2: con un bloqueo nunca «ya dejan entrar» ni «no hace falta»; se ofrece quitarlo aunque se diga no a abrir", N79);
            Programa.Registrar("N80 L3: una regla nuestra puesta a mano no se apunta al desbloquear y quitar no la toca", N80);
            Programa.Registrar("N81 L4: nuestra regla en privada y pública no cuenta como «otra regla» y se ofrece arreglarla", N81);
            Programa.Registrar("N82 L5: plazo agotado, relectura fallida, error con la regla puesta y json de solo lectura: se dice lo que se sabe", N82);
            Programa.Registrar("N83 L6: un bloqueo acotado (puerto, dirección, interfaz) no es el del aviso: se menciona y no se toca", N83);
            Programa.Registrar("N84 L7: quitar por segunda vez no afirma quién puso la regla que queda", N84);
        }

        // ---- N77-N84: arreglos de la verificación en limpio del 28-nov-2026 (S1-S3, L1-L7) ----

        private static void N77()
        {
            string usuario = Environment.GetEnvironmentVariable("USERNAME");
            Afirmar.Cierto(!string.IsNullOrEmpty(usuario) && usuario.IndexOf('%') < 0, "preparación: hay USERNAME");
            string raiz = Mundo.CarpetaNueva("pct");
            string conPct = Path.Combine(raiz, "%USERNAME%");
            string expandida = Path.Combine(raiz, usuario);
            foreach (string d in new string[] { conPct, expandida })
            {
                Mundo.Poner(d, Constantes.ExeJuego, "exe de pega");
                Mundo.Poner(d, Constantes.EnsamblajeJuego, "asm de pega");
            }
            string exePct = MotorCortafuegos.ExeDe(conPct), exeExp = MotorCortafuegos.ExeDe(expandida);
            Afirmar.Cierto(!OrdenElevada.RutaDeExeValida(exePct), "una ruta con «%» no vale");
            Afirmar.Cierto(OrdenElevada.RutaDeExeValida(exeExp), "la otra sí (control)");

            // El paso elevado con la ruta con «%» no toca las reglas de la carpeta a la que se expandiría.
            Banco b = Banco.Nuevo(expandida, new PaqueteDePrueba());
            ReglaCortafuegos nuestra = ReglaCortafuegos.LaNuestra(exeExp);
            ReglaCortafuegos bloqueo = BloqueoDeWindows(exeExp, Fw.Tcp, Fw.Publica);
            b.Fw.Reglas.AddRange(new ReglaCortafuegos[] { nuestra, bloqueo });
            string s;
            foreach (string accion in new string[] { OrdenElevada.Desbloquear, OrdenElevada.Cerrar, OrdenElevada.Abrir })
                Afirmar.Igual(OrdenElevada.RutaNoValida, Hijo(b, true, out s, OrdenElevada.Orden, accion, exePct), accion + " con «%»");
            Afirmar.Cierto(b.Fw.Tiene(nuestra) && b.Fw.Tiene(bloqueo) && b.Fw.Escrituras == 0, "nada tocado en la otra carpeta");

            // Al comparar, solo se expanden las variables de la REGLA; el exe ya validado se toma al pie de la letra.
            Afirmar.Cierto(!EstadoCortafuegos.MismoPrograma(exeExp, exePct), "el exe no se expande");
            Afirmar.Cierto(EstadoCortafuegos.MismoPrograma(exePct, exeExp), "la regla sí se expande");
            Afirmar.Cierto(!EstadoCortafuegos.Interesa("theescapists2", exeExp, exePct), "una regla de la carpeta expandida no interesa al exe con «%»");

            // Con el juego en una carpeta con «%», ni se pide el permiso (no serviría): se dice y se explica cómo hacerlo a mano.
            Banco p = Banco.Nuevo(conPct, new PaqueteDePrueba());
            p.Instalar();
            Afirmar.Igual(2, p.SinTeclado(out s, "cortafuegos", "--carpeta", conPct), "cortafuegos con «%»: " + s);
            Afirmar.Contiene(Textos.RutaNoAdmitida, s, "lo dice");
            Afirmar.NoContiene(Textos.AvisoPermiso, s, "sin anunciar el aviso de Windows");
            // Una regla cuyo programa lleva «%USERNAME%» al pie de la letra es, expandida, de la otra carpeta: para esta no hay nada.
            p.Fw.Reglas.Add(ReglaCortafuegos.LaNuestra(exePct));
            Afirmar.Igual(0, p.SinTeclado(out s, "cortafuegos", "--carpeta", conPct, "--quitar"), "--quitar con «%»: " + s);
            Afirmar.Contiene(Textos.NoHayReglaQueQuitar, s, "no hay regla de esta carpeta");
            Afirmar.Igual(0, p.Elevador.Lanzamientos, "nunca se lanza el paso elevado con esa ruta");
            // Con un «%» suelto (no es una variable, no cambia al expandir) la regla sí es de esta carpeta: aun así no se eleva.
            string suelto = Path.Combine(raiz, "Juego 100% y más");
            Mundo.Poner(suelto, Constantes.ExeJuego, "exe de pega");
            Mundo.Poner(suelto, Constantes.EnsamblajeJuego, "asm de pega");
            Banco q = Banco.Nuevo(suelto, new PaqueteDePrueba());
            q.Instalar();
            q.Fw.Reglas.Add(ReglaCortafuegos.LaNuestra(MotorCortafuegos.ExeDe(suelto)));
            Afirmar.Igual(1, q.Estado().Nuestras.Count, "preparación: la regla es de esta carpeta");
            Afirmar.Igual(2, q.SinTeclado(out s, "cortafuegos", "--carpeta", suelto, "--quitar"), "--quitar con «%» suelto: " + s);
            Afirmar.Contiene(Textos.RutaNoAdmitida, s, "lo dice");
            Afirmar.Igual(0, q.Elevador.Lanzamientos, "sin paso elevado");
            Afirmar.Igual(0, q.SinTeclado(out s, "quitar", "--carpeta", suelto), "quitar el mod con «%» suelto: " + s);
            Afirmar.Igual(0, q.Elevador.Lanzamientos, "quitar tampoco eleva (la regla no estaba apuntada)");
        }

        /// <summary>Acota una regla por uno de los campos de S3.</summary>
        private static void Acotar(ReglaCortafuegos r, string campo)
        {
            if (campo == "puertos remotos") r.PuertosRemotos = "80";
            else if (campo == "direcciones locales") r.DireccionesLocales = "192.168.1.0/255.255.255.0";
            else if (campo == "tipo de interfaz") r.TiposDeInterfaz = "Wireless";
            else if (campo == "interfaces") r.Interfaces = "Wi-Fi";
            else if (campo == "servicio") r.Servicio = "Spooler";
            else if (campo == "solo si es segura") r.MarcaSegura = 1;
            else if (campo == "app de la tienda") r.PaqueteApp = "S-1-15-2-1";
            else throw new FalloPrueba("campo desconocido " + campo);
        }

        private static readonly string[] CamposS3 = { "puertos remotos", "direcciones locales", "tipo de interfaz", "interfaces", "servicio", "solo si es segura", "app de la tienda" };

        private static void N78()
        {
            string s;
            foreach (string campo in CamposS3)
            {
                Banco b = Banco.Nuevo();
                ReglaCortafuegos otra = Permite("The Escapists 2", b.Exe, Fw.Tcp, Fw.LasTres);
                Acotar(otra, campo);
                b.Fw.Reglas.Add(otra);
                EstadoCortafuegos e = b.Estado();
                Afirmar.Cierto(!e.AbiertoPorOtras && e.HayQueOfrecer && e.OtrasQuePermiten.Count == 0, campo + ": otra acotada no cuenta como «ya deja pasar»");
                Afirmar.Igual(0, b.Correr("", out s, "instalar", "--carpeta", b.Juego), campo + ": " + s);
                Afirmar.Contiene(Textos.PreguntaCortafuegos, s, campo + ": se pregunta");
                Afirmar.NoContiene("ya deja pasar al juego", s, campo + ": sin falso «no hace falta»");

                ReglaCortafuegos nuestra = ReglaCortafuegos.LaNuestra(b.Exe);
                Acotar(nuestra, campo);
                Afirmar.Igual(1, EstadoCortafuegos.Problemas(nuestra).Count, campo + ": la nuestra acotada tiene un problema");
                Banco c = Banco.Nuevo();
                Acotar(nuestra, campo);
                nuestra.Programa = c.Exe;
                c.Fw.Reglas.Add(nuestra);
                Afirmar.Cierto(c.Estado().NuestraBien == null, campo + ": la nuestra acotada no está bien");
                c.SinTeclado(out s, "comprobar", "--carpeta", c.Juego);
                Afirmar.Contiene("está, pero", s, campo + ": comprobar dice qué le pasa");
                Afirmar.NoContiene("abierto para tus partidas", s, campo + ": sin decir «abierto»");
            }
            // Tal como vienen en las reglas reales de este PC (MEDIDO el 28-nov-2026, solo lectura): sin acotar, siguen contando.
            Banco r = Banco.Nuevo();
            ReglaCortafuegos real = Permite("The Escapists 2", r.Exe, Fw.Tcp, 7);
            real.PuertosRemotos = "*";
            real.DireccionesLocales = "*";
            real.TiposDeInterfaz = "All";
            real.Interfaces = null;
            real.Servicio = null;
            real.MarcaSegura = 0;
            real.PaqueteApp = null;
            r.Fw.Reglas.Add(real);
            Afirmar.Cierto(r.Estado().AbiertoPorOtras, "la regla del juego del dueño, con sus valores medidos, sigue contando");
            ReglaCortafuegos nuestraReal = ReglaCortafuegos.LaNuestra(r.Exe);
            nuestraReal.TiposDeInterfaz = "all";
            nuestraReal.Servicio = "*";
            Afirmar.Igual(0, EstadoCortafuegos.Problemas(nuestraReal).Count, "«all» y servicio «*» no acotan");
            // Redes que no se pudieron leer (-1): ni cuentan como todas ni dan por buena la nuestra.
            Banco m = Banco.Nuevo();
            m.Fw.Reglas.Add(Permite("The Escapists 2", m.Exe, Fw.Tcp, -1));
            Afirmar.Cierto(!m.Estado().AbiertoPorOtras, "redes ilegibles no cuentan");
            ReglaCortafuegos ilegible = ReglaCortafuegos.LaNuestra(m.Exe);
            ilegible.Perfiles = -1;
            Afirmar.Cierto(EstadoCortafuegos.Problemas(ilegible).Contains(ProblemaRegla.NoTodasLasRedes), "la nuestra con redes ilegibles no está bien");
        }

        private static void N79()
        {
            string s;
            Banco b = Banco.Nuevo();
            b.Fw.Reglas.Add(Permite("The Escapists 2", b.Exe, Fw.Tcp, Fw.LasTres));
            ReglaCortafuegos bloqueo = BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.Publica);
            b.Fw.Reglas.Add(bloqueo);
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("Windows está bloqueando el juego", s, "comprobar lo dice");
            Afirmar.NoContiene("ya dejan entrar", s, "con un bloqueo no se dice que ya dejan entrar");
            Afirmar.NoContiene("no hace falta", s, "ni que no hace falta");
            Afirmar.NoContiene("la regla de este instalador no está", s, "ni se habla de la nuestra como si fuera lo que falta");

            // instalar y «n» a abrir: aun así se ofrece quitar el bloqueo (su pregunta aparte); «n» otra vez: nada.
            Afirmar.Igual(0, b.Correr("n\r\nn\r\n", out s, "instalar", "--carpeta", b.Juego), "n y n: " + s);
            Afirmar.NoContiene("ya dejan entrar", s, "instalar tampoco lo dice");
            Afirmar.NoContiene("no hace falta más", s, "ni que no hace falta");
            Afirmar.Contiene(Textos.PreguntaQuitarBloqueos(1), s, "se ofrece quitar el bloqueo aunque se diga no a abrir");
            Afirmar.Igual(0, b.Elevador.Lanzamientos, "con dos no, nada");
            Afirmar.Cierto(b.Fw.Tiene(bloqueo), "el bloqueo sigue");

            // «n» a abrir y «s» a quitar el bloqueo: solo se desbloquea; no se crea la nuestra.
            Banco c = Banco.Nuevo();
            c.Fw.Reglas.Add(Permite("The Escapists 2", c.Exe, Fw.Tcp, Fw.LasTres));
            c.Fw.Reglas.Add(BloqueoDeWindows(c.Exe, Fw.Tcp, Fw.Publica));
            Afirmar.Igual(0, c.Correr("n\r\ns\r\n", out s, "instalar", "--carpeta", c.Juego), "n y s: " + s);
            Afirmar.Igual(1, c.Elevador.Lanzamientos, "un paso");
            Afirmar.Igual(OrdenElevada.Desbloquear, Accion(Ultima(c.Elevador)), "solo desbloquear");
            EstadoCortafuegos e = c.Estado();
            Afirmar.Cierto(e.Bloqueos.Count == 0 && e.Nuestras.Count == 0 && e.AbiertoPorOtras, "sin bloqueo, sin la nuestra y ya pasa por la otra");
            Afirmar.Contiene(Textos.BloqueosQuitados(1), s, "dice lo que quitó");
        }

        private static void N80()
        {
            string s;
            Banco b = Banco.Nuevo();
            b.Instalar();
            ReglaCortafuegos aMano = ReglaCortafuegos.LaNuestra(b.Exe);
            b.Fw.Reglas.Add(aMano);
            b.Fw.Reglas.Add(BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.Publica));
            Afirmar.Igual(0, b.Correr("s\r\n", out s, "cortafuegos", "--carpeta", b.Juego), "desbloquear: " + s);
            Afirmar.Igual(OrdenElevada.Desbloquear, Accion(Ultima(b.Elevador)), "solo desbloquear");
            Afirmar.Cierto(!b.Registro().CortafuegosRegla, "la regla a mano no se apunta como puesta por el instalador");
            Afirmar.Igual(1, b.Registro().BloqueosQuitados.Count, "el bloqueo quitado sí");
            Afirmar.Igual(0, b.SinTeclado(out s, "quitar", "--carpeta", b.Juego), "quitar: " + s);
            Afirmar.Igual(1, b.Elevador.Lanzamientos, "quitar no pide permiso para una regla no apuntada");
            Afirmar.Cierto(b.Fw.Tiene(aMano), "y no la toca");
            Afirmar.Contiene("con el nombre de este instalador", s, "avisa de que queda");
        }

        private static void N81()
        {
            string s;
            Banco b = Banco.Nuevo();
            ReglaCortafuegos nuestra = ReglaCortafuegos.LaNuestra(b.Exe);
            nuestra.Perfiles = Fw.Privada | Fw.Publica;
            b.Fw.Reglas.Add(nuestra);
            EstadoCortafuegos e = b.Estado();
            Afirmar.Cierto(e.OtrasQuePermiten.Count == 0 && !e.AbiertoPorOtras && e.Nuestras.Count == 1 && e.HayQueOfrecer, "la nuestra mal no es «otra regla»");
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("está, pero solo vale en redes privadas y públicas", s, "comprobar dice qué le pasa a la nuestra");
            Afirmar.NoContiene("ya deja pasar al juego por otra regla", s, "sin contradecirse");
            Afirmar.Igual(0, b.Correr("s\r\n", out s, "instalar", "--carpeta", b.Juego), "instalar: " + s);
            Afirmar.Contiene(Textos.PreguntaCortafuegos, s, "se ofrece arreglarla");
            Afirmar.Cierto(b.Estado().Abierto && !b.Fw.Tiene(nuestra), "queda bien y la mala se quitó");
        }

        private static void N82()
        {
            string s;
            // (a) El paso elevado no acaba en el plazo (después de hacer su trabajo): no se dice que se hizo; se apunta por si acaso.
            Banco a = Banco.Nuevo();
            a.Instalar();
            a.Elevador.HaceSuTrabajoYNoAcaba = true;
            Afirmar.Igual(2, a.SinTeclado(out s, "cortafuegos", "--carpeta", a.Juego), "plazo al abrir: " + s);
            Afirmar.Contiene("no ha terminado en 2 minutos", s, "lo dice");
            Afirmar.NoContiene(Textos.CortafuegosAbierto, s, "no dice que lo abrió");
            Afirmar.Cierto(a.Registro().CortafuegosRegla, "se apunta por si acaso (de más no hace daño)");
            Afirmar.Igual(2, a.SinTeclado(out s, "cortafuegos", "--carpeta", a.Juego, "--quitar"), "plazo al quitar: " + s);
            Afirmar.Contiene("no ha terminado en 2 minutos", s, "lo dice al quitar");
            Afirmar.NoContiene(Textos.ReglaQuitada, s, "no dice que la quitó");

            // (b) Abrir: el paso dice «hecho» pero no se puede volver a leer.
            Banco b = Banco.Nuevo();
            b.Instalar();
            b.Fw.FallaAlLeerTrasCambiar = true;
            Afirmar.Igual(2, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego), "relectura fallida al abrir: " + s);
            Afirmar.Contiene("no he podido comprobar cómo ha quedado", s, "dice lo que no sabe");
            Afirmar.NoContiene("no está bien", s, "no afirma que salió mal");
            Afirmar.NoContiene(Textos.CortafuegosAbierto, s, "ni que salió bien");
            Afirmar.Cierto(b.Registro().CortafuegosRegla, "apuntada por si acaso");

            // (c) Quitar: el paso dice «hecho» pero no se puede volver a leer.
            Banco c = Banco.Nuevo();
            c.Instalar();
            c.SinTeclado(out s, "cortafuegos", "--carpeta", c.Juego);
            c.Fw.FallaAlLeerTrasCambiar = true;
            int antes = c.Fw.Anadidas + c.Fw.Quitadas;
            Afirmar.Cierto(antes > 0, "preparación: ya hubo un cambio");
            // Para que la primera lectura de esta orden funcione, el «fallo tras cambiar» cuenta desde aquí.
            c.Fw.Anadidas = 0;
            c.Fw.Quitadas = 0;
            Afirmar.Igual(2, c.SinTeclado(out s, "cortafuegos", "--carpeta", c.Juego, "--quitar"), "relectura fallida al quitar: " + s);
            Afirmar.Contiene("no he podido comprobar cómo ha quedado", s, "dice lo que no sabe");
            Afirmar.NoContiene("sigue puesta", s, "no afirma que sigue");
            Afirmar.NoContiene(Textos.ReglaQuitada, s, "ni que se quitó");

            // (d) El paso pone la regla y aun así acaba con error: se dice lo que se hizo y el error, sin «No he podido cambiar».
            Banco d = Banco.Nuevo();
            d.Instalar();
            d.Elevador.CodigoDespues = unchecked((int)0x80070005);
            Afirmar.Igual(2, d.SinTeclado(out s, "cortafuegos", "--carpeta", d.Juego), "puesta con error: " + s);
            Afirmar.Contiene(Textos.CortafuegosAbierto, s, "dice lo que sí hizo (lo comprobó al volver a leer)");
            Afirmar.Contiene("0x80070005", s, "y el error");
            Afirmar.NoContiene("No he podido cambiar el cortafuegos", s, "sin decir que no cambió nada");
            Afirmar.Cierto(d.Registro().CortafuegosRegla, "apuntada (está puesta)");

            // (e) instalacion.json de solo lectura: se dice y se da la orden exacta para quitarla.
            Banco e = Banco.Nuevo();
            e.Instalar();
            string json = Path.Combine(e.Juego, Constantes.RutaRegistro);
            File.SetAttributes(json, FileAttributes.ReadOnly);
            try
            {
                Afirmar.Igual(0, e.SinTeclado(out s, "cortafuegos", "--carpeta", e.Juego), "json de solo lectura: " + s);
                Afirmar.Contiene("no he podido apuntarlo en instalacion.json", s, "lo dice");
                Afirmar.Contiene("cortafuegos --carpeta \"" + e.Juego + "\" --quitar", s, "con la orden exacta");
            }
            finally
            {
                File.SetAttributes(json, FileAttributes.Normal);
            }
            Afirmar.Cierto(!e.Registro().CortafuegosRegla, "no quedó apuntada");
        }

        private static void N83()
        {
            string s;
            Banco b = Banco.Nuevo();
            b.Fw.Reglas.Add(ReglaCortafuegos.LaNuestra(b.Exe));
            ReglaCortafuegos aUnPuerto = BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.LasTres);
            aUnPuerto.Nombre = "bloq80";
            aUnPuerto.PuertosLocales = "80";
            ReglaCortafuegos aUnaIp = BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.LasTres);
            aUnaIp.Nombre = "vetado";
            aUnaIp.DireccionesRemotas = "203.0.113.5";
            ReglaCortafuegos aUnaInterfaz = BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.LasTres);
            aUnaInterfaz.Nombre = "wifi";
            aUnaInterfaz.TiposDeInterfaz = "Wireless";
            ReglaCortafuegos[] acotados = { aUnPuerto, aUnaIp, aUnaInterfaz };
            b.Fw.Reglas.AddRange(acotados);
            EstadoCortafuegos e = b.Estado();
            Afirmar.Igual(0, e.Bloqueos.Count, "un bloqueo acotado no cuenta como el del aviso");
            Afirmar.Igual(3, e.BloqueosAcotados.Count, "se cuentan aparte");
            Afirmar.Cierto(e.Abierto && !e.HayQueOfrecer, "con la nuestra bien, abierto");
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("abierto para tus partidas", s, "comprobar: abierto");
            Afirmar.NoContiene("«Cancelar»", s, "sin afirmar de dónde salen");
            Afirmar.NoContiene("ganan a cualquier permiso", s, "ni que ganan a todo");
            Afirmar.Contiene("no las toco", s, "los menciona y dice que no se tocan");
            Afirmar.Contiene("«bloq80»", s, "con su nombre");
            Afirmar.Igual(0, b.SinTeclado(out s, "instalar", "--carpeta", b.Juego), "instalar: " + s);
            Afirmar.Igual(0, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego), "cortafuegos: " + s);
            Afirmar.Igual(0, b.Elevador.Lanzamientos, "no se ofrece quitarlos");
            // Ni siquiera el paso elevado «desbloquear» los quita.
            Afirmar.Igual(OrdenElevada.Hecho, Hijo(b, true, out s, OrdenElevada.Orden, OrdenElevada.Desbloquear, b.Exe), "desbloquear");
            foreach (ReglaCortafuegos r in acotados) Afirmar.Cierto(b.Fw.Tiene(r), "no se toca: " + r.Nombre);
        }

        private static void N84()
        {
            string s;
            Banco b = Banco.Nuevo();
            b.Correr("s\r\n", out s, "instalar", "--carpeta", b.Juego);
            b.Elevador.Rechaza = true;
            Afirmar.Igual(0, b.SinTeclado(out s, "quitar", "--carpeta", b.Juego), "primer quitar: " + s);
            Afirmar.Contiene("sigue puesta porque no has dado permiso", s, "la primera vez");
            Afirmar.Igual(0, b.SinTeclado(out s, "quitar", "--carpeta", b.Juego), "segundo quitar: " + s);
            Afirmar.NoContiene("no la puso esta instalación", s, "no afirma quién la puso");
            Afirmar.Contiene("con el nombre de este instalador", s, "dice que queda una con nuestro nombre");
            Afirmar.Contiene("cortafuegos --carpeta \"" + b.Juego + "\" --quitar", s, "y cómo quitarla");
            Afirmar.Igual(1, b.Estado().Nuestras.Count, "sigue ahí");
        }

        // ---- N72-N76: «ya abierto por otra regla» (ajuste del coordinador, 28-nov-2026) ----

        /// <summary>Una regla de otro que deja entrar al juego (como la de Steam o las del aviso de Windows).</summary>
        private static ReglaCortafuegos Permite(string nombre, string exe, int protocolo, int perfiles)
        {
            return Regla(nombre, exe, Fw.Entrada, Fw.Permitir, true, protocolo, perfiles);
        }

        private static void N72()
        {
            string s;
            // Como en el PC del dueño: una regla en las tres redes.
            Banco b = Banco.Nuevo();
            b.Fw.Reglas.Add(Permite("The Escapists 2", b.Exe, Fw.Tcp, Fw.LasTres));
            Afirmar.Igual(0, b.SinTeclado(out s, "instalar", "--carpeta", b.Juego), "instalar: " + s);
            Afirmar.NoContiene(Textos.PreguntaCortafuegos, s, "no pregunta");
            Afirmar.Igual(0, b.Elevador.Lanzamientos, "no pide permiso");
            Afirmar.Igual(1, b.Fw.Reglas.Count, "no crea la nuestra");
            Afirmar.Contiene(Textos.YaPasaPorOtra(b.Estado()), s, "lo dice en una línea");
            Afirmar.Contiene("ya deja pasar al juego", Textos.YaPasaPorOtra(b.Estado()), "con estas palabras");
            Afirmar.Contiene("«The Escapists 2»", Textos.YaPasaPorOtra(b.Estado()), "con el nombre de la regla");
            Afirmar.Cierto(!b.Registro().CortafuegosRegla, "nada apuntado");
            Afirmar.Igual(0, b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego), "comprobar: " + s);
            Afirmar.Contiene("Cortafuegos de Windows: ya deja pasar al juego por otra regla", s, "comprobar lo dice");
            Afirmar.Contiene("«The Escapists 2»", s, "con el nombre");
            Afirmar.NoContiene("sin abrir", s, "sin decir que está cerrado");

            // Como en el laboratorio: las del aviso de Windows, en minúsculas, solo privada y pública (el dominio no hace falta).
            Banco c = Banco.Nuevo();
            c.Fw.Reglas.Add(Permite("theescapists2", c.Exe.ToLowerInvariant(), Fw.Tcp, Fw.Privada | Fw.Publica));
            c.Fw.Reglas.Add(Permite("theescapists2", c.Exe.ToLowerInvariant(), Fw.Udp, Fw.Privada | Fw.Publica));
            Afirmar.Igual(0, c.SinTeclado(out s, "instalar", "--carpeta", c.Juego), "privada y pública: " + s);
            Afirmar.Igual(0, c.Elevador.Lanzamientos, "privada y pública bastan");
            Afirmar.Contiene("ya deja pasar al juego", s, "lo dice");

            // Repartido en dos reglas (una privada y otra pública, una TCP y otra de cualquier protocolo): se suman.
            Banco d = Banco.Nuevo();
            d.Fw.Reglas.Add(Permite("una", d.Exe, Fw.Tcp, Fw.Privada));
            d.Fw.Reglas.Add(Permite("otra", d.Exe, Fw.Cualquiera, Fw.Publica));
            Afirmar.Igual(0, d.SinTeclado(out s, "instalar", "--carpeta", d.Juego), "sumadas: " + s);
            Afirmar.Igual(0, d.Elevador.Lanzamientos, "las redes se suman entre reglas");
            Afirmar.Contiene("«una»", s, "nombra las reglas");
            Afirmar.Contiene("«otra»", s, "nombra las reglas");
            EstadoCortafuegos e = d.Estado();
            Afirmar.Cierto(e.AbiertoPorOtras && !e.HayQueOfrecer && e.HaceFaltaRegla && !e.Abierto, "estado: abierto por otras, sin la nuestra");
        }

        private static void N73()
        {
            string[] nombres = { "solo privada", "desactivada", "puertos acotados", "direcciones acotadas", "solo UDP", "de salida", "de otro exe" };
            foreach (string caso in nombres)
            {
                Banco b = Banco.Nuevo();
                ReglaCortafuegos r = Permite("The Escapists 2", b.Exe, Fw.Tcp, Fw.LasTres);
                if (caso == "solo privada") r.Perfiles = Fw.Privada;
                else if (caso == "desactivada") r.Activa = false;
                else if (caso == "puertos acotados") r.PuertosLocales = "5055";
                else if (caso == "direcciones acotadas") r.DireccionesRemotas = "LocalSubnet";
                else if (caso == "solo UDP") r.Protocolo = Fw.Udp;
                else if (caso == "de salida") r.Direccion = Fw.Salida;
                else r.Programa = MotorCortafuegos.ExeDe(Mundo.JuegoFalso());
                b.Fw.Reglas.Add(r);
                string s;
                Afirmar.Cierto(!b.Estado().AbiertoPorOtras, caso + ": no cuenta como abierto");
                Afirmar.Igual(0, b.Correr("s\r\n", out s, "instalar", "--carpeta", b.Juego), caso + ": " + s);
                Afirmar.Contiene(Textos.PreguntaCortafuegos, s, caso + ": se pregunta como antes");
                Afirmar.Igual(1, b.Elevador.Lanzamientos, caso + ": con la s, el paso");
                Afirmar.Cierto(b.Estado().Abierto, caso + ": queda la nuestra");
            }
        }

        private static void N74()
        {
            string s;
            Banco b = Banco.Nuevo();
            b.Fw.Reglas.Add(Permite("The Escapists 2", b.Exe, Fw.Tcp, Fw.LasTres));
            ReglaCortafuegos bloqueo = BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.Publica);
            b.Fw.Reglas.Add(bloqueo);
            Afirmar.Cierto(!b.Estado().AbiertoPorOtras && b.Estado().HayQueOfrecer, "con un bloqueo no está abierto");
            Afirmar.Igual(0, b.Correr("s\r\ns\r\n", out s, "instalar", "--carpeta", b.Juego), "instalar: " + s);
            Afirmar.Contiene(Textos.PreguntaCortafuegos, s, "pregunta como antes");
            Afirmar.Contiene(Textos.PreguntaQuitarBloqueos(1), s, "y por el bloqueo aparte");
            Afirmar.NoContiene("ya deja pasar al juego", s, "no dice que ya deja pasar");
            Afirmar.Igual(OrdenElevada.AbrirYDesbloquear, Accion(Ultima(b.Elevador)), "como antes");
            Afirmar.Cierto(b.Estado().Abierto, "abierto");
            Banco c = Banco.Nuevo();
            c.Fw.Reglas.Add(Permite("The Escapists 2", c.Exe, Fw.Tcp, Fw.LasTres));
            c.Fw.Reglas.Add(BloqueoDeWindows(c.Exe, Fw.Tcp, Fw.Publica));
            c.SinTeclado(out s, "comprobar", "--carpeta", c.Juego);
            Afirmar.NoContiene("ya deja pasar al juego", s, "comprobar con bloqueo no dice que ya deja pasar");
            Afirmar.Contiene("1 regla que bloquea", s, "dice el bloqueo");
        }

        private static void N75()
        {
            string s;
            Banco b = Banco.Nuevo();
            ReglaCortafuegos deSteam = Permite("The Escapists 2", b.Exe, Fw.Tcp, Fw.LasTres);
            b.Fw.Reglas.Add(deSteam);
            Afirmar.Igual(0, b.SinTeclado(out s, "instalar", "--carpeta", b.Juego, "--cortafuegos"), "--cortafuegos: " + s);
            Afirmar.Igual(1, b.Elevador.Lanzamientos, "se pidió: un paso de administrador");
            Afirmar.Cierto(b.Estado().NuestraBien != null, "se crea la nuestra");
            Afirmar.Cierto(b.Fw.Tiene(deSteam), "la otra no se toca");
            Afirmar.Cierto(b.Registro().CortafuegosRegla, "apuntada");
            Afirmar.Contiene(Textos.CortafuegosAbierto, s, "lo dice");
        }

        private static void N76()
        {
            string s;
            Banco b = Banco.Nuevo();
            b.Instalar();
            b.Fw.Reglas.Add(Permite("theescapists2", b.Exe.ToLowerInvariant(), Fw.Tcp, Fw.Privada | Fw.Publica));
            Afirmar.Igual(0, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego), "cortafuegos: " + s);
            Afirmar.Igual(0, b.Elevador.Lanzamientos, "no eleva");
            Afirmar.Contiene(Textos.YaPasaPorOtra(b.Estado()), s, "dice que no hace falta");
            Afirmar.Contiene("no hace falta", Textos.YaPasaPorOtra(b.Estado()), "con esas palabras");
            Afirmar.Igual(1, b.Fw.Reglas.Count, "no crea nada");
            // --quitar sigue igual: sin regla nuestra no hay nada que quitar.
            Afirmar.Igual(0, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego, "--quitar"), "--quitar: " + s);
            Afirmar.Contiene(Textos.NoHayReglaQueQuitar, s, "nada que quitar");
            Afirmar.Igual(0, b.Elevador.Lanzamientos, "sin permiso");
        }

        // ---- piezas ----

        private static ReglaCortafuegos Regla(string nombre, string programa, int direccion, int accion, bool activa, int protocolo, int perfiles)
        {
            ReglaCortafuegos r = new ReglaCortafuegos();
            r.Nombre = nombre;
            r.Programa = programa;
            r.Direccion = direccion;
            r.Accion = accion;
            r.Activa = activa;
            r.Protocolo = protocolo;
            r.Perfiles = perfiles;
            r.PuertosLocales = protocolo == Fw.Cualquiera ? null : "*";
            r.DireccionesRemotas = "*";
            return r;
        }

        /// <summary>Como las que deja Windows al pulsar «Cancelar»: nombre y ruta en minúsculas (MEDIDO en las de otros programas de
        /// este PC el 28-nov-2026; del juego no hay ninguna).</summary>
        private static ReglaCortafuegos BloqueoDeWindows(string exe, int protocolo, int perfiles)
        {
            return Regla("theescapists2", exe.ToLowerInvariant(), Fw.Entrada, Fw.Bloquear, true, protocolo, perfiles);
        }

        private static string Ultima(ElevadorFalso e)
        {
            return e.Lineas[e.Lineas.Count - 1];
        }

        private static string Accion(string linea)
        {
            string[] a = Argv.Partir(linea);
            return a.Length > 1 ? a[1] : "";
        }

        // ---- N54 ----

        private static void N54()
        {
            string exe = "D:\\Juegos\\The Escapists 2\\TheEscapists2.exe";
            EstadoCortafuegos e = EstadoCortafuegos.Analizar(exe, new List<ReglaCortafuegos>());
            Afirmar.Cierto(e.HaceFaltaRegla && !e.Abierto && e.HayQueOfrecer && e.Bloqueos.Count == 0 && e.Error == null, "sin reglas hace falta la nuestra");

            ReglaCortafuegos nuestra = ReglaCortafuegos.LaNuestra(exe);
            Afirmar.Igual(Constantes.NombreReglaCortafuegos, nuestra.Nombre, "nombre fijo");
            Afirmar.Igual(exe, nuestra.Programa, "programa: el exe del juego");
            Afirmar.Igual(Fw.Entrada, nuestra.Direccion, "lo que llega");
            Afirmar.Igual(Fw.Permitir, nuestra.Accion, "permite");
            Afirmar.Cierto(nuestra.Activa, "activa");
            Afirmar.Igual(Fw.Tcp, nuestra.Protocolo, "solo TCP");
            Afirmar.Igual(Fw.LasTres, nuestra.Perfiles & Fw.LasTres, "las tres clases de red");
            Afirmar.Cierto(nuestra.PuertosLocales == null || nuestra.PuertosLocales == "*", "sin atar a un puerto");
            Afirmar.Cierto(nuestra.DireccionesRemotas == null || nuestra.DireccionesRemotas == "*", "desde cualquier dirección");
            Afirmar.Contiene("Escapists 2 LAN", nuestra.Descripcion, "la descripción dice quién la creó");
            Afirmar.Contiene("cortafuegos --quitar", nuestra.Descripcion, "y cómo se quita");
            Afirmar.Igual(0, EstadoCortafuegos.Problemas(nuestra).Count, "la nuestra no tiene problemas");

            e = EstadoCortafuegos.Analizar(exe, new ReglaCortafuegos[] { nuestra });
            Afirmar.Cierto(e.Abierto && !e.HaceFaltaRegla && !e.HayQueOfrecer && e.NuestraBien != null, "con la nuestra bien, abierto");

            // Windows guarda a veces la ruta en minúsculas o con variables de entorno: es el mismo programa.
            ReglaCortafuegos minus = nuestra.Copia();
            minus.Programa = exe.ToLowerInvariant();
            Afirmar.Cierto(EstadoCortafuegos.Analizar(exe, new ReglaCortafuegos[] { minus }).Abierto, "ruta en minúsculas");
            string unidad = Environment.GetEnvironmentVariable("SystemDrive");
            Afirmar.Cierto(EstadoCortafuegos.MismoPrograma("%SystemDrive%\\Juegos\\a.exe", unidad + "\\JUEGOS\\A.EXE"), "con variable de entorno");
            Afirmar.Cierto(!EstadoCortafuegos.MismoPrograma(exe, "D:\\Juegos\\Otro\\TheEscapists2.exe"), "otra carpeta no");
            Afirmar.Cierto(!EstadoCortafuegos.MismoPrograma(null, exe) && !EstadoCortafuegos.MismoPrograma("", exe), "sin programa no");
            Afirmar.Cierto(!EstadoCortafuegos.MismoPrograma("C:\\a<>|.exe", exe), "una ruta imposible no rompe nada");

            // Nuestra regla, mal de cada forma.
            Dictionary<ProblemaRegla, ReglaCortafuegos> malas = new Dictionary<ProblemaRegla, ReglaCortafuegos>();
            ReglaCortafuegos m;
            m = nuestra.Copia(); m.Activa = false; malas[ProblemaRegla.Desactivada] = m;
            m = nuestra.Copia(); m.Accion = Fw.Bloquear; malas[ProblemaRegla.Bloquea] = m;
            m = nuestra.Copia(); m.Direccion = Fw.Salida; malas[ProblemaRegla.NoEsDeEntrada] = m;
            m = nuestra.Copia(); m.Protocolo = Fw.Udp; malas[ProblemaRegla.OtroTipoDeConexion] = m;
            m = nuestra.Copia(); m.Perfiles = Fw.Privada; malas[ProblemaRegla.NoTodasLasRedes] = m;
            m = nuestra.Copia(); m.PuertosLocales = "5055"; malas[ProblemaRegla.SoloAlgunosPuertos] = m;
            m = nuestra.Copia(); m.DireccionesRemotas = "LocalSubnet"; malas[ProblemaRegla.SoloAlgunasDirecciones] = m;
            foreach (KeyValuePair<ProblemaRegla, ReglaCortafuegos> kv in malas)
            {
                EstadoCortafuegos x = EstadoCortafuegos.Analizar(exe, new ReglaCortafuegos[] { kv.Value });
                Afirmar.Cierto(x.NuestraBien == null && x.Nuestras.Count == 1 && x.HaceFaltaRegla && x.HayQueOfrecer && !x.Abierto, "mal por " + kv.Key);
                Afirmar.Cierto(EstadoCortafuegos.Problemas(kv.Value).Contains(kv.Key), "se ve el problema " + kv.Key);
                Afirmar.Igual(1, EstadoCortafuegos.Problemas(kv.Value).Count, "solo ese problema: " + kv.Key);
            }
            // Las tres redes con el valor «todas» de Windows también valen.
            m = nuestra.Copia();
            m.Perfiles = Fw.Todas;
            Afirmar.Igual(0, EstadoCortafuegos.Problemas(m).Count, "perfiles = todas");
            m.Perfiles = Fw.Privada | Fw.Publica;
            Afirmar.Cierto(EstadoCortafuegos.Problemas(m).Contains(ProblemaRegla.NoTodasLasRedes), "privadas y públicas sin la de dominio no son todas");

            // La nuestra, pero de otro exe.
            ReglaCortafuegos otra = ReglaCortafuegos.LaNuestra("E:\\Otra\\TheEscapists2.exe");
            e = EstadoCortafuegos.Analizar(exe, new ReglaCortafuegos[] { otra });
            Afirmar.Cierto(e.Nuestras.Count == 0 && e.NuestrasDeOtroPrograma.Count == 1 && e.HaceFaltaRegla, "la de otro exe no cuenta para este");

            // Bloqueos: solo los de lo que llega, activos, de este exe y de TCP o cualquier protocolo.
            ReglaCortafuegos bTcp = BloqueoDeWindows(exe, Fw.Tcp, Fw.Publica);
            ReglaCortafuegos bCualquiera = BloqueoDeWindows(exe, Fw.Cualquiera, Fw.Privada);
            ReglaCortafuegos bUdp = BloqueoDeWindows(exe, Fw.Udp, Fw.Publica);
            ReglaCortafuegos bSalida = BloqueoDeWindows(exe, Fw.Tcp, Fw.Publica);
            bSalida.Direccion = Fw.Salida;
            ReglaCortafuegos bInactiva = BloqueoDeWindows(exe, Fw.Tcp, Fw.Publica);
            bInactiva.Activa = false;
            ReglaCortafuegos bOtro = BloqueoDeWindows("E:\\Otra\\TheEscapists2.exe", Fw.Tcp, Fw.Publica);
            e = EstadoCortafuegos.Analizar(exe, new ReglaCortafuegos[] { nuestra, bTcp, bCualquiera, bUdp, bSalida, bInactiva, bOtro });
            Afirmar.Igual(2, e.Bloqueos.Count, "bloqueos que cuentan: " + string.Join(" | ", e.Bloqueos.ConvertAll(delegate(ReglaCortafuegos r) { return r.ToString(); }).ToArray()));
            Afirmar.Cierto(e.Bloqueos.Exists(delegate(ReglaCortafuegos r) { return r.MismaQue(bTcp); }), "el de TCP");
            Afirmar.Cierto(e.Bloqueos.Exists(delegate(ReglaCortafuegos r) { return r.MismaQue(bCualquiera); }), "el de cualquier protocolo");
            Afirmar.Cierto(!e.Abierto && e.HayQueOfrecer && !e.HaceFaltaRegla, "un bloqueo gana a nuestra regla");

            // Otras reglas que ya dejan entrar (por ejemplo, la que pone Steam): se cuentan aparte, no son la nuestra.
            ReglaCortafuegos deSteam = Regla("The Escapists 2", exe, Fw.Entrada, Fw.Permitir, true, Fw.Tcp, Fw.LasTres);
            ReglaCortafuegos deSteamUdp = Regla("The Escapists 2", exe, Fw.Entrada, Fw.Permitir, true, Fw.Udp, Fw.LasTres);
            e = EstadoCortafuegos.Analizar(exe, new ReglaCortafuegos[] { deSteam, deSteamUdp });
            Afirmar.Igual(1, e.OtrasQuePermiten.Count, "otras que dejan entrar (solo la que vale para el juego)");
            Afirmar.Cierto(e.HaceFaltaRegla, "HaceFaltaRegla habla solo de la nuestra (si se ofrece lo decide HayQueOfrecer: N72)");

            // Interesa: lo que el lector de verdad se queda de las ~1100 reglas de Windows.
            Afirmar.Cierto(EstadoCortafuegos.Interesa(Constantes.NombreReglaCortafuegos, "E:\\x.exe", exe), "por nombre");
            Afirmar.Cierto(EstadoCortafuegos.Interesa("x", exe.ToUpperInvariant(), exe), "por programa");
            Afirmar.Cierto(!EstadoCortafuegos.Interesa("x", "E:\\y.exe", exe), "ni nombre ni programa");
            Afirmar.Cierto(!EstadoCortafuegos.Interesa(null, null, exe), "regla sin nada");
        }

        // ---- N55 ----

        private static void N55()
        {
            Banco b = Banco.Nuevo();
            List<string> antes = Mundo.Foto(b.Juego, true);
            string s;
            Afirmar.Igual(0, b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego), "comprobar sin regla: " + s);
            Afirmar.Contiene("Cortafuegos de Windows: sin abrir", s, "sin regla");
            Afirmar.Contiene("Escapists-2-LAN-Instalar.exe cortafuegos --carpeta \"" + b.Juego + "\"", s, "dice qué orden escribir (con la carpeta que dio)");

            b.Fw.Reglas.Add(ReglaCortafuegos.LaNuestra(b.Exe));
            Afirmar.Igual(0, b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego), "comprobar con la regla: " + s);
            Afirmar.Contiene("Cortafuegos de Windows: abierto", s, "con la regla bien");

            b.Fw.Reglas[0].Activa = false;
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("está, pero está desactivada", s, "desactivada");

            b.Fw.Reglas[0].Activa = true;
            b.Fw.Reglas[0].Perfiles = Fw.Privada;
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("solo vale en redes privadas", s, "solo red privada");
            Afirmar.NoContiene("perfil", s.ToLowerInvariant(), "sin la palabra perfil");
            Afirmar.NoContiene("TCP", s, "sin la palabra TCP");

            b.Fw.Reglas.Clear();
            string otroJuego = Mundo.JuegoFalso();
            b.Fw.Reglas.Add(ReglaCortafuegos.LaNuestra(MotorCortafuegos.ExeDe(otroJuego)));
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("es para otra", s, "regla de otro exe");
            Afirmar.Contiene(otroJuego, s, "dice de cuál");

            b.Fw.Reglas.Clear();
            b.Fw.Reglas.Add(ReglaCortafuegos.LaNuestra(b.Exe));
            b.Fw.Reglas.Add(BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.Publica));
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("1 regla que bloquea a The Escapists 2 en redes públicas", s, "bloqueo");
            Afirmar.Contiene("«Cancelar»", s, "dice de dónde sale");
            Afirmar.NoContiene("Cortafuegos de Windows: abierto", s, "con un bloqueo no se dice «abierto»");
            Afirmar.Contiene("está bien, pero hay reglas que la bloquean", s, "dice que la nuestra está bien pero bloqueada");

            // Otra regla que deja entrar pero NO cubre privada y pública (solo privada). Antes del ajuste del 28-nov era una de las
            // tres redes y se ofrecía la nuestra igual; ahora ese caso ya deja pasar y no se ofrece (N72).
            b.Fw.Reglas.Clear();
            b.Fw.Reglas.Add(Regla("The Escapists 2", b.Exe, Fw.Entrada, Fw.Permitir, true, Fw.Tcp, Fw.Privada));
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("Otras reglas que no puso este instalador ya dejan entrar", s, "la otra regla se menciona");
            Afirmar.Contiene("la regla de este instalador no está", s, "y no se dice «sin abrir» cuando otra regla ya deja entrar");
            Afirmar.NoContiene("sin abrir", s, "sin contradecirse");
            // Al instalar se ofrece la nuestra, pero antes se dice que hay otra.
            Banco st = Banco.Nuevo();
            st.Fw.Reglas.Add(Regla("The Escapists 2", st.Exe, Fw.Entrada, Fw.Permitir, true, Fw.Tcp, Fw.Privada));
            st.Correr("", out s, "instalar", "--carpeta", st.Juego);
            Afirmar.Cierto(s.IndexOf(Textos.OtrasPermiten(st.Estado()), StringComparison.Ordinal) >= 0
                && s.IndexOf(Textos.OtrasPermiten(st.Estado()), StringComparison.Ordinal) < s.IndexOf(Textos.PreguntaCortafuegos, StringComparison.Ordinal),
                "la otra regla se dice antes de la pregunta: " + s);

            b.Fw.FallaAlLeer = true;
            Afirmar.Igual(0, b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego), "comprobar con el cortafuegos ilegible: " + s);
            Afirmar.Contiene("Cortafuegos de Windows: no he podido mirarlo", s, "ilegible");

            Afirmar.Igual(0, b.Elevador.Lanzamientos, "comprobar nunca pide permiso de administrador");
            Afirmar.Igual(0, b.Fw.Escrituras, "comprobar nunca cambia el cortafuegos");
            Afirmar.MismaFoto(antes, Mundo.Foto(b.Juego, true), "comprobar solo lee");

            // En una carpeta que no es el juego, ni se mira.
            string noJuego = Mundo.CarpetaNueva("nojuego");
            int lecturas = b.Fw.Lecturas;
            Afirmar.Igual(1, b.SinTeclado(out s, "comprobar", "--carpeta", noJuego), "no es el juego");
            Afirmar.Igual(lecturas, b.Fw.Lecturas, "no se lee el cortafuegos para una carpeta que no es el juego");
        }

        // ---- N56 ----

        private static void N56()
        {
            string[] respuestas = { "s\r\n", "  S \r\n", "n\r\n", "\r\n", "", "sí\r\n", "si\r\n", "no\r\n" };
            bool[] abre = { true, true, false, false, false, false, false, false };
            for (int i = 0; i < respuestas.Length; i++)
            {
                string que = "respuesta «" + respuestas[i].Trim() + "»";
                Banco b = Banco.Nuevo();
                string s;
                Afirmar.Igual(0, b.Correr(respuestas[i], out s, "instalar", "--carpeta", b.Juego), que + ": " + s);
                Afirmar.Existe(Path.Combine(b.Juego, Constantes.RutaMod), que + ": el mod se instala igual");
                Afirmar.Contiene(Textos.PreguntaCortafuegos, s, que + ": hace la pregunta");
                Afirmar.Contiene("[s/N]", Textos.PreguntaCortafuegos, "por defecto no");
                Afirmar.Contiene("Solo hace falta si vas a CREAR partidas", Textos.PreguntaCortafuegos, "dice cuándo hace falta");
                Afirmar.Contiene("Windows te pedirá permiso de administrador", Textos.PreguntaCortafuegos, "avisa del permiso");
                if (abre[i])
                {
                    Afirmar.Igual(1, b.Elevador.Lanzamientos, que + ": un solo paso de administrador");
                    Afirmar.Igual(OrdenElevada.Abrir, Accion(Ultima(b.Elevador)), que + ": la orden");
                    Afirmar.Cierto(b.Estado().Abierto, que + ": abierto");
                    Afirmar.Contiene(Textos.CortafuegosAbierto, s, que + ": lo dice");
                    Afirmar.Cierto(b.Registro().CortafuegosRegla, que + ": queda apuntado en instalacion.json");
                }
                else
                {
                    Afirmar.Igual(0, b.Elevador.Lanzamientos, que + ": sin pedir permiso");
                    Afirmar.Igual(0, b.Fw.Reglas.Count, que + ": sin reglas");
                    Afirmar.Contiene("No he tocado el cortafuegos de Windows", s, que + ": lo dice");
                    Afirmar.Cierto(!b.Registro().CortafuegosRegla, que + ": nada apuntado");
                }
            }
        }

        // ---- N57 ----

        private static void N57()
        {
            string s;
            // Ya abierto: ni pregunta (la entrada prohibida lo demuestra) ni pide permiso.
            Banco b = Banco.Nuevo();
            b.Fw.Reglas.Add(ReglaCortafuegos.LaNuestra(b.Exe));
            Afirmar.Igual(0, b.SinTeclado(out s, "instalar", "--carpeta", b.Juego), "ya abierto: " + s);
            Afirmar.Contiene(Textos.CortafuegosYaAbierto, s, "lo dice");
            Afirmar.Igual(0, b.Elevador.Lanzamientos, "sin permiso");
            Afirmar.Cierto(!b.Registro().CortafuegosRegla, "una regla que ya estaba no se apunta como puesta por esta instalación");

            // No se puede leer: lo dice y no pregunta.
            Banco c = Banco.Nuevo();
            c.Fw.FallaAlLeer = true;
            Afirmar.Igual(0, c.SinTeclado(out s, "instalar", "--carpeta", c.Juego), "ilegible: " + s);
            Afirmar.Contiene("No he podido mirar el cortafuegos de Windows", s, "lo dice");
            Afirmar.Igual(0, c.Elevador.Lanzamientos, "sin permiso");

            // La instalación no acabó bien (BepInEx de 64 bits): ni se mira el cortafuegos.
            Banco d = Banco.Nuevo();
            Mundo.PonerBepInExAjeno(d.Juego, "5.4.23.6", Pe.Maquina64, "BepInEx.dll");
            Afirmar.Igual(1, d.SinTeclado(out s, "instalar", "--carpeta", d.Juego), "64 bits: " + s);
            Afirmar.Igual(0, d.Fw.Lecturas, "sin instalación no se lee el cortafuegos");
            // Y con el juego abierto tampoco.
            Banco a = Banco.Nuevo();
            ((ProcesosFalsos)a.Entorno.Procesos).Abierto = true;
            Afirmar.Igual(1, a.SinTeclado(out s, "instalar", "--carpeta", a.Juego), "juego abierto: " + s);
            Afirmar.Igual(0, a.Fw.Lecturas, "con el juego abierto no se lee el cortafuegos");

            // «Ya estaba todo instalado» sin la regla: sí se ofrece.
            Banco y = Banco.Nuevo();
            y.Instalar();
            Afirmar.Igual(0, y.Correr("", out s, "instalar", "--carpeta", y.Juego), "repetir: " + s);
            Afirmar.Contiene("Ya estaba todo instalado", s, "nada que instalar");
            Afirmar.Contiene(Textos.PreguntaCortafuegos, s, "pero se ofrece el cortafuegos");
            Afirmar.Igual(0, y.Elevador.Lanzamientos, "entrada cerrada: no");
        }

        // ---- N58 ----

        private static void N58()
        {
            string s;
            Banco b = Banco.Nuevo();
            Afirmar.Igual(0, b.SinTeclado(out s, "instalar", "--carpeta", b.Juego, "--cortafuegos"), "--cortafuegos: " + s);
            Afirmar.NoContiene(Textos.PreguntaCortafuegos, s, "--cortafuegos no pregunta");
            Afirmar.Contiene(Textos.AvisoPermiso, s, "pero avisa del permiso de Windows");
            Afirmar.Igual(1, b.Elevador.Lanzamientos, "--cortafuegos pide el permiso");
            Afirmar.Cierto(b.Estado().Abierto, "--cortafuegos abre");

            Banco c = Banco.Nuevo();
            Afirmar.Igual(0, c.SinTeclado(out s, "instalar", "--carpeta=" + c.Juego, "--sin-cortafuegos"), "--sin-cortafuegos: " + s);
            Afirmar.Existe(Path.Combine(c.Juego, Constantes.RutaMod), "instala");
            Afirmar.Igual(0, c.Fw.Lecturas, "--sin-cortafuegos ni lo mira");
            Afirmar.Igual(0, c.Elevador.Lanzamientos, "--sin-cortafuegos no pide permiso");
            Afirmar.NoContiene("cortafuegos", s.ToLowerInvariant(), "--sin-cortafuegos no habla del cortafuegos");

            Banco d = Banco.Nuevo();
            List<string> antes = Mundo.Foto(d.Juego, true);
            Afirmar.Igual(1, d.SinTeclado(out s, "instalar", "--carpeta", d.Juego, "--cortafuegos", "--sin-cortafuegos"), "las dos: " + s);
            Afirmar.Contiene("no van juntas", s, "lo dice");
            Afirmar.MismaFoto(antes, Mundo.Foto(d.Juego, true), "las dos juntas no instalan nada");
            string[][] malas =
            {
                new string[] { "comprobar", "--carpeta", d.Juego, "--cortafuegos" },
                new string[] { "quitar", "--carpeta", d.Juego, "--sin-cortafuegos" },
                new string[] { "instalar", "--carpeta", d.Juego, "--quitar" },
                new string[] { "cortafuegos", "--carpeta", d.Juego, "--borrar-ajustes" },
                new string[] { "cortafuegos", "--carpeta", d.Juego, "--cortafuegos" },
                new string[] { "cortafuegos", "--carpeta", d.Juego, "--quitar-bloqueos" }
            };
            foreach (string[] m in malas)
                Afirmar.Igual(1, d.SinTeclado(out s, m), "opción fuera de sitio: " + string.Join(" ", m) + ": " + s);
            Afirmar.MismaFoto(antes, Mundo.Foto(d.Juego, true), "ninguna opción fuera de sitio cambia nada");
            Afirmar.Igual(0, d.Fw.Lecturas + d.Elevador.Lanzamientos, "ni se mira el cortafuegos");

            Afirmar.Igual(0, d.SinTeclado(out s, "--ayuda"), "ayuda");
            Afirmar.Contiene("--sin-cortafuegos", s, "la ayuda lista --sin-cortafuegos");
            Afirmar.Contiene("cortafuegos [--carpeta <ruta>] [--quitar]", s, "la ayuda lista la orden cortafuegos");
            Afirmar.NoContiene(OrdenElevada.Orden, s, "la orden interna no sale en la ayuda");
            Afirmar.Contiene("cortafuegos", Textos.OrdenDesconocida("x"), "la orden desconocida lista cortafuegos");
        }

        // ---- N59 ----

        private static void N59()
        {
            string[] casos = { "desactivada", "solo privada", "de otro exe" };
            foreach (string caso in casos)
            {
                Banco b = Banco.Nuevo();
                ReglaCortafuegos mala = ReglaCortafuegos.LaNuestra(b.Exe);
                ReglaCortafuegos ajena = null;
                if (caso == "desactivada") mala.Activa = false;
                else if (caso == "solo privada") mala.Perfiles = Fw.Privada;
                else
                {
                    ajena = ReglaCortafuegos.LaNuestra(MotorCortafuegos.ExeDe(Mundo.JuegoFalso()));
                    mala = null;
                }
                if (mala != null) b.Fw.Reglas.Add(mala);
                if (ajena != null) b.Fw.Reglas.Add(ajena);
                string s;
                Afirmar.Igual(0, b.Correr("s\r\n", out s, "instalar", "--carpeta", b.Juego), caso + ": " + s);
                Afirmar.Contiene(Textos.PreguntaCortafuegos, s, caso + ": se ofrece");
                Afirmar.Igual(1, b.Elevador.Lanzamientos, caso + ": un paso de administrador");
                EstadoCortafuegos e = b.Estado();
                Afirmar.Cierto(e.Abierto, caso + ": queda abierto");
                Afirmar.Igual(1, e.Nuestras.Count, caso + ": queda una sola regla nuestra para este exe");
                if (mala != null) Afirmar.Cierto(!b.Fw.Tiene(mala), caso + ": la mala se quitó");
                if (ajena != null) Afirmar.Cierto(b.Fw.Tiene(ajena), caso + ": la del otro exe no se toca");
            }
        }

        // ---- N60 ----

        private static void N60()
        {
            Banco b = Banco.Nuevo();
            string otroExe = MotorCortafuegos.ExeDe(Mundo.JuegoFalso());
            ReglaCortafuegos bTcp = BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.Publica);
            ReglaCortafuegos bCualquiera = BloqueoDeWindows(b.Exe, Fw.Cualquiera, Fw.Privada);
            ReglaCortafuegos bUdp = BloqueoDeWindows(b.Exe, Fw.Udp, Fw.Publica);
            ReglaCortafuegos bSalida = BloqueoDeWindows(b.Exe, Fw.Tcp, Fw.Publica);
            bSalida.Direccion = Fw.Salida;
            ReglaCortafuegos bOtro = BloqueoDeWindows(otroExe, Fw.Tcp, Fw.Publica);
            ReglaCortafuegos permite = Regla("theescapists2", b.Exe.ToLowerInvariant(), Fw.Entrada, Fw.Permitir, true, Fw.Tcp, Fw.Privada);
            ReglaCortafuegos[] intocables = { bUdp, bSalida, bOtro, permite };
            b.Fw.Reglas.AddRange(new ReglaCortafuegos[] { bTcp, bCualquiera, bUdp, bSalida, bOtro, permite });
            string s;
            b.SinTeclado(out s, "comprobar", "--carpeta", b.Juego);
            Afirmar.Contiene("2 reglas que bloquean", s, "comprobar cuenta los dos bloqueos que tocan");

            // Sí a abrir, no a quitar los bloqueos: solo se pone la regla y se avisa de que siguen.
            Afirmar.Igual(0, b.Correr("s\r\nn\r\n", out s, "instalar", "--carpeta", b.Juego), "s y n: " + s);
            Afirmar.Contiene("2 reglas que bloquean", s, "al ofrecer lo dice");
            Afirmar.Contiene(Textos.PreguntaQuitarBloqueos(2), s, "pregunta aparte por los bloqueos");
            Afirmar.Igual(1, b.Elevador.Lanzamientos, "un paso");
            Afirmar.Igual(OrdenElevada.Abrir, Accion(Ultima(b.Elevador)), "sin quitar bloqueos");
            Afirmar.Cierto(b.Fw.Tiene(bTcp) && b.Fw.Tiene(bCualquiera), "los bloqueos siguen");
            Afirmar.Cierto(b.Estado().NuestraBien != null && !b.Estado().Abierto, "regla puesta pero bloqueada");
            Afirmar.Contiene("Ojo: Windows tiene 2 reglas que bloquean", s, "avisa de que siguen");
            Afirmar.Igual(0, b.Registro().BloqueosQuitados.Count, "nada apuntado como quitado");

            // Después, la orden cortafuegos: la regla ya está, solo pregunta por los bloqueos.
            Afirmar.Igual(0, b.Correr("s\r\n", out s, "cortafuegos", "--carpeta", b.Juego), "cortafuegos y s: " + s);
            Afirmar.NoContiene(Textos.PreguntaCortafuegos, s, "no vuelve a preguntar por la regla");
            Afirmar.Contiene(Textos.PreguntaQuitarBloqueos(2), s, "pregunta por los bloqueos");
            Afirmar.Igual(OrdenElevada.Desbloquear, Accion(Ultima(b.Elevador)), "solo desbloquear");
            Afirmar.Cierto(!b.Fw.Tiene(bTcp) && !b.Fw.Tiene(bCualquiera), "los dos bloqueos que tocaban se quitaron");
            foreach (ReglaCortafuegos r in intocables) Afirmar.Cierto(b.Fw.Tiene(r), "no se toca: " + r);
            Afirmar.Cierto(b.Estado().Abierto, "ahora sí, abierto");
            Afirmar.Contiene(Textos.BloqueosQuitados(2), s, "dice cuántas quitó");
            RegistroInstalacion reg = b.Registro();
            Afirmar.Igual(2, reg.BloqueosQuitados.Count, "apunta en instalacion.json las que quitó");
            Afirmar.Contiene("theescapists2", reg.BloqueosQuitados[0], "con su nombre");

            // Instalación nueva con sí y sí: un solo paso que abre y desbloquea.
            Banco c = Banco.Nuevo();
            c.Fw.Reglas.Add(BloqueoDeWindows(c.Exe, Fw.Tcp, Fw.Publica));
            Afirmar.Igual(0, c.Correr("s\r\ns\r\n", out s, "instalar", "--carpeta", c.Juego), "s y s: " + s);
            Afirmar.Igual(1, c.Elevador.Lanzamientos, "un solo aviso de administrador");
            Afirmar.Igual(OrdenElevada.AbrirYDesbloquear, Accion(Ultima(c.Elevador)), "abre y desbloquea");
            Afirmar.Cierto(c.Estado().Abierto, "abierto");

            // Con --cortafuegos, la pregunta de los bloqueos se sigue haciendo (entrada cerrada: no).
            Banco d = Banco.Nuevo();
            d.Fw.Reglas.Add(BloqueoDeWindows(d.Exe, Fw.Tcp, Fw.Publica));
            Afirmar.Igual(0, d.Correr("", out s, "instalar", "--carpeta", d.Juego, "--cortafuegos"), "--cortafuegos con bloqueo: " + s);
            Afirmar.Contiene(Textos.PreguntaQuitarBloqueos(1), s, "--cortafuegos no responde por los bloqueos");
            Afirmar.Igual(OrdenElevada.Abrir, Accion(Ultima(d.Elevador)), "solo abre");
            Afirmar.Igual(1, d.Estado().Bloqueos.Count, "el bloqueo sigue");

            // Nuestra regla cambiada a «bloquear» (a mano en wf.msc) también es un bloqueo: sin el sí aparte no se quita.
            Banco f = Banco.Nuevo();
            ReglaCortafuegos nuestraQueBloquea = ReglaCortafuegos.LaNuestra(f.Exe);
            nuestraQueBloquea.Accion = Fw.Bloquear;
            f.Fw.Reglas.Add(nuestraQueBloquea);
            Afirmar.Igual(0, f.Correr("s\r\nn\r\n", out s, "instalar", "--carpeta", f.Juego), "nuestra que bloquea, s y n: " + s);
            Afirmar.Cierto(f.Fw.Tiene(nuestraQueBloquea), "sin el sí aparte, la que bloquea se queda aunque lleve nuestro nombre");
            Afirmar.Cierto(f.Estado().NuestraBien != null, "la buena se pone");
            Afirmar.Igual(0, f.Registro().BloqueosQuitados.Count, "nada apuntado como quitado");
            Afirmar.NoContiene(Textos.BloqueosQuitados(1), s, "no dice que quitó nada");
            Afirmar.NoContiene(Textos.CortafuegosAbierto, s, "no dice que ya pueden entrar mientras algo bloquea");
            Afirmar.Contiene(Textos.ReglaPuestaPeroBloqueada, s, "dice que la puso pero que sigue bloqueado");
            Afirmar.Igual(0, f.Correr("s\r\n", out s, "cortafuegos", "--carpeta", f.Juego), "y con el sí aparte: " + s);
            Afirmar.Cierto(!f.Fw.Tiene(nuestraQueBloquea) && f.Estado().Abierto, "se quita y queda abierto");

            // S2 (verificación del 28-nov): abrir no quita NUNCA una regla nuestra que bloquea, sea UDP, de salida o desactivada.
            foreach (string caso in new string[] { "UDP", "de salida", "desactivada" })
            {
                Banco g = Banco.Nuevo();
                ReglaCortafuegos nb = ReglaCortafuegos.LaNuestra(g.Exe);
                nb.Accion = Fw.Bloquear;
                if (caso == "UDP") nb.Protocolo = Fw.Udp;
                else if (caso == "de salida") nb.Direccion = Fw.Salida;
                else nb.Activa = false;
                g.Fw.Reglas.Add(nb);
                Afirmar.Igual(0, g.Correr("s\r\nn\r\n", out s, "instalar", "--carpeta", g.Juego), "nuestra que bloquea " + caso + ": " + s);
                Afirmar.Igual(OrdenElevada.Abrir, Accion(Ultima(g.Elevador)), caso + ": se abre");
                Afirmar.Cierto(g.Fw.Tiene(nb), caso + ": abrir no quita una regla que bloquea");
                Afirmar.Cierto(g.Estado().NuestraBien != null, caso + ": la buena se pone");
                Afirmar.Igual(0, g.Registro().BloqueosQuitados.Count, caso + ": nada apuntado como quitado");
            }

            // Solo bloqueos y la respuesta es no: ni se pide permiso.
            Banco e = Banco.Nuevo();
            e.Instalar();
            e.Fw.Reglas.Add(ReglaCortafuegos.LaNuestra(e.Exe));
            e.Fw.Reglas.Add(BloqueoDeWindows(e.Exe, Fw.Tcp, Fw.Publica));
            Afirmar.Igual(1, e.Correr("n\r\n", out s, "cortafuegos", "--carpeta", e.Juego), "solo bloqueos y no: " + s);
            Afirmar.Igual(0, e.Elevador.Lanzamientos, "sin permiso");
        }

        // ---- N61 ----

        private static void N61()
        {
            Banco b = Banco.Nuevo();
            b.Elevador.Rechaza = true;
            string s;
            Afirmar.Igual(0, b.Correr("s\r\n", out s, "instalar", "--carpeta", b.Juego), "instalar con el permiso rechazado: " + s);
            Afirmar.Existe(Path.Combine(b.Juego, Constantes.RutaMod), "el mod se queda instalado");
            Afirmar.Contiene("No has dado permiso de administrador", s, "lo dice");
            Afirmar.Contiene("El mod sí está instalado", s, "y que el mod sí");
            Afirmar.Igual(0, b.Fw.Reglas.Count, "el cortafuegos igual");
            Afirmar.Cierto(!b.Registro().CortafuegosRegla, "nada apuntado");

            Afirmar.Igual(1, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego), "orden cortafuegos con el permiso rechazado: " + s);
            Afirmar.Contiene("No has dado permiso de administrador", s, "lo dice");
            Afirmar.Igual(0, b.Fw.Reglas.Count, "el cortafuegos igual");
        }

        // ---- N62 ----

        private static void N62()
        {
            string s;
            Banco b = Banco.Nuevo();
            List<string> original = Mundo.Foto(b.Juego, true);
            Afirmar.Igual(0, b.Correr("s\r\n", out s, "instalar", "--carpeta", b.Juego), "instalar: " + s);
            Afirmar.Cierto(b.Registro().CortafuegosRegla, "regla apuntada");
            Afirmar.Igual(0, b.SinTeclado(out s, "quitar", "--carpeta", b.Juego), "quitar: " + s);
            Afirmar.Igual(2, b.Elevador.Lanzamientos, "un paso de administrador al quitar");
            Afirmar.Igual(OrdenElevada.Cerrar, Accion(Ultima(b.Elevador)), "la orden");
            Afirmar.Igual(0, b.Estado().Nuestras.Count, "la regla se quitó");
            Afirmar.Contiene(Textos.ReglaQuitada, s, "lo dice");
            Afirmar.MismaFoto(original, Mundo.Foto(b.Juego, true), "la carpeta queda como estaba");

            // Permiso rechazado al quitar: el mod se quita igual y se dice cómo quitar la regla.
            Banco c = Banco.Nuevo();
            List<string> original2 = Mundo.Foto(c.Juego, true);
            c.Correr("s\r\n", out s, "instalar", "--carpeta", c.Juego);
            c.Elevador.Rechaza = true;
            Afirmar.Igual(0, c.SinTeclado(out s, "quitar", "--carpeta", c.Juego), "quitar con el permiso rechazado: " + s);
            Afirmar.MismaFoto(original2, Mundo.Foto(c.Juego, true), "la desinstalación termina igual");
            Afirmar.Igual(1, c.Estado().Nuestras.Count, "la regla sigue");
            Afirmar.Contiene("sigue puesta porque no has dado permiso de administrador", s, "lo dice");
            Afirmar.Contiene("cortafuegos --carpeta \"" + c.Juego + "\" --quitar", s, "dice la orden para quitarla");
            Afirmar.Contiene("wf.msc", s, "y cómo a mano");
            // Y esa orden la quita después.
            c.Elevador.Rechaza = false;
            Afirmar.Igual(0, c.SinTeclado(out s, "cortafuegos", "--carpeta", c.Juego, "--quitar"), "cortafuegos --quitar tras desinstalar: " + s);
            Afirmar.Igual(0, c.Estado().Nuestras.Count, "quitada");
            Afirmar.MismaFoto(original2, Mundo.Foto(c.Juego, true), "sin instalacion.json no se crea nada");

            // Bloqueos quitados al instalar: al desinstalar no se recrean y se dice.
            Banco d = Banco.Nuevo();
            d.Fw.Reglas.Add(BloqueoDeWindows(d.Exe, Fw.Tcp, Fw.Publica));
            d.Correr("s\r\ns\r\n", out s, "instalar", "--carpeta", d.Juego);
            Afirmar.Igual(0, d.Estado().Bloqueos.Count, "preparación: bloqueo quitado");
            Afirmar.Igual(0, d.SinTeclado(out s, "quitar", "--carpeta", d.Juego), "quitar: " + s);
            Afirmar.Contiene("no las vuelvo a poner", s, "lo dice");
            Afirmar.Igual(0, d.Estado().Bloqueos.Count, "no se recrean");
            Afirmar.Igual(1, d.Fw.Anadidas, "en todo el recorrido solo se añadió nuestra regla");
        }

        // ---- N63 ----

        private static void N63()
        {
            string s;
            Banco b = Banco.Nuevo();
            b.Instalar();
            ReglaCortafuegos aMano = ReglaCortafuegos.LaNuestra(b.Exe);
            b.Fw.Reglas.Add(aMano);
            Afirmar.Igual(0, b.SinTeclado(out s, "quitar", "--carpeta", b.Juego), "quitar: " + s);
            Afirmar.Igual(0, b.Elevador.Lanzamientos, "no pide permiso para una regla que no puso esta instalación");
            Afirmar.Cierto(b.Fw.Tiene(aMano), "la regla sigue");
            // Cambió con L7 (verificación del 28-nov): antes afirmaba «no la puso esta instalación»; ahora no se afirma quién la puso.
            Afirmar.Contiene("con el nombre de este instalador", s, "avisa de que queda una con nuestro nombre");

            Banco c = Banco.Nuevo();
            c.Instalar();
            Afirmar.Igual(0, c.SinTeclado(out s, "quitar", "--carpeta", c.Juego), "quitar sin regla: " + s);
            Afirmar.Igual(0, c.Elevador.Lanzamientos, "sin permiso");
            Afirmar.NoContiene("cortafuegos", s.ToLowerInvariant(), "sin regla no habla del cortafuegos");

            // Nada instalado y sin regla: como antes.
            Banco d = Banco.Nuevo();
            Afirmar.Igual(0, d.SinTeclado(out s, "quitar", "--carpeta", d.Juego), "quitar sin nada: " + s);
            Afirmar.Contiene(Textos.NadaQueQuitar, s, "lo de siempre");
            Afirmar.Igual(0, d.Elevador.Lanzamientos, "sin permiso");
        }

        // ---- N64 ----

        private static void N64()
        {
            string s;
            Banco b = Banco.Nuevo();
            Afirmar.Igual(1, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego), "sin el mod: " + s);
            Afirmar.Contiene(Textos.ModNoInstaladoParaCortafuegos, s, "lo dice");
            Afirmar.Igual(0, b.Elevador.Lanzamientos, "sin permiso");

            b.Instalar();
            Afirmar.Igual(0, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego), "abrir: " + s);
            Afirmar.Igual(1, b.Elevador.Lanzamientos, "un paso");
            Afirmar.Cierto(b.Estado().Abierto, "abierto");
            Afirmar.Cierto(b.Registro().CortafuegosRegla, "apuntado");

            Afirmar.Igual(0, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego), "otra vez: " + s);
            Afirmar.Contiene(Textos.CortafuegosYaAbierto, s, "ya está");
            Afirmar.Igual(1, b.Elevador.Lanzamientos, "no vuelve a pedir permiso");

            Afirmar.Igual(0, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego, "--quitar"), "--quitar: " + s);
            Afirmar.Igual(2, b.Elevador.Lanzamientos, "un paso para quitar");
            Afirmar.Igual(OrdenElevada.Cerrar, Accion(Ultima(b.Elevador)), "la orden");
            Afirmar.Igual(0, b.Estado().Nuestras.Count, "quitada");
            Afirmar.Cierto(!b.Registro().CortafuegosRegla, "desapuntada");

            Afirmar.Igual(0, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego, "--quitar"), "--quitar otra vez: " + s);
            Afirmar.Contiene(Textos.NoHayReglaQueQuitar, s, "no hay nada");
            Afirmar.Igual(2, b.Elevador.Lanzamientos, "sin permiso");

            // Con permiso rechazado, --quitar sale con 1 y la regla sigue.
            b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego);
            b.Elevador.Rechaza = true;
            Afirmar.Igual(1, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego, "--quitar"), "--quitar rechazado: " + s);
            Afirmar.Igual(1, b.Estado().Nuestras.Count, "sigue");
            Afirmar.Contiene("No has dado permiso de administrador", s, "lo dice");

            string noJuego = Mundo.CarpetaNueva("nojuego");
            Afirmar.Igual(1, b.SinTeclado(out s, "cortafuegos", "--carpeta", noJuego), "no es el juego: " + s);
            Afirmar.Contiene("no parece la de The Escapists 2", s, "lo dice");

            // Sin --carpeta: busca en Steam, enseña la ruta y espera la «s».
            string raiz = Mundo.CarpetaNueva("steam");
            string juego = Path.Combine(raiz, "steamapps\\common\\The Escapists 2");
            Mundo.Poner(juego, Constantes.ExeJuego, "exe de pega");
            Mundo.Poner(juego, Constantes.SteamApi, "steam_api de pega");
            Mundo.Poner(juego, Constantes.EnsamblajeJuego, "asm de pega");
            Mundo.Poner(raiz, "steamapps\\libraryfolders.vdf", "\"libraryfolders\"\r\n{\r\n\t\"0\"\r\n\t{\r\n\t\t\"path\"\t\t\"" + raiz.Replace("\\", "\\\\") + "\"\r\n\t}\r\n}\r\n");
            Mundo.Poner(raiz, "steamapps\\appmanifest_641990.acf", "\"AppState\"\r\n{\r\n\t\"installdir\"\t\t\"The Escapists 2\"\r\n}\r\n");
            Banco st = Banco.Nuevo(juego, new PaqueteDePrueba());
            SteamFalso steam = new SteamFalso();
            steam.Usuario = raiz;
            st.Entorno.Steam = steam;
            st.Instalar();
            Afirmar.Igual(1, st.Correr("", out s, "cortafuegos"), "sin --carpeta y entrada cerrada: " + s);
            Afirmar.Contiene(Textos.PreguntaAbrirCortafuegos(juego), s, "enseña la ruta y pregunta");
            Afirmar.Igual(0, st.Elevador.Lanzamientos, "sin la s, sin permiso");
            Afirmar.Igual(0, st.Correr("s\r\n", out s, "cortafuegos"), "sin --carpeta y s: " + s);
            Afirmar.Igual(1, st.Elevador.Lanzamientos, "con la s, el paso");
            Afirmar.Cierto(st.Estado().Abierto, "abierto");
            Afirmar.Contiene("Escapists-2-LAN-Instalar.exe cortafuegos --quitar", Constantes.DescripcionReglaCortafuegos, "la descripción dice la orden");
            Afirmar.Igual(1, st.Correr("n\r\n", out s, "cortafuegos", "--quitar"), "--quitar sin --carpeta y n: " + s);
            Afirmar.Contiene(Textos.PreguntaCerrarCortafuegos(juego), s, "pregunta antes de quitar");
            Afirmar.Igual(1, st.Elevador.Lanzamientos, "sin la s no se quita");
        }

        // ---- N65 ----

        private static int Hijo(Banco b, bool admin, out string salida, params string[] args)
        {
            Entorno hijo = new Entorno();
            hijo.Cortafuegos = b.Fw;
            ElevadorFalso el = new ElevadorFalso(b.Fw);
            el.Administrador = admin;
            hijo.Elevador = el;
            StringWriter w = new StringWriter();
            int c = EscapistsLAN.Instalador.Consola.Ejecutar(args, new EntradaProhibida(), w, hijo);
            salida = w.ToString();
            Afirmar.Igual(0, el.Lanzamientos, "la orden elevada nunca se relanza");
            return c;
        }

        private static void N65()
        {
            Banco b = Banco.Nuevo();
            string exe = b.Exe;
            string O = OrdenElevada.Orden;
            string s;
            Afirmar.Cierto(OrdenElevada.RutaDeExeValida(exe), "la buena vale");

            string[][] malasFormas =
            {
                new string[] { O },
                new string[] { O, OrdenElevada.Abrir },
                new string[] { O, OrdenElevada.Abrir, exe, "otra" },
                new string[] { O, OrdenElevada.Abrir, exe, "--carpeta" },
                new string[] { O, "borrar-todo", exe },
                new string[] { O, "ABRIR", exe },
                new string[] { O, "", exe }
            };
            foreach (string[] a in malasFormas)
                Afirmar.Igual(OrdenElevada.MalosArgumentos, Hijo(b, true, out s, a), "forma mala: " + string.Join(" ", a));

            // Carpeta que tiene un TheEscapists2.exe pero no es el juego (le falta TheEscapists2_Data).
            string casi = Mundo.CarpetaNueva("casi");
            Mundo.Poner(casi, Constantes.ExeJuego, "exe suelto");
            Mundo.Poner(b.Juego, "Otro.exe", "otro programa");
            string[] malasRutas =
            {
                "",
                "TheEscapists2.exe",
                "..\\" + Path.GetFileName(b.Juego) + "\\TheEscapists2.exe",
                b.Juego + "\\..\\" + Path.GetFileName(b.Juego) + "\\TheEscapists2.exe",
                b.Juego + "\\.\\TheEscapists2.exe",
                b.Juego + "\\\\TheEscapists2.exe",
                exe.Replace('\\', '/'),
                "\\\\?\\" + exe,
                "\\\\localhost\\" + exe.Substring(0, 1) + "$" + exe.Substring(2),
                exe + " ",
                exe + ".",
                exe + ":flujo",
                exe + "\" & del /q *",
                "C:\\x\" & calc & \"\\TheEscapists2.exe",
                b.Juego,
                b.Juego + "\\",
                Path.Combine(b.Juego, Constantes.SteamApi),
                Path.Combine(b.Juego, "Otro.exe"),
                Path.Combine(b.Juego, "TheEscapists2_Data\\Managed\\Assembly-CSharp.dll"),
                MotorCortafuegos.ExeDe(casi),
                MotorCortafuegos.ExeDe(Path.Combine(Mundo.Base, "no-existe")),
                exe.Substring(0, 2) + exe.Substring(3)      // «C:Users\…»: relativa a la carpeta actual de esa unidad
            };
            foreach (string ruta in malasRutas)
            {
                Afirmar.Cierto(!OrdenElevada.RutaDeExeValida(ruta), "ruta mala aceptada: «" + ruta + "»");
                Afirmar.Igual(OrdenElevada.RutaNoValida, Hijo(b, true, out s, O, OrdenElevada.Abrir, ruta), "ruta mala «" + ruta + "»");
            }
            Afirmar.Igual(0, b.Fw.Lecturas, "con argumentos malos ni se lee el cortafuegos");
            Afirmar.Igual(0, b.Fw.Escrituras, "ni se cambia");

            // Ruta buena pero sin administrador: se niega antes de tocar nada.
            Afirmar.Igual(OrdenElevada.SinAdministrador, Hijo(b, false, out s, O, OrdenElevada.Abrir, exe), "sin administrador");
            Afirmar.Igual(0, b.Fw.Lecturas + b.Fw.Escrituras, "sin administrador no se toca");

            // Buena y como administrador: hace solo lo suyo.
            ReglaCortafuegos ajena = Regla("Otra cosa", "C:\\Otra\\cosa.exe", Fw.Entrada, Fw.Bloquear, true, Fw.Tcp, Fw.LasTres);
            ReglaCortafuegos nuestraDeOtro = ReglaCortafuegos.LaNuestra(MotorCortafuegos.ExeDe(Mundo.JuegoFalso()));
            nuestraDeOtro.Activa = false;   // mal y con nuestro nombre, pero de otra carpeta: tampoco se toca
            ReglaCortafuegos bloqueoDeOtro = BloqueoDeWindows(nuestraDeOtro.Programa, Fw.Tcp, Fw.Publica);
            b.Fw.Reglas.AddRange(new ReglaCortafuegos[] { ajena, nuestraDeOtro, bloqueoDeOtro });
            Afirmar.Igual(OrdenElevada.Hecho, Hijo(b, true, out s, O, OrdenElevada.Abrir, exe), "abrir");
            Afirmar.Cierto(b.Estado().Abierto, "abierto");
            Afirmar.Igual(OrdenElevada.Hecho, Hijo(b, true, out s, O, OrdenElevada.Abrir, exe), "abrir otra vez");
            Afirmar.Igual(1, b.Estado().Nuestras.Count, "abrir dos veces no duplica");
            Afirmar.Igual(OrdenElevada.Hecho, Hijo(b, true, out s, O, OrdenElevada.AbrirYDesbloquear, exe), "abrir y desbloquear sin bloqueos de este exe");
            Afirmar.Igual(OrdenElevada.Hecho, Hijo(b, true, out s, O, OrdenElevada.Cerrar, exe), "cerrar");
            Afirmar.Igual(0, b.Estado().Nuestras.Count, "cerrado");
            Afirmar.Cierto(b.Fw.Tiene(ajena), "una regla de otro programa nunca se toca");
            Afirmar.Cierto(b.Fw.Tiene(nuestraDeOtro), "nuestra regla de otra carpeta tampoco");
            Afirmar.Cierto(b.Fw.Tiene(bloqueoDeOtro), "ni el bloqueo de otra carpeta");
            Afirmar.Igual("", s, "la orden elevada no escribe nada (no tiene ventana)");
        }

        // ---- N66 ----

        private static void N66()
        {
            string[] raros =
            {
                "C:\\Juegos & cosas\\The Escapists 2\\TheEscapists2.exe", "a b", "x\"y", "barra\\", "dos\\\\", "a\\\\\"b", "\"", "", "&|<>^%!()",
                "C:\\a b\\", "con\ttab", "\\\\servidor\\c$\\x"
            };
            foreach (string r in raros)
            {
                string[] vuelta = Argv.Partir(LineaDeOrdenes.Unir(new string[] { "uno", r, "tres" }));
                Afirmar.Igual(3, vuelta.Length, "tres argumentos para «" + r + "»: " + LineaDeOrdenes.Unir(new string[] { "uno", r, "tres" }));
                Afirmar.Igual(r, vuelta[1], "ida y vuelta de «" + r + "»");
                Afirmar.Igual("tres", vuelta[2], "lo de después sigue en su sitio con «" + r + "»");
            }

            // Cambió con S1 (verificación del 28-nov): la carpeta llevaba también «100%»; una ruta con «%» ya no vale (N77, y abajo).
            string dir = Path.Combine(Mundo.CarpetaNueva("raro"), "Juego & amigos (1) ^x");
            Mundo.Poner(dir, Constantes.ExeJuego, "exe de pega");
            Mundo.Poner(dir, Constantes.SteamApi, "steam_api de pega");
            Mundo.Poner(dir, Constantes.EnsamblajeJuego, "asm de pega");
            Banco b = Banco.Nuevo(dir, new PaqueteDePrueba());
            b.Instalar();
            string s;
            Afirmar.Igual(0, b.SinTeclado(out s, "cortafuegos", "--carpeta", dir), "cortafuegos en una carpeta con «&»: " + s);
            Afirmar.Igual(1, b.Elevador.Lanzamientos, "un paso");
            Afirmar.Igual(1, b.Elevador.SalidasDelHijo.Count, "el paso elevado corrió");
            Afirmar.Igual(1, b.Fw.Reglas.Count, "una regla");
            Afirmar.Igual(MotorCortafuegos.ExeDe(dir), b.Fw.Reglas[0].Programa, "la regla es para la ruta exacta, con su «&»");
            string[] partida = Argv.Partir(Ultima(b.Elevador));
            Afirmar.Igual(3, partida.Length, "la línea de órdenes tiene exactamente tres argumentos: " + Ultima(b.Elevador));
            Afirmar.Igual(OrdenElevada.Orden, partida[0], "la orden interna");
        }

        // ---- N67 ----

        private static void N67()
        {
            string s;
            Banco b = Banco.Nuevo();
            b.Fw.ErrorAlEscribir = unchecked((int)0x80070005);
            Afirmar.Igual(0, b.Correr("s\r\n", out s, "instalar", "--carpeta", b.Juego), "instalar con el cortafuegos fallando: " + s);
            Afirmar.Existe(Path.Combine(b.Juego, Constantes.RutaMod), "el mod se instala igual");
            Afirmar.Contiene("0x80070005", s, "dice el error de Windows");
            Afirmar.Cierto(!b.Registro().CortafuegosRegla, "no se apunta una regla que no está");
            Afirmar.Igual(0, b.Fw.Reglas.Count, "sin reglas");
            Afirmar.Igual(2, b.SinTeclado(out s, "cortafuegos", "--carpeta", b.Juego), "orden cortafuegos con fallo: " + s);

            Banco c = Banco.Nuevo();
            c.Instalar();
            c.Elevador.CodigoFijo = OrdenElevada.RutaNoValida;
            Afirmar.Igual(2, c.SinTeclado(out s, "cortafuegos", "--carpeta", c.Juego), "el paso elevado rechaza la carpeta: " + s);
            Afirmar.Contiene("no ha reconocido la carpeta del juego", s, "lo dice");
            Afirmar.Cierto(!c.Registro().CortafuegosRegla, "nada apuntado");

            // Quitar: el paso elevado acaba con error aunque la regla ya no se vea (p. ej. la renombró y no pudo quitarla):
            // no se dice «He quitado la regla» como si nada.
            Banco q = Banco.Nuevo();
            q.Instalar();
            q.SinTeclado(out s, "cortafuegos", "--carpeta", q.Juego);
            q.Elevador.CodigoDespues = unchecked((int)0x80004005);
            Afirmar.Igual(2, q.SinTeclado(out s, "cortafuegos", "--carpeta", q.Juego, "--quitar"), "quitar con error del paso elevado: " + s);
            Afirmar.Contiene("0x80004005", s, "dice el error");
            Afirmar.NoContiene(Textos.ReglaQuitada, s, "no da por bueno lo que falló");
            Afirmar.Contiene("wf.msc", s, "dice dónde mirar");

            // Dice que sí pero no lo hizo: se comprueba en el receptor, no se cree.
            Banco d = Banco.Nuevo();
            d.Instalar();
            d.Elevador.CodigoFijo = OrdenElevada.Hecho;
            Afirmar.Igual(2, d.SinTeclado(out s, "cortafuegos", "--carpeta", d.Juego), "hecho sin hacer: " + s);
            Afirmar.NoContiene(Textos.CortafuegosAbierto, s, "no dice que lo abrió");
            Afirmar.Cierto(!d.Registro().CortafuegosRegla, "nada apuntado");
        }

        // ---- N68 ----

        private static void N68()
        {
            RegistroInstalacion r = new RegistroInstalacion();
            r.ModVersion = "0.1.0";
            r.CortafuegosRegla = true;
            r.BloqueosQuitados.Add("theescapists2 (redes públicas, protocolo 6, d:\\juegos \"raros\"\\theescapists2.exe)");
            string json = r.ATexto();
            RegistroInstalacion v = RegistroInstalacion.DeTexto(json);
            Afirmar.Cierto(v != null, "se lee");
            Afirmar.Igual(json, v.ATexto(), "ida y vuelta");
            Afirmar.Cierto(v.CortafuegosRegla, "la regla");
            Afirmar.Igual(1, v.BloqueosQuitados.Count, "los bloqueos");
            Afirmar.Igual(r.BloqueosQuitados[0], v.BloqueosQuitados[0], "su texto");
            RegistroInstalacion sin = new RegistroInstalacion();
            Afirmar.NoContiene("cortafuegos", sin.ATexto(), "sin cortafuegos, el archivo es el de antes");
            RegistroInstalacion viejo = RegistroInstalacion.DeTexto("{\"mod_version\": \"0.1.0\"}");
            Afirmar.Cierto(viejo != null && !viejo.CortafuegosRegla && viejo.BloqueosQuitados.Count == 0, "un registro antiguo se lee sin cortafuegos");

            // Una reinstalación (actualizar el mod) conserva lo apuntado.
            Banco b = Banco.Nuevo();
            string s;
            b.Correr("s\r\n", out s, "instalar", "--carpeta", b.Juego);
            Afirmar.Cierto(b.Registro().CortafuegosRegla, "preparación");
            Banco b2 = Banco.Nuevo(b.Juego, new PaqueteDePrueba("0.2.0", "mod de pega 0.2.0"));
            b2.Fw.Reglas.AddRange(b.Fw.Reglas);
            Afirmar.Igual(0, b2.SinTeclado(out s, "instalar", "--carpeta", b.Juego), "actualizar: " + s);
            Afirmar.Contiene("0.2.0", s, "se actualizó");
            Afirmar.Igual("0.2.0", b2.Registro().ModVersion, "registro nuevo");
            Afirmar.Cierto(b2.Registro().CortafuegosRegla, "y sigue apuntada la regla");
        }

        // ---- N69 ----

        private static void N69()
        {
            // Las órdenes con un entorno sin cortafuegos (el de las pruebas antiguas) no lo miran ni construyen el de verdad.
            Entorno e = Mundo.CrearEntorno(new PaqueteDePrueba());
            string juego = Mundo.JuegoFalso();
            StringWriter w = new StringWriter();
            Afirmar.Igual(0, EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { "instalar", "--carpeta", juego }, new EntradaProhibida(), w, e), "instalar sin cortafuegos: " + w);
            Afirmar.Igual(0, EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { "comprobar", "--carpeta", juego }, new EntradaProhibida(), w, e), "comprobar");
            Afirmar.Igual(1, EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { "cortafuegos", "--carpeta", juego }, new EntradaProhibida(), w, e), "cortafuegos sin cortafuegos");
            Afirmar.Contiene(Textos.CortafuegosNoDisponible, w.ToString(), "lo dice");
            Afirmar.Igual(0, EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { "quitar", "--carpeta", juego }, new EntradaProhibida(), w, e), "quitar");
            Afirmar.Igual(OrdenElevada.FalloSinCodigo, EscapistsLAN.Instalador.Consola.Ejecutar(new string[] { OrdenElevada.Orden, OrdenElevada.Abrir, MotorCortafuegos.ExeDe(juego) }, new EntradaProhibida(), w, e), "la orden elevada sin cortafuegos");
            // En todo este proceso de pruebas (las de antes de esta y las de arriba) no se ha construido ninguna pieza de verdad.
            Afirmar.Igual(0, CortafuegosWindows.Construidos, "CortafuegosWindows construidos en las pruebas");
            Afirmar.Igual(0, ElevadorWindows.Construidos, "ElevadorWindows construidos en las pruebas");
        }

        // ---- N70 y N71: el exe de verdad ----

        private static void N70()
        {
            string j = Mundo.JuegoFalso();
            List<string> original = Mundo.Foto(j, true);
            string s;
            // Lee el cortafuegos de verdad (solo lectura, sin permiso): para un exe falso en %TEMP% no hay regla.
            Afirmar.Igual(0, PruebasExe.Correr("comprobar " + PruebasExe.Carpeta(j), out s), "comprobar: " + s);
            Afirmar.Contiene("Cortafuegos de Windows: sin abrir", s, "el exe de verdad lee el cortafuegos");
            Afirmar.NoContiene("no he podido mirarlo", s, "y lo lee sin error");

            Afirmar.Igual(0, PruebasExe.Correr("instalar " + PruebasExe.Carpeta(j) + " --sin-cortafuegos", out s), "instalar --sin-cortafuegos: " + s);
            Afirmar.NoContiene(Textos.PreguntaCortafuegos, s, "sin pregunta");
            Afirmar.Igual(0, PruebasExe.Correr("quitar " + PruebasExe.Carpeta(j), out s), "quitar: " + s);

            // Con la entrada cerrada pregunta y no hace nada.
            Afirmar.Igual(0, PruebasExe.Correr("instalar " + PruebasExe.Carpeta(j), out s), "instalar: " + s);
            Afirmar.Contiene(Textos.PreguntaCortafuegos, s, "la pregunta sale");
            Afirmar.Contiene("No he tocado el cortafuegos de Windows", s, "y con la entrada cerrada no se toca");
            Afirmar.Igual(0, PruebasExe.Correr("quitar " + PruebasExe.Carpeta(j), out s), "quitar: " + s);
            Afirmar.MismaFoto(original, Mundo.Foto(j, true), "la carpeta queda como estaba");

            Afirmar.Igual(0, PruebasExe.Correr("--ayuda", out s), "ayuda");
            Afirmar.Contiene("cortafuegos [--carpeta <ruta>] [--quitar]", s, "la ayuda del exe");
        }

        private static bool EsteProcesoEsAdministrador()
        {
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        private static void N71()
        {
            // Si estas pruebas corrieran como administrador, una ruta buena SÍ cambiaría el cortafuegos de este PC: no se prueba.
            if (EsteProcesoEsAdministrador()) throw new SaltarPrueba("este proceso es administrador: la orden elevada con ruta buena cambiaría el cortafuegos de verdad");
            string dir = Path.Combine(Mundo.CarpetaNueva("raro"), "Juego & amigos (1)");
            Mundo.Poner(dir, Constantes.ExeJuego, "exe de pega");
            Mundo.Poner(dir, Constantes.EnsamblajeJuego, "asm de pega");
            string exe = MotorCortafuegos.ExeDe(dir);
            string O = OrdenElevada.Orden;
            string s;
            Afirmar.Igual(OrdenElevada.MalosArgumentos, PruebasExe.Correr(LineaDeOrdenes.Unir(new string[] { O, OrdenElevada.Abrir }), out s), "faltan argumentos: " + s);
            Afirmar.Igual(OrdenElevada.RutaNoValida, PruebasExe.Correr(LineaDeOrdenes.Unir(new string[] { O, OrdenElevada.Abrir, "TheEscapists2.exe" }), out s), "ruta relativa: " + s);
            Afirmar.Igual(OrdenElevada.RutaNoValida, PruebasExe.Correr(LineaDeOrdenes.Unir(new string[] { O, OrdenElevada.Abrir, exe + "\" & calc & \"" }), out s), "ruta con comillas y &: " + s);
            Afirmar.Igual(OrdenElevada.RutaNoValida, PruebasExe.Correr(LineaDeOrdenes.Unir(new string[] { O, OrdenElevada.Abrir, Path.Combine(dir, Constantes.SteamApi) }), out s), "otro archivo: " + s);
            // La ruta buena con «&» y paréntesis pasa la validación entera (llega intacta) y se niega por no ser administrador.
            Afirmar.Igual(OrdenElevada.SinAdministrador, PruebasExe.Correr(LineaDeOrdenes.Unir(new string[] { O, OrdenElevada.Abrir, exe }), out s), "ruta buena sin administrador: " + s);
            Afirmar.Igual(OrdenElevada.SinAdministrador, PruebasExe.Correr(LineaDeOrdenes.Unir(new string[] { O, OrdenElevada.Cerrar, exe }), out s), "cerrar sin administrador: " + s);
            // Y no ha quedado nada en el cortafuegos de verdad para ese exe.
            Afirmar.Igual(0, PruebasExe.Correr("comprobar " + PruebasExe.Carpeta(dir), out s), "comprobar: " + s);
            Afirmar.Contiene("Cortafuegos de Windows: sin abrir", s, "nada creado");
        }
    }
}
