// Hallazgos C1, C2, C3, C4 y C6 de la revisión de código de las fases 2 y 3 (docs\revision\20261128-fases-2-3-bruto.txt).
// P48, P49 y P50 son las R1, R2 y R3 con las que el revisor los demostró (revision-codigo-f23\PruebasRevision.cs).
// P48 es la única de este arnés con sockets: encadena un ServidorLan real con su filtro, la ConsultaLan real y el modelo,
// por el bucle local (127.0.0.1, puertos efímeros, sin cortafuegos), porque el fallo estaba en lo que la consulta devuelve.
// P52 lee la DLL del plugin compilada (plugin\bin\EscapistsLAN.dll, como P32) y llama por reflexión a lo que no toca el juego.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using EscapistsLAN.Logica;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ServidorLan;

namespace PruebasPlugin
{
    internal static class PruebasRevisionF23
    {
        public static void Registrar()
        {
            Programa.Registrar("P48 invitado: el filtro del anfitrión le corta = «no te deja entrar» con «Probar otra vez» (C1)", RechazoDelFiltro);
            Programa.Registrar("P49 VOLVER A ENTRAR va a la partida que enseña, no a la última dirección escrita (C4)", VolverAEntrar);
            Programa.Registrar("P50 «no se pudo encender» siempre tiene salida: dos botones según la causa (C3)", NoSePudoConSalida);
            Programa.Registrar("P51 texto que llega de fuera: sin marcas, saltos ni controles y 16 como mucho, también en el .cfg (C2)", TextoDeFuera);
            Programa.Registrar("P52 pausa: elegir PRIVADA/PÚBLICA o volver a encender el LAN anula el silencio de OnKeysRetrived (C6)", SilencioDeLaPausa);
            // Verificación de los arreglos (docs\revision\20261128-verificacion-arreglos-bruto.txt): «Fn» es su número; V1-V4
            // y V6 son las pruebas con las que los verificadores lo demostraron.
            Programa.Registrar("P55 invitado: tope de conexiones lleno o programa ajeno que cierra sin un byte = «otro programa» (F1, F2)", CierreMudoNoEsRechazo);
            Programa.Registrar("P56 invitado: la dirección con el puerto de juego (anfitrión + 1) = «otro programa… comprueba el puerto» (F7)", PuertoDeJuego);
            Programa.Registrar("P57 la acción de la ficha VOLVER A ENTRAR va a la partida que enseña; en «se cortó», a la que se cortó (F3)", VolverAEntrarPorSuAccion);
            Programa.Registrar("P58 anfitrión: «¿CERRAR LA PARTIDA LAN?» se anula sin invitados o al salir de la prisión (F5)", PreguntaDeCerrarCaduca);
            Programa.Registrar("P59 anfitrión: el puerto se guarda solo cuando la partida enciende con él (F6)", PuertoSoloAlEncender);
            Programa.Registrar("P62 anfitrión: el puerto que no se pudo guardar al encender se reintenta mientras siga encendida (R1)", PuertoQueNoSePudoGuardar);
            Programa.Registrar("P63 invitado: una prisión del editor se enseña con su título limpio, sin la tabla de textos del juego", PrisionDelEditor);
            Programa.Registrar("P60 invitado: la clave de prisión de fuera solo se traduce con la forma de una del juego y 64 como mucho (F9)", ClaveDePrision);
        }

        // ------------------------------------------------------------------ P48 (C1)

        /// <summary>Un ServidorLan real en el bucle local con SoloRedesPrivadas y un filtro que no deja entrar a nadie.</summary>
        private static Servidor ServidorQueRechaza()
        {
            FieldInfo filtro = typeof(OpcionesServidor).GetField("FiltroParaPruebas", BindingFlags.NonPublic | BindingFlags.Instance);
            Afirmar.Cierto(filtro != null, "no encuentro OpcionesServidor.FiltroParaPruebas (lo usan I24 e I31)");
            return ServidorEnElBucle(delegate (OpcionesServidor o)
            {
                o.SoloRedesPrivadas = true;
                filtro.SetValue(o, new Predicate<IPAddress>(delegate (IPAddress ip) { return false; }));
            });
        }

        /// <summary>Un ServidorLan real solo en el bucle local (ni red ni aviso del cortafuegos), en dos puertos libres seguidos.</summary>
        private static Servidor ServidorEnElBucle(Action<OpcionesServidor> ajustar)
        {
            Exception ultimo = null;
            for (int intento = 0; intento < 10; intento++)
            {
                TcpListener l = new TcpListener(IPAddress.Loopback, 0);
                l.Start();
                int p = ((IPEndPoint)l.LocalEndpoint).Port;
                l.Stop();
                if (p >= 65535) continue;
                OpcionesServidor o = new OpcionesServidor();
                o.DireccionEscucha = IPAddress.Loopback; // solo el bucle local: ni red ni aviso del cortafuegos
                o.PuertoMaestro = p;
                o.PuertoJuego = p + 1;
                o.Registro = delegate (string linea) { };
                ajustar(o);
                Servidor s = new Servidor(o);
                try
                {
                    s.Iniciar();
                    return s;
                }
                catch (SocketException e)
                {
                    ultimo = e; // el siguiente puerto ya estaba cogido: otro par
                }
            }
            throw new FalloPrueba("no encontré dos puertos libres seguidos en el bucle local: " + (ultimo == null ? "?" : ultimo.Message));
        }

        private static void RechazoDelFiltro()
        {
            Servidor s = ServidorQueRechaza();
            try
            {
                int p = s.ObtenerEstado().PuertoMaestro;
                string dir = "127.0.0.1:" + p;
                Banco b = new Banco();
                b.M.Unirse(dir);
                Pedido q = b.Consultor.Ultimo;
                // Lo que haría ConsultorReal en su hilo: la consulta real contra el anfitrión real.
                RespuestaConsulta r = ConsultaLan.Consultar(q.Ip, q.Puerto, 3000, q.Nombre);
                b.Responder(r);
                Afirmar.Igual(EstadoInvitado.NoLeDejan, b.V.Invitado, "el filtro le corta (la consulta dio " + r.Resultado + ": " + r.Detalle + ")");
                Afirmar.Igual(Textos.NoLeDejanTitulo(dir), b.V.Titulo, "título del diseño");
                Afirmar.Igual(Textos.NoLeDejanTexto, b.V.Texto, "«Dile que mire su pantalla: puede dejarte entrar desde ahí»");
                DialogoLan d = PantallasLan.DialogoInvitado(b.V);
                Afirmar.Cierto(d != null && d.Simbolo == SimboloDialogo.Error, "diálogo de error del juego");
                Afirmar.Igual(TipoAccion.ProbarOtraVez, d.Botones[0].Accion, "«Probar otra vez», el primero");
                Afirmar.Igual(0, d.Foco, "con el foco");
                Afirmar.Igual(1, b.Consultor.Pedidos.Count, "un corte es una respuesta: no se reintenta solo");
                // Y al otro lado el anfitrión lo ve: la fila «NO SE DEJÓ ENTRAR A …» sale de esta lista.
                Afirmar.Cierto(s.ObtenerEstado().RechazadasPorFiltro.Count > 0, "el anfitrión apunta el rechazo");
            }
            finally
            {
                s.Detener();
            }
        }

        // ------------------------------------------------------------------ P49 (C4)

        private static void VolverAEntrar()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entra en la partida de Ana");
            b.M.Cancelar();
            b.Juego.AlMenu();
            b.Paso(1);
            // Otro día: una dirección mal escrita que no le deja entrar.
            b.M.Unirse("10.0.0.99");
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            b.M.Cancelar();
            b.Paso(1);
            ContenidoInicio i = PantallasLan.Inicio(b.V, true);
            Afirmar.Igual("Partida de Ana · 100.64.1.2 · Centre Perks", i.Volver.Detalle, "la ficha enseña la partida de Ana");
            int antes = b.Consultor.Pedidos.Count;
            b.M.UnirseUltima(); // lo que hace la ficha VOLVER A ENTRAR (InterfazLan.VistaInicio)
            Afirmar.Igual(antes + 1, b.Consultor.Pedidos.Count, "pregunta");
            Afirmar.Igual("100.64.1.2", b.Consultor.Ultimo.Ip, "y llama a la que enseña, no a 10.0.0.99");
            Afirmar.Igual("LLAMANDO A 100.64.1.2", b.V.Titulo, "«LLAMANDO A» la de Ana");
            // Sin ninguna partida en la que se haya entrado, la última dirección escrita (como antes).
            b = new Banco();
            b.M.Unirse("100.64.9.9");
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            b.M.Cancelar();
            b.M.UnirseUltima();
            Afirmar.Igual("100.64.9.9", b.Consultor.Ultimo.Ip, "sin recientes: la última escrita");
        }

        // ------------------------------------------------------------------ P50 (C3)

        private static string Botones(DialogoLan d)
        {
            string s = "";
            foreach (AccionVista a in d.Botones) s += (s.Length > 0 ? " · " : "") + a.Accion;
            return s;
        }

        /// <summary>El diálogo del anfitrión que toca ahora, con sus dos botones según la causa y el foco en el primero.</summary>
        private static void DosBotones(Banco b, TipoAccion primero, string que)
        {
            Afirmar.Igual(EstadoAnfitrion.NoSePudo, b.V.Anfitrion, que + ": no se pudo");
            DialogoLan d = PantallasLan.DialogoAnfitrion(b.V);
            Afirmar.Cierto(d != null, que + ": sale el diálogo");
            Afirmar.Igual(Textos.NoSePudoTitulo, d.Titulo, que + ": título");
            // El diálogo del juego no reparte tres botones (MEDIDO por el coordinador el 28-nov): dos, y uno siempre sale.
            Afirmar.Igual(primero + " · " + TipoAccion.Cancelar, Botones(d), que + ": botones");
            Afirmar.Igual(0, d.Foco, que + ": el foco en el primero");
        }

        private static void NoSePudoConSalida()
        {
            // Puerto ocupado por otro programa o reservado por Windows (Hyper-V, WSL, Docker): otro puerto, o salir.
            foreach (SocketError e in new SocketError[] { SocketError.AddressAlreadyInUse, SocketError.AccessDenied })
            {
                Banco b = new Banco();
                b.Servidor.Fallo = e;
                b.M.Crear();
                DosBotones(b, TipoAccion.UsarOtroPuerto, e.ToString());
            }
            // Cualquier otra causa: cambiar de puerto no lo arregla; probar otra vez, o salir.
            Banco c = new Banco();
            c.Servidor.Fallo = SocketError.AddressNotAvailable;
            c.M.Crear();
            DosBotones(c, TipoAccion.ProbarOtraVez, "otra causa");
            // «Cancelar» apaga y vuelve al inicio: sin diálogo, sin servidor y sin tocar el juego.
            DialogoLan d = PantallasLan.DialogoAnfitrion(c.V);
            c.M.Ejecutar(d.Botones[1].Accion);
            Afirmar.Igual(EstadoAnfitrion.Apagada, c.V.Anfitrion, "cancelar: apagada");
            Afirmar.Igual(RolLan.Ninguno, c.V.Rol, "sin rol");
            Afirmar.Cierto(PantallasLan.DialogoAnfitrion(c.V) == null, "el diálogo se va");
            Afirmar.Igual(PantallaLan.Inicio, PantallasLan.Elegir(c.V, PantallaLan.Anfitrion), "de vuelta al inicio");
            Afirmar.Cierto(!c.Servidor.EnMarcha && c.Juego.Ordenes.Count == 0, "ni servidor ni juego tocados");
            // Y crear otra vez después funciona.
            c.Servidor.Fallo = null;
            c.M.Crear();
            Afirmar.Igual(EstadoAnfitrion.Encendida, c.V.Anfitrion, "se puede volver a crear");
            // La partida se apaga sola en la prisión (el servidor se paró): tampoco es cosa del puerto.
            c.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true));
            c.Paso(0.3);
            c.Servidor.EnMarcha = false;
            c.Paso(0.3);
            DosBotones(c, TipoAccion.ProbarOtraVez, "se apagó sola");
        }

        // ------------------------------------------------------------------ P51 (C2)

        // U+2028 y U+2029 (separadores de línea y de párrafo) y U+202E (invierte el sentido del texto), hechos con su número:
        // escritos tal cual en el fuente, el primero partiría la cadena.
        private static readonly string SaltoUnicode = ((char)0x2028).ToString();
        private static readonly string SaltoParrafo = ((char)0x2029).ToString();
        private static readonly string Invertir = ((char)0x202E).ToString();

        /// <summary>Lo que enciende el texto enriquecido o las marcas de icono del juego, y los saltos de línea.</summary>
        private static void Limpio(string s, string que)
        {
            foreach (string malo in new string[] { "<", ">", "[", "]", "\r", "\n", SaltoUnicode, SaltoParrafo, "\u0007", Invertir })
                Afirmar.NoContiene(malo, s, que);
        }

        private static void TextoDeFuera()
        {
            string marcas = "<size=300><color=red>X</color></size>\r\n[IN=UI_Submit] [TICON=1]" + SaltoUnicode + Invertir;
            string enorme = marcas + new string('A', 200000);

            // 1) El nombre del anfitrión que manda la consulta: «CONECTADO CON …» y el texto del corte.
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, enorme));
            DialogoLan d = PantallasLan.DialogoInvitado(b.V);
            Afirmar.Cierto(d != null && b.V.Invitado == EstadoInvitado.Esperando, "esperando");
            Limpio(d.Titulo, "título de «CONECTADO CON …»");
            Afirmar.Cierto(b.V.NombreAnfitrion != null && b.V.NombreAnfitrion.Length <= Nombres.Maximo, "nombre del anfitrión, 16 como mucho: " + (b.V.NombreAnfitrion ?? "null").Length);
            b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, enorme, Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, b.V.Invitado, "entra");
            Limpio(b.V.Texto, "texto de «ENTRANDO EN …»");
            // Lo que se guarda en el .cfg (Recientes): limpio y con tope.
            Reciente r = b.Config.Recientes()[0];
            Limpio(r.NombreAnfitrion, "nombre guardado en Recientes");
            Afirmar.Cierto(r.NombreAnfitrion.Length <= Nombres.Maximo, "nombre guardado, 16 como mucho");
            Afirmar.Cierto(b.Almacen.Valores[ConfiguracionLan.ClaveRecientes].Length < 200, "el .cfg no guarda el nombre entero: " + b.Almacen.Valores[ConfiguracionLan.ClaveRecientes].Length + " caracteres");
            b.Juego.ErrorPendiente = "PhotonDisconnected";
            b.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.SeCorto, b.V.Invitado, "se corta");
            d = PantallasLan.DialogoInvitado(b.V);
            Limpio(d.Texto, "texto de «SE CORTÓ LA CONEXIÓN»");

            // 2) El de la sala (propiedad C5), cuando la consulta no trae el del anfitrión; y la elección entre varias.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            SalaConsultada s1 = Banco.Sala("0_Ana-R1", 1, 40);
            SalaConsultada s2 = Banco.Sala("0_Ana-R2", 4, 40);
            s1.NombreAnfitrionSala = enorme;
            s2.NombreAnfitrionSala = marcas;
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, null, s1, s2));
            Afirmar.Igual(EstadoInvitado.Eligiendo, b.V.Invitado, "dos partidas");
            foreach (BotonLan f in PantallasLan.Unirse(b.V, new CampoDireccion()).Filas)
            {
                Limpio(f.Titulo, "fila de «ELIGE LA PARTIDA»");
                Afirmar.Cierto(f.Titulo.Length <= Nombres.Maximo, "fila, 16 como mucho");
            }
            b.M.Elegir("0_Ana-R2");
            Afirmar.Igual(EstadoInvitado.Llena, b.V.Invitado, "la elegida está llena");
            Limpio(PantallasLan.DialogoInvitado(b.V).Texto, "texto de «LA PARTIDA ESTÁ LLENA»");

            // 3) El nombre de un invitado en «¿CERRAR LA PARTIDA LAN?» del anfitrión.
            Banco h = new Banco();
            h.M.Crear();
            h.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, "<b>Bea</b>[IN=UI_Submit]\n" + new string('B', 100), false, true));
            h.Paso(0.3);
            h.M.CerrarPartida(false);
            d = PantallasLan.DialogoAnfitrion(h.V);
            Afirmar.Igual(Textos.CerrarTitulo, d.Titulo, "pregunta");
            Limpio(d.Texto, "texto de «¿CERRAR LA PARTIDA LAN?»");
            Afirmar.Cierto(h.V.Jugadores[1].Nombre.Length <= Nombres.Maximo, "nombre del invitado, 16 como mucho");

            // 4) Recordar directo (lo que escriba quien sea) y un .cfg viejo o editado a mano: con tope y limpio al leerlo.
            AlmacenMemoria a = new AlmacenMemoria();
            ConfiguracionLan c = new ConfiguracionLan(a, delegate { return new byte[8]; });
            c.Recordar("100.64.1.2", enorme, new string('P', 5000));
            Afirmar.Cierto(a.Valores[ConfiguracionLan.ClaveRecientes].Length < 200, "Recordar con tope: " + a.Valores[ConfiguracionLan.ClaveRecientes].Length);
            a.Valores[ConfiguracionLan.ClaveRecientes] = "100.64.1.2;" + marcas + ";Centre Perks";
            Limpio(c.Recientes()[0].NombreAnfitrion, "nombre leído de un .cfg viejo");

            // 5) El nombre propio hace lo mismo (sin comas, además), sin partir un carácter de dos mitades.
            string m;
            Limpio(Nombres.Limpiar("<b>Ana</b>[TICON=1]" + SaltoUnicode + "x" + Invertir, out m), "nombre propio");
            Afirmar.Igual("b Ana /b TICON=1", Nombres.Limpiar("<b>Ana</b>[TICON=1]", out m), "las marcas se quedan en texto, sin «<» ni «[»");
            string cara = Nombres.Limpiar(new string('a', 15) + "\U0001F600", out m);
            Afirmar.Igual(new string('a', 15), cara, "un emoji que no cabe entero no se parte por la mitad");

            // 6) F8 (verificación de los arreglos, 28-nov): las versiones que manda el otro lado (la del mod, la del juego y,
            // si la consulta no trae esas, la VersionApp de cada sala) acaban en «TENÉIS VERSIONES DISTINTAS…» y en la clave
            // del diálogo, que la interfaz rehace en CADA fotograma: con 2 MB eran cientos de MB de basura por segundo en
            // un proceso de 32 bits (MEDIDO por el verificador: 60 fotogramas, 457 MB). Llegan limpias y con tope.
            string versionMala = marcas + new string('A', 200000);
            for (int caso = 0; caso < 3; caso++)
            {
                Banco v = new Banco();
                v.M.Unirse("100.64.1.2");
                if (caso == 0) v.Responder(Banco.Info(Banco.Version, versionMala, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
                else if (caso == 1) v.Responder(Banco.Info(versionMala, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
                else
                {
                    SalaConsultada s = Banco.Sala("0_Ana-R1", 1, 40);
                    s.VersionApp = versionMala + "_1.81b1";
                    v.Responder(Banco.Info(null, null, "Ana", s));
                }
                string que = new string[] { "VersionMod", "VersionJuego", "VersionApp de la sala" }[caso];
                Afirmar.Igual(EstadoInvitado.OtraVersion, v.V.Invitado, que + ": otra versión");
                DialogoLan dv = PantallasLan.DialogoInvitado(v.V);
                Afirmar.Cierto(dv != null, que + ": sale el diálogo");
                Limpio(dv.Texto, que + ": texto de «TENÉIS VERSIONES DISTINTAS…»");
                Afirmar.Cierto(dv.Texto.Length <= 300, que + ": texto acotado (" + dv.Texto.Length + " caracteres)");
                Afirmar.Cierto(dv.Clave.Length <= 600, que + ": la clave que se rehace en cada fotograma, acotada (" + dv.Clave.Length + " caracteres)");
                string suya = caso == 0 ? v.V.VersionModAnfitrion : v.V.VersionJuegoAnfitrion;
                Afirmar.Cierto(suya != null && suya.Length <= 64, que + ": la versión del otro, 64 como mucho (" + (suya ?? "null").Length + ")");
                foreach (char ch in suya)
                    Afirmar.Cierto(char.IsLetterOrDigit(ch) && ch < 128 || ch == '.' || ch == '_' || ch == '-', que + ": solo letras, cifras, «.», «_» y «-» («" + ch + "»)");
            }
            // Las de verdad pasan tal cual y siguen casando: la del juego tiene 45 caracteres y la VersionApp de una sala 52
            // (MEDIDO en el juego: comentario de OpcionesServidor.MaximoBytesCadena). Con un tope de 32, toda partida sería
            // «otra versión del juego».
            Banco w = new Banco();
            w.M.Unirse("100.64.1.2");
            w.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, w.V.Invitado, "la misma versión de verdad (" + Banco.Version.Length + " y " + (Banco.Version + "_1.81b1").Length + " caracteres) entra");
            w = new Banco();
            w.M.Unirse("100.64.1.2");
            w.Responder(Banco.Info("Escapists2_Desktop_Crossplay_Final_1.0.700000", "0.2.0-beta_1", "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            Afirmar.Igual("0.2.0-beta_1", w.V.VersionModAnfitrion, "una versión del mod normal se enseña igual");
            Afirmar.Igual("Escapists2_Desktop_Crossplay_Final_1.0.700000", w.V.VersionJuegoAnfitrion, "y una del juego también");
        }

        // ------------------------------------------------------------------ P52 (C6)

        private const string EstadoLanNombre = "EscapistsLAN.Juego.EstadoLan";

        private static MethodDefinition Buscar(TypeDefinition t, string nombre)
        {
            Afirmar.Cierto(t != null, "no encuentro la clase de " + nombre + " en la DLL");
            foreach (MethodDefinition m in t.Methods) if (m.Name == nombre) return m;
            throw new FalloPrueba("no encuentro " + t.Name + "." + nombre + " en la DLL");
        }

        private static void SilencioDeLaPausa()
        {
            string dll = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\plugin\bin\EscapistsLAN.dll"));
            Afirmar.Cierto(File.Exists(dll), "no está " + dll + ": probar-plugin.ps1 compila el plugin antes de las pruebas");
            // Leído de la DLL: a qué función de EstadoLan le pasa Pre_ModoDeLaPausa el modo elegido antes de su guarda (la
            // guarda sale con el modo LAN apagado, que es justo cuando hace falta) y cómo enciende JuegoReal.ActivarLan el LAN.
            string avisoDelModo = null;
            List<string> alEncender = new List<string>();
            bool activoAPelo = false;
            ReaderParameters lectura = new ReaderParameters();
            lectura.ReadingMode = ReadingMode.Immediate;
            using (ModuleDefinition modulo = ModuleDefinition.ReadModule(dll, lectura))
            {
                MethodDefinition pre = Buscar(modulo.GetType("EscapistsLAN.Juego.Parches"), "Pre_ModoDeLaPausa");
                Instruction anterior = null;
                foreach (Instruction i in pre.Body.Instructions)
                {
                    FlowControl fc = i.OpCode.FlowControl;
                    if (fc == FlowControl.Branch || fc == FlowControl.Cond_Branch || fc == FlowControl.Return) break;
                    MethodReference llamado = i.Operand as MethodReference;
                    if (i.OpCode.Code == Code.Call && llamado != null && llamado.DeclaringType.FullName == EstadoLanNombre && llamado.Parameters.Count == 1
                        && anterior != null && anterior.OpCode.Code == Code.Ldarg_1)
                    {
                        avisoDelModo = llamado.Name;
                        break;
                    }
                    anterior = i;
                }
                MethodDefinition activar = Buscar(modulo.GetType("EscapistsLAN.Juego.JuegoReal"), "ActivarLan");
                foreach (Instruction i in activar.Body.Instructions)
                {
                    MethodReference llamado = i.Operand as MethodReference;
                    FieldReference campo = i.Operand as FieldReference;
                    if (i.OpCode.Code == Code.Call && llamado != null && llamado.DeclaringType.FullName == EstadoLanNombre && llamado.Parameters.Count == 0)
                        alEncender.Add(llamado.Name);
                    if (i.OpCode.Code == Code.Stsfld && campo != null && campo.DeclaringType.FullName == EstadoLanNombre && campo.Name == "Activo")
                        activoAPelo = true;
                }
            }

            // EstadoLan y Pre_ClavesDeLaPausa no nombran nada del juego (P32): se pueden llamar sin él.
            Assembly plugin = Assembly.LoadFrom(dll);
            Type estado = plugin.GetType(EstadoLanNombre, true);
            MethodInfo claves = plugin.GetType("EscapistsLAN.Juego.Parches", true).GetMethod("Pre_ClavesDeLaPausa", BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo callar = estado.GetMethod("CallarClavesDeLaPausa", BindingFlags.Public | BindingFlags.Static);
            FieldInfo activo = estado.GetField("Activo", BindingFlags.Public | BindingFlags.Static);
            Afirmar.Cierto(claves != null && callar != null && activo != null, "Pre_ClavesDeLaPausa, CallarClavesDeLaPausa y Activo");
            Func<bool> dejaPasar = delegate { return (bool)claves.Invoke(null, null); }; // true = el juego aplica OnKeysRetrived
            try
            {
                activo.SetValue(null, false);
                // Lo de antes: tras LOCAL desde la pausa (JuegoReal.ALocal), OnKeysRetrived callado y MODO dice «LOCAL».
                callar.Invoke(null, new object[] { 5000 });
                Afirmar.Cierto(!dejaPasar(), "recién vuelto a LOCAL: OnKeysRetrived callado");
                Afirmar.Cierto(avisoDelModo != null, "Pre_ModoDeLaPausa no le pasa a EstadoLan el modo elegido antes de su guarda: con el LAN ya apagado, "
                                                     + "PRIVADA o PÚBLICA en esos 5 s dejan la sala de la nube sin tipo ni contraseña");
                MethodInfo aviso = estado.GetMethod(avisoDelModo, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                aviso.Invoke(null, new object[] { 0 });
                Afirmar.Cierto(!dejaPasar(), "LOCAL otra vez: sigue callado");
                foreach (int indice in new int[] { 1, 2 })
                {
                    callar.Invoke(null, new object[] { 5000 });
                    aviso.Invoke(null, new object[] { indice });
                    Afirmar.Cierto(dejaPasar(), "elegido el modo " + indice + " (" + (indice == 1 ? "PÚBLICA" : "PRIVADA") + "): el juego aplica sus claves");
                }
                // El modo LAN se vuelve a encender (JuegoReal.ActivarLan) dentro de esos 5 s.
                callar.Invoke(null, new object[] { 5000 });
                bool encendido = false;
                foreach (string n in alEncender)
                {
                    MethodInfo f = estado.GetMethod(n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    if (f == null || f.ReturnType != typeof(void)) continue;
                    f.Invoke(null, null);
                    if ((bool)activo.GetValue(null))
                    {
                        encendido = true;
                        break;
                    }
                }
                if (!encendido)
                {
                    Afirmar.Cierto(activoAPelo, "no encuentro cómo enciende JuegoReal.ActivarLan el modo LAN");
                    activo.SetValue(null, true); // lo que hace ActivarLan: «EstadoLan.Activo = true»
                }
                Afirmar.Cierto(dejaPasar(), "con el modo LAN encendido otra vez (JuegoReal.ActivarLan), OnKeysRetrived sigue callado");
            }
            finally
            {
                activo.SetValue(null, false);
                callar.Invoke(null, new object[] { -1 });
                dejaPasar();
            }
        }

        // ------------------------------------------------------------------ P55 (F1, F2)

        /// <summary>Lo que hace ConsultorReal en su hilo con el último pedido del modelo, contra lo que escuche de verdad.</summary>
        private static RespuestaConsulta ConsultarDeVerdad(Banco b)
        {
            Pedido q = b.Consultor.Ultimo;
            RespuestaConsulta r = ConsultaLan.Consultar(q.Ip, q.Puerto, 3000, q.Nombre);
            b.Responder(r);
            return r;
        }

        private static void CierreMudoNoEsRechazo()
        {
            // F1 (V1): el anfitrión admite al invitado, pero el tope de conexiones está lleno y Nucleo.Aceptar cierra sin un
            // byte. Con «NO TE DEJA ENTRAR · Dile que mire su pantalla», los dos buscarían un botón que no existe. El tope se
            // queda con su cierre mudo (decisión del coordinador): para el invitado es «otro programa».
            Servidor s = ServidorEnElBucle(delegate (OpcionesServidor o)
            {
                o.SoloRedesPrivadas = false;
                o.MaximoConexiones = 0; // como con las 32 ya abiertas
            });
            try
            {
                string dir = "127.0.0.1:" + s.ObtenerEstado().PuertoMaestro;
                Banco b = new Banco();
                b.M.Unirse(dir);
                RespuestaConsulta r = ConsultarDeVerdad(b);
                Afirmar.Igual(EstadoInvitado.NoEsPartidaLan, b.V.Invitado, "tope lleno (la consulta dio " + r.Resultado + ": " + r.Detalle + ")");
                Afirmar.Igual(Textos.NoEsPartidaTitulo(dir), b.V.Titulo, "título");
                Afirmar.Igual(Textos.NoEsPartidaTexto, b.V.Texto, "«… Comprueba la dirección y el puerto»");
                Afirmar.Igual(0, s.ObtenerEstado().RechazadasPorFiltro.Count, "y el anfitrión no tiene a quién dejar entrar");
            }
            finally
            {
                s.Detener();
            }

            // F2 (V2): cualquier programa que acepta la conexión y la cierra en cuanto llega (muchos servicios binarios).
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int p = ((IPEndPoint)l.LocalEndpoint).Port;
            Thread h = new Thread(delegate ()
            {
                try { Socket c = l.AcceptSocket(); c.Close(); }
                catch (Exception) { }
            });
            h.IsBackground = true;
            h.Start();
            try
            {
                Banco b = new Banco();
                b.M.Unirse("127.0.0.1:" + p);
                RespuestaConsulta r = ConsultarDeVerdad(b);
                Afirmar.Igual(EstadoInvitado.NoEsPartidaLan, b.V.Invitado, "programa ajeno que acepta y cierra (la consulta dio " + r.Resultado + ": " + r.Detalle + ")");
                Afirmar.Igual(TipoAccion.CambiarDireccion, b.V.Acciones[0].Accion, "«Cambiar dirección», el primero");
            }
            finally
            {
                l.Stop();
            }
        }

        // ------------------------------------------------------------------ P56 (F7)

        private static void PuertoDeJuego()
        {
            // F7 (V6): el invitado escribe el puerto de juego (el del anfitrión + 1). La escucha de juego contestaba a la
            // consulta como el maestro y el invitado esperaba la partida ahí: nunca veía que el puerto estaba mal.
            Servidor s = ServidorEnElBucle(delegate (OpcionesServidor o)
            {
                o.VersionJuego = Banco.Version;
                o.VersionMod = Banco.Mod;
                o.NombreAnfitrion = "Ana";
            });
            try
            {
                int p = s.ObtenerEstado().PuertoMaestro;
                string dir = "127.0.0.1:" + (p + 1);
                Banco b = new Banco();
                b.M.Unirse(dir);
                RespuestaConsulta r = ConsultarDeVerdad(b);
                Afirmar.Igual(EstadoInvitado.NoEsPartidaLan, b.V.Invitado, "el puerto de juego (la consulta dio " + r.Resultado + ": " + r.Detalle + ")");
                Afirmar.Igual(Textos.NoEsPartidaTitulo(dir), b.V.Titulo, "título");
                Afirmar.Igual(Textos.NoEsPartidaTexto, b.V.Texto, "«… Comprueba la dirección y el puerto»");
                Afirmar.Igual(0, b.Juego.Ordenes.Count, "sin tocar el juego");
                // El del anfitrión, sí: contesta y espera a que empiece.
                b = new Banco();
                b.M.Unirse("127.0.0.1:" + p);
                r = ConsultarDeVerdad(b);
                Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "el puerto del anfitrión (la consulta dio " + r.Resultado + ": " + r.Detalle + ")");
            }
            finally
            {
                s.Detener();
            }
        }

        // ------------------------------------------------------------------ P57 (F3)

        private static void VolverAEntrarPorSuAccion()
        {
            // F3 (V3): el escenario de P49, pero pulsando la ficha por la acción que declara (ApiLan.Ejecutar("VolverAEntrar"),
            // lo que usa el laboratorio, o cualquier código que pulse la ficha por su Accion).
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            b.M.Cancelar();
            b.Juego.AlMenu();
            b.Paso(1);
            b.M.Unirse("10.0.0.99");
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            b.M.Cancelar();
            b.Paso(1);
            ContenidoInicio i = PantallasLan.Inicio(b.V, true);
            Afirmar.Igual("Partida de Ana · 100.64.1.2 · Centre Perks", i.Volver.Detalle, "la ficha enseña la partida de Ana");
            Afirmar.Igual(TipoAccion.VolverAEntrar, i.Volver.Accion, "y declara VolverAEntrar");
            int antes = b.Consultor.Pedidos.Count;
            b.M.Ejecutar(i.Volver.Accion);
            Afirmar.Igual(antes + 1, b.Consultor.Pedidos.Count, "pregunta");
            Afirmar.Igual("100.64.1.2", b.Consultor.Ultimo.Ip, "la acción de la ficha va a la que enseña, no a 10.0.0.99");
            Afirmar.Igual("LLAMANDO A 100.64.1.2", b.V.Titulo, "«LLAMANDO A» la de Ana");

            // En «SE CORTÓ LA CONEXIÓN», su «Volver a entrar» (la misma acción) vuelve a la partida que se cortó, también si
            // no se pudo guardar en Recientes (el .cfg bloqueado un momento, P33).
            Banco c = new Banco();
            c.M.Unirse("100.64.1.2");
            c.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 40)));
            c.M.Cancelar();
            c.Juego.AlMenu();
            c.Paso(1);
            c.Almacen.FallarEn = ConfiguracionLan.ClaveRecientes;
            c.M.Unirse("100.64.7.7");
            c.Responder(Banco.Info(Banco.Version, Banco.Mod, "Bea", Banco.Sala("0_Bea-R1", 1, 40)));
            Afirmar.Igual(EstadoInvitado.Entrando, c.V.Invitado, "entra en la de Bea");
            c.Juego.ErrorPendiente = "PhotonDisconnected";
            c.Paso(0.3);
            Afirmar.Igual(EstadoInvitado.SeCorto, c.V.Invitado, "se corta");
            Afirmar.Igual("100.64.1.2", c.V.Recientes[0].Direccion, "la última guardada es otra");
            antes = c.Consultor.Pedidos.Count;
            c.M.Ejecutar(TipoAccion.VolverAEntrar);
            Afirmar.Igual(antes + 1, c.Consultor.Pedidos.Count, "pregunta otra vez");
            Afirmar.Igual("100.64.7.7", c.Consultor.Ultimo.Ip, "a la partida que se cortó");
        }

        // ------------------------------------------------------------------ P58 (F5)

        private static Banco AnfitrionPreguntando(string modo)
        {
            Banco h = new Banco();
            h.M.Crear();
            h.Juego.EnSala("0_Ana-R1", modo, new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, "Bea", false, true));
            h.Paso(0.3);
            h.M.CerrarPartida(false);
            Afirmar.Cierto(h.V.PidiendoConfirmarCierre, modo + ": pregunta con Bea dentro");
            DialogoLan d = PantallasLan.DialogoAnfitrion(h.V);
            Afirmar.Cierto(d != null && d.Titulo == Textos.CerrarTitulo, modo + ": «¿CERRAR LA PARTIDA LAN?»");
            return h;
        }

        private static void PreguntaDeCerrarCaduca()
        {
            // F5: con «¿CERRAR LA PARTIDA LAN?» abierto la prisión acaba (fuga o resultados) sin que se pulse nada. El juego
            // oculta la caja (ReleaseAll), la interfaz la vuelve a pedir y el juego la enseña sobre los resultados o en el
            // menú, de una prisión que ya no existe: el modelo seguía preguntando.
            Banco h = AnfitrionPreguntando(ModeloLan.ModoEnPrision);
            h.Juego.Foto.Modo = "END_LEVEL"; // Bea sigue en la sala mientras salen los resultados
            h.Paso(0.3);
            Afirmar.Cierto(!h.V.PidiendoConfirmarCierre, "acabada la prisión, la pregunta se anula");
            Afirmar.Cierto(PantallasLan.DialogoAnfitrion(h.V) == null, "sin diálogo que volver a pedir");
            Afirmar.Igual(EstadoAnfitrion.Encendida, h.V.Anfitrion, "la partida LAN no se cierra sola");
            Afirmar.Cierto(h.Servidor.EnMarcha && h.Juego.Cuenta("VolverALocal") == 0 && h.Juego.Cuenta("Salir") == 0, "ni se toca el juego");
            h.Juego.AlMenu();
            h.Paso(0.3);
            Afirmar.Cierto(!h.V.PidiendoConfirmarCierre, "tampoco vuelve en el menú");

            // Bea se va con la pregunta abierta: ya no hay a quién echar.
            Banco g = AnfitrionPreguntando(ModeloLan.ModoEnPrision);
            g.Juego.EnSala("0_Ana-R1", ModeloLan.ModoEnPrision, new JugadorJuego(1, "Ana", true, true));
            g.Paso(0.3);
            Afirmar.Cierto(!g.V.PidiendoConfirmarCierre, "sin invitados, la pregunta se anula");
            Afirmar.Cierto(PantallasLan.DialogoAnfitrion(g.V) == null, "sin diálogo");

            // Mientras tiene sentido, sigue: en la prisión con Bea dentro, y en la sala del menú (versus) con Bea dentro.
            foreach (string modo in new string[] { ModeloLan.ModoEnPrision, ModeloLan.ModoMenu })
            {
                Banco f = AnfitrionPreguntando(modo);
                f.Paso(0.3);
                f.Paso(0.3);
                Afirmar.Cierto(f.V.PidiendoConfirmarCierre, modo + ": con Bea dentro, la pregunta sigue");
                f.M.Ejecutar(TipoAccion.SeguirJugando);
                Afirmar.Cierto(!f.V.PidiendoConfirmarCierre, modo + ": «Seguir jugando» la quita");
            }
        }

        // ------------------------------------------------------------------ P59 (F6)

        private static void PuertoQueNoSePudoGuardar()
        {
            // R1 (verificación de la última tanda): enciende con el puerto pedido (5057) justo cuando el .cfg está bloqueado;
            // se olvidaba sin aviso y la próxima partida volvía al 5055: los amigos que apuntaron «:5057» ya no entraban.
            // Decisión: se reintenta mientras siga encendida con él (no en cada lectura) y no se da por guardado hasta que se
            // guarde.
            Banco b = new Banco();
            b.Servidor.Fallo = SocketError.AddressAlreadyInUse;
            b.M.Crear();
            b.Servidor.Fallo = null;
            b.Almacen.FallarEn = ConfiguracionLan.ClavePuerto;
            b.M.Ejecutar(TipoAccion.UsarOtroPuerto);
            Afirmar.Igual(EstadoAnfitrion.Encendida, b.V.Anfitrion, "encendida en 5057 aunque el .cfg esté bloqueado");
            Afirmar.Igual(5057, b.V.Puerto, "la vista enseña el que usa");
            for (int i = 0; i < 5; i++) b.Paso(0.05);
            b.Almacen.FallarEn = null;
            b.Paso(ModeloLan.SegundosEntreReintentosDePuerto + 0.1);
            Afirmar.Igual(5057, b.Config.Puerto, "en cuanto se puede, se guarda");
            b.M.CerrarPartida(true);
            Afirmar.Igual(5057, b.Config.Puerto, "y se queda para la próxima");

            // No se reintenta en cada lectura: con el .cfg bloqueado y muchas lecturas seguidas, pocos intentos.
            Banco c = new Banco();
            c.M.CambiarPuerto(6000);
            c.Almacen.FallarEn = ConfiguracionLan.ClavePuerto;
            c.M.Crear();
            Afirmar.Igual(EstadoAnfitrion.Encendida, c.V.Anfitrion, "encendida en 6000");
            int intentos = 0;
            c.Almacen.AlFallar = delegate { intentos++; };
            for (int i = 0; i < 100; i++) c.Paso(0.01); // 1 s de lecturas
            Afirmar.Cierto(intentos <= 2, "reintenta como mucho una vez por " + ModeloLan.SegundosEntreReintentosDePuerto + " s: " + intentos + " intentos en 1 s");
            // Si se cierra sin haberlo podido guardar, se deja de intentar (no se guarda un puerto que ya no se usa).
            c.M.CerrarPartida(true);
            c.Almacen.FallarEn = null;
            c.Paso(ModeloLan.SegundosEntreReintentosDePuerto + 0.1);
            Afirmar.Cierto(c.Config.Puerto != 6000, "tras cerrar sin haberlo guardado, no se guarda solo más tarde");
        }

        private static void PuertoSoloAlEncender()
        {
            // F6 (V4): el puerto 5055 en un rango reservado por Windows (AccessDenied, bloques de 100 o más): CREAR,
            // «Usar otro puerto» (5057, también reservado) y «Cancelar». El 5057 se quedaba en el .cfg para siempre y la
            // próxima partida, ya con el 5055 libre, encendía en 5057: los amigos que llaman a «100.x.y.z» (5055) no la
            // encontraban. Decisión del coordinador: el puerto se guarda solo cuando la partida enciende con él.
            Banco b = new Banco();
            int antes = b.Config.Puerto;
            b.Servidor.Fallo = SocketError.AccessDenied;
            b.M.Crear();
            b.M.Ejecutar(TipoAccion.UsarOtroPuerto);
            Afirmar.Igual(5057, b.V.PuertoQueFallo, "probó el 5057");
            b.M.Ejecutar(TipoAccion.Cancelar);
            Afirmar.Igual("Arrancar 5055, Arrancar 5057", string.Join(", ", b.Servidor.Llamadas.ToArray()), "los dos intentos");
            Afirmar.Igual(antes, b.Config.Puerto, "Cancelar deja el puerto como antes de CREAR");
            b.Servidor.Fallo = null;
            b.M.Crear();
            Afirmar.Igual("Arrancar " + antes, b.Servidor.Llamadas[b.Servidor.Llamadas.Count - 1], "la próxima vez, con el de siempre");

            // Si enciende con el otro puerto, ese sí se guarda (P06) y sigue después de cerrar.
            Banco c = new Banco();
            c.Servidor.Fallo = SocketError.AddressAlreadyInUse;
            c.M.Crear();
            c.Servidor.Fallo = null;
            c.M.Ejecutar(TipoAccion.UsarOtroPuerto);
            Afirmar.Igual(EstadoAnfitrion.Encendida, c.V.Anfitrion, "encendida en 5057");
            Afirmar.Igual(5057, c.Config.Puerto, "el que encendió se guarda");
            c.M.CerrarPartida(true);
            Afirmar.Igual(5057, c.Config.Puerto, "y se queda al cerrar");

            // Cambiado a mano (ApiLan.CambiarPuerto): la pantalla enseña el que se usará, pero el .cfg no cambia hasta encender.
            Banco d = new Banco();
            d.M.CambiarPuerto(6000);
            Afirmar.Igual(antes, d.Config.Puerto, "sin encender, el .cfg no cambia");
            Afirmar.Igual(6000, d.V.Puerto, "la vista enseña el que se usará");
            d.M.Crear();
            Afirmar.Igual("Arrancar 6000", d.Servidor.Llamadas[d.Servidor.Llamadas.Count - 1], "enciende con él");
            Afirmar.Igual(6000, d.Config.Puerto, "y al encender se guarda");
            // Si no enciende y se va a unirse a otra partida, tampoco queda guardado.
            Banco e = new Banco();
            e.Servidor.Fallo = SocketError.AccessDenied;
            e.M.CambiarPuerto(6100);
            e.M.Crear();
            e.M.Unirse("100.64.1.2");
            Afirmar.Igual(antes, e.Config.Puerto, "Unirse tras no poder encender: el .cfg no cambia");
            e.M.Cancelar();
            e.Servidor.Fallo = null;
            e.M.Crear();
            Afirmar.Igual("Arrancar " + antes, e.Servidor.Llamadas[e.Servidor.Llamadas.Count - 1], "y la próxima vez, el de siempre");
        }

        // ------------------------------------------------------------------ P60 (F9)

        private static void PrisionDelEditor()
        {
            // Una prisión de «Prisiones personalizadas» pone en la sala su título libre: se enseñaba sin nombre (F9 no lo
            // traduce). Ahora, su título limpio (sin «< > [ ]», controles ni saltos de línea, 32 como mucho) sin pasar por la
            // tabla de textos, en «ENTRANDO EN …» y en Recientes.
            string titulo = "Mi Cárcel <b>de</b> [IN=x] Prueba\ncon un nombre larguísimo de verdad";
            string limpio = TextoSeguro.TituloDePrision(titulo);
            Afirmar.Cierto(limpio != null && limpio.StartsWith("Mi Cárcel"), "queda el título: «" + limpio + "»");
            Afirmar.Cierto(limpio.Length <= TextoSeguro.MaximoTituloPrision, "32 como mucho: " + (limpio ?? "").Length);
            Afirmar.Cierto(limpio.IndexOfAny(new[] { '<', '>', '[', ']', '\n' }) < 0, "sin marcas ni saltos: «" + limpio + "»");
            Banco e = new Banco();
            e.M.Unirse("100.64.1.2");
            SalaConsultada s = Banco.Sala("0_Ana-R1", 1, 40);
            s.ClavePrision = titulo;
            e.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", s));
            Afirmar.Igual(EstadoInvitado.Entrando, e.V.Invitado, "entra");
            Afirmar.Igual(Textos.EntrandoTitulo(limpio), e.V.Titulo, "ENTRANDO EN <su título>");
            Afirmar.Igual(0, e.Juego.Traducidas.Count, "sin la tabla de textos del juego");
            Afirmar.Igual(limpio, e.Config.Recientes()[0].Prision, "en Recientes, su título");
            // Una prisión del juego se sigue traduciendo.
            Banco g = new Banco();
            g.M.Unirse("100.64.1.2");
            SalaConsultada sg = Banco.Sala("0_Ana-R1", 1, 40);
            sg.ClavePrision = "Text.Prison.Centre_Perks";
            g.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", sg));
            Afirmar.Igual(1, g.Juego.Traducidas.Count, "la del juego, sí se traduce");
        }

        private static void ClaveDePrision()
        {
            // F9: la clave de la prisión que manda quien contesta (propiedad «12» de la sala) va a Localization.Get, y el
            // juego guarda para siempre cada clave que no conoce (EDITOR_MISSING_TAGS y _VERBOSE, estáticas: Localization.cs
            // :433-441). Una distinta de varios MB en cada consulta (cada 2 s esperando, varias veces por segundo eligiendo)
            // eran megas que no se sueltan en un proceso de 32 bits. Las de verdad (MEDIDO en resources.assets del juego, 28-nov:
            // 4 283 claves, la más larga de 59 caracteres; las 31 de prisiones, «Text.Prison.<nombre>» con letras, cifras y
            // «_», p. ej. «Text.Prison.Centre_Perks», que es la que guarda CenterPerks_FrontendLevelData).
            string[] malas =
            {
                "Text.Prison." + new string('A', 2000000),   // varios MB
                "Text.Prison." + new string('A', 53),        // 65: una más que el tope
                "Text.Prison.<b>X</b>",                      // con lo que no lleva una clave
                "Text.Prison.Centre Perks",
                "Text.Prison.[IN=UI_Submit]",
                "Mi prisión del editor",                     // título libre de una prisión del editor
                "Text.Dialog.Ok",                            // otra clave del juego, pero no de prisión
                "Text.Prison.",
            };
            foreach (string mala in malas)
            {
                string que = "«" + (mala.Length > 40 ? mala.Substring(0, 40) + "…(" + mala.Length + ")" : mala) + "»";
                Banco b = new Banco();
                b.M.Unirse("100.64.1.2");
                SalaConsultada s = Banco.Sala("0_Ana-R1", 1, 13); // el anfitrión aún en el menú: «está cargando…»
                s.ClavePrision = mala;
                b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", s));
                Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, que + ": esperando");
                Afirmar.Igual(0, b.Juego.Traducidas.Count, que + ": no llega a la tabla de textos del juego");
                // CAMBIO DE REQUISITO (28-nov, decisión del coordinador, prisiones del editor): lo que no es una clave del
                // juego se enseña como título limpio (TextoSeguro.TituloDePrision), sin pasar por la tabla de textos; antes,
                // sin prisión.
                Afirmar.Igual(Textos.EsperandoCargandoTexto(TextoSeguro.TituloDePrision(mala)), b.V.Texto, que + ": se enseña su título limpio, sin traducir");
                // Eligiendo, la vista se rehace varias veces por segundo con la prisión de cada sala.
                Banco e = new Banco();
                e.M.Unirse("100.64.1.2");
                SalaConsultada s1 = Banco.Sala("0_Ana-R1", 1, 40);
                SalaConsultada s2 = Banco.Sala("0_Ana-R2", 1, 40);
                s1.ClavePrision = mala;
                s2.ClavePrision = "2" + mala; // otra distinta y tan mala («Text.Prison.» + "2" sí tendría la forma)
                e.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", s1, s2));
                Afirmar.Igual(EstadoInvitado.Eligiendo, e.V.Invitado, que + ": eligiendo");
                for (int i = 0; i < 8; i++) e.Paso(0.25);
                Afirmar.Igual(0, e.Juego.Traducidas.Count, que + ": eligiendo, tampoco");
                e.M.Elegir("0_Ana-R1");
                Afirmar.Igual(EstadoInvitado.Entrando, e.V.Invitado, que + ": entra");
                Afirmar.Igual(0, e.Juego.Traducidas.Count, que + ": ni al entrar");
                Afirmar.Igual(TextoSeguro.TituloDePrision(mala), e.Config.Recientes()[0].Prision, que + ": en Recientes, el título limpio (cambio de requisito, arriba)");
            }
            // Las que tienen la forma de una del juego, sí (también la de 64 justos).
            foreach (string buena in new string[] { "Text.Prison.CentrePerks", "Text.Prison.Centre_Perks", "Text.Prison.DLC02", "Text.Prison." + new string('A', 52) })
            {
                Banco b = new Banco();
                b.M.Unirse("100.64.1.2");
                SalaConsultada s = Banco.Sala("0_Ana-R1", 1, 13);
                s.ClavePrision = buena;
                b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", s));
                Afirmar.Cierto(b.Juego.Traducidas.Contains(buena), "«" + buena + "» (" + buena.Length + "): se traduce");
            }
            Banco c = new Banco();
            c.M.Unirse("100.64.1.2");
            c.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana", Banco.Sala("0_Ana-R1", 1, 13)));
            Afirmar.Igual(Textos.EsperandoCargandoTexto("Centre Perks"), c.V.Texto, "y se enseña traducida");
        }
    }
}
