// Bloque V del dueño (27-nov): «que se pueda usar con cualquier VPN como el ZeroTier One, etc.». V1 = lado del invitado:
// cualquier IPv4 de cuatro números (la de rango raro, con aviso y sin impedir), tres intentos en «Conectando» antes de
// «no responde» (una VPN recién abierta pierde el primer paquete) y «No le dejan» cuando su PC contesta y corta.
// Textos: docs\DISENO-PANEL.md, filas «Dirección rara», «Sin respuesta (tras 3 intentos)» y «No le dejan».
using System.Collections.Generic;
using System.Net;
using EscapistsLAN.Logica;
using ServidorLan;

namespace PruebasPlugin
{
    internal static class PruebasCualquierVpn
    {
        public static void Registrar()
        {
            Programa.Registrar("P37 invitado: dirección de rango raro admitida con aviso, sin impedir unirse (V1)", DireccionRara);
            Programa.Registrar("P38 invitado: tres intentos en «Conectando»; «no le dejan» si su PC corta (V1)", TresIntentos);
            Programa.Registrar("P42 anfitrión: dirección de cualquier VPN (nombre, tipo o descripción) con cualquier rango (V2)", AdaptadoresDeVpn);
            Programa.Registrar("P43 anfitrión: VPN de confianza al servidor; rechazo visible; «dejarle entrar» lo permite y lo guarda (V2)", RechazoYPermiso);
            Programa.Registrar("P44 anfitrión: «ya le ven» con el nombre de quien busca; «nadie le ve» a los 45 s (V2)", YaLeVen);
            Programa.Registrar("P45 invitado: la consulta lleva su nombre LAN (V1)", ConsultaConNombre);
            Programa.Registrar("P46 pantalla del anfitrión: puerto distinto, caja de quién le ve, fila y diálogo del rechazado", PantallaAnfitrionV);
        }

        private static void PantallaAnfitrionV()
        {
            Banco b = new Banco();
            b.M.Crear();
            b.Paso(1);
            ContenidoAnfitrion c = PantallasLan.Anfitrion(b.V, 0, false);
            Afirmar.Igual("DICTA ESTA DIRECCIÓN A TUS AMIGOS", c.Encabezado, "puerto de siempre");
            Afirmar.Igual("AÚN NO HA ENTRADO NADIE", c.NadieTitulo, "caja: nadie aún"); // en mayúsculas como sus hermanas (revisión f2-3, V7: cambio de requisito)
            Afirmar.Cierto(c.Rechazado == null, "sin fila de rechazado");
            // Puerto distinto: se dicta también.
            b.M.CerrarPartida(true);
            b.M.CambiarPuerto(5057);
            b.M.Crear();
            c = PantallasLan.Anfitrion(b.V, 0, false);
            Afirmar.Igual(Textos.DictaConPuerto, c.Encabezado, "dicta también el puerto");
            Afirmar.Igual("Por tu VPN (Tailscale) · tus amigos escriben también el 5057", c.Explicacion, "línea del diseño");
            Afirmar.Igual("5057", c.Puerto, "casilla PUERTO");
            // Ya le ven, con nombre.
            DireccionVista q = new DireccionVista();
            q.Direccion = IPAddress.Parse("100.64.1.2");
            q.Nombre = "Dormilona9";
            q.HaceMs = 500;
            b.Servidor.EstadoFalso.ConsultasDeOtros.Add(q);
            b.Paso(1.1);
            c = PantallasLan.Anfitrion(b.V, 0, false);
            Afirmar.Igual("DORMILONA9 TE ESTÁ ESPERANDO", c.NadieTitulo, "ya le ven");
            Afirmar.Igual(Textos.YaLeVenTexto, c.NadieTexto, "texto");
            // Rechazado: fila y diálogo con el foco en «No dejarle».
            DireccionVista r = new DireccionVista();
            r.Direccion = IPAddress.Parse("81.40.9.9");
            b.Servidor.EstadoFalso.RechazadasPorFiltro.Add(r);
            b.Paso(1.1);
            c = PantallasLan.Anfitrion(b.V, 0, false);
            Afirmar.Igual("NO SE DEJÓ ENTRAR A 81.40.9.9", c.Rechazado.Titulo, "fila");
            Afirmar.Igual("81.40.9.9", c.RechazadoIp, "con su dirección");
            Afirmar.Cierto(PantallasLan.DialogoPermitir(b.V) == null, "sin preguntar aún");
            b.M.PedirDejarEntrar(c.RechazadoIp);
            DialogoLan d = PantallasLan.DialogoPermitir(b.V);
            Afirmar.Igual("¿DEJAR ENTRAR A 81.40.9.9?", d.Titulo, "título");
            Afirmar.Igual(TipoAccion.NoDejarEntrar, d.Botones[0].Accion, "el primero (el foco), «No dejarle»");
            Afirmar.Igual(TipoAccion.DejarEntrar, d.Botones[1].Accion, "el segundo, «Dejarle entrar»");
        }

        private static string Orden(List<DireccionLocal> d)
        {
            string s = "";
            foreach (DireccionLocal x in d) s += x.Red + ":" + x.Ip + " ";
            return s.Trim();
        }

        private static void AdaptadoresDeVpn()
        {
            List<InterfazLocal> l = new List<InterfazLocal>();
            l.Add(new InterfazLocal("Wi-Fi", "Intel(R) Wi-Fi 6", "Wireless80211", "192.168.1.20"));
            l.Add(new InterfazLocal("ZeroTier One [8056c2e21c000001]", "ZeroTier Virtual Port", "Ethernet", "28.14.6.7"));   // ZeroTier con rango «de internet»
            l.Add(new InterfazLocal("Ethernet 3", "WireGuard Tunnel", "Unknown", "10.66.0.2"));                               // por la descripción
            l.Add(new InterfazLocal("ProtonVPN TUN", "TAP-Windows Adapter V9", "Ethernet", "44.5.6.7"));                     // tap / tun, rango público
            l.Add(new InterfazLocal("Conexión 7", "Sin nombre útil", "Tunnel", "172.20.1.9"));                              // por el tipo
            l.Add(new InterfazLocal("Ethernet", "Realtek PCIe GbE", "Ethernet", "81.40.1.2"));                               // PC directo a internet
            l.Add(new InterfazLocal("Módem", "Adaptador con IP pública", "Ppp", "81.40.1.3"));                               // PPPoE con IP pública
            l.Add(new InterfazLocal("VPN del trabajo", "WAN Miniport (PPTP)", "Ppp", "10.200.0.5"));                         // PPP de VPN
            l.Add(new InterfazLocal("vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter", "Ethernet", "172.31.0.1"));
            List<DireccionLocal> d = Direcciones.DelAnfitrion(l, 5055);
            Afirmar.Igual("ZeroTier:28.14.6.7 OtraVpn:10.66.0.2 OtraVpn:44.5.6.7 OtraVpn:172.20.1.9 OtraVpn:10.200.0.5 WiFi:192.168.1.20 Virtual:172.31.0.1", Orden(d),
                          "VPN de cualquier rango primero; IP pública sin VPN fuera; virtuales al final");
            Afirmar.Igual("Por tu VPN (ZeroTier) · sirve desde cualquier casa", d[0].Explicacion, "conocida, con su nombre");
            Afirmar.Igual("Por tu VPN (Ethernet 3) · sirve si tu amigo está en la misma VPN", d[1].Explicacion, "otra, con el del adaptador");
            Afirmar.Cierto(d[2].EsVpn && d[3].EsVpn && d[4].EsVpn, "son VPN");
            Afirmar.Cierto(Direcciones.HayVpn(d), "hay VPN");
            // Palabras cortas solo como palabra entera: «tun» no es «Tunnel» de un adaptador cualquiera, ni «tap» «Adapter».
            List<InterfazLocal> m = new List<InterfazLocal>();
            m.Add(new InterfazLocal("Ethernet", "Fortunate Adapter", "Ethernet", "192.168.1.30"));
            Afirmar.Igual("Cable:192.168.1.30", Orden(Direcciones.DelAnfitrion(m, 5055)), "sin falsos positivos por trozos de palabra");
        }

        private static void RechazoYPermiso()
        {
            Banco b = new Banco();
            b.Red.Lista.Add(new InterfazLocal("ZeroTier One [1]", "ZeroTier Virtual Port", "Ethernet", "28.14.6.7"));
            b.M.Crear();
            Afirmar.Cierto(b.Servidor.LocalesDeConfianza != null, "al encender se pasan las de confianza");
            Afirmar.Igual("100.101.102.103,28.14.6.7", string.Join(",", b.Servidor.LocalesDeConfianza.ToArray()), "las de los adaptadores de VPN (no el Wi-Fi)");
            int veces = b.Servidor.VecesLocales;
            b.Paso(ModeloLan.SegundosEntreBusquedasDeRed + 0.5);
            Afirmar.Cierto(b.Servidor.VecesLocales > veces, "y en cada búsqueda de red");
            Afirmar.Cierto(b.Servidor.Permitidas != null && b.Servidor.Permitidas.Count == 0, "sin permitidas aún");
            Afirmar.Cierto(b.V.Rechazado == null, "sin rechazos");

            // Alguien llega por un camino que no es de casa ni de una VPN: el servidor lo rechaza y el anfitrión lo VE.
            DireccionVista r = new DireccionVista();
            r.Direccion = IPAddress.Parse("81.40.9.9");
            r.DireccionLocal = IPAddress.Parse("192.168.1.20");
            r.Veces = 2;
            b.Servidor.EstadoFalso.RechazadasPorFiltro.Add(r);
            b.Paso(1.1);
            Afirmar.Igual("81.40.9.9", b.V.Rechazado, "fila «no se dejó entrar»");
            b.M.PedirDejarEntrar("81.40.9.9");
            Afirmar.Igual("81.40.9.9", b.V.PidiendoPermitir, "pregunta");
            b.M.Ejecutar(TipoAccion.NoDejarEntrar);
            Afirmar.Cierto(b.V.PidiendoPermitir == null && b.V.Rechazado == "81.40.9.9", "«no dejarle»: nada cambia");
            b.M.PedirDejarEntrar("81.40.9.9");
            b.M.Ejecutar(TipoAccion.DejarEntrar);
            Afirmar.Igual("81.40.9.9", string.Join(",", b.Servidor.Permitidas.ToArray()), "el servidor le deja pasar en caliente");
            Afirmar.Igual("81.40.9.9", string.Join(",", b.Config.Permitidas().ToArray()), "y se guarda en el .cfg");
            Afirmar.Cierto(b.V.Rechazado == null && b.V.PidiendoPermitir == null, "la fila se va");
            // Al volver a encender, las guardadas se pasan solas.
            b.M.CerrarPartida(true);
            b.M.Crear();
            Afirmar.Igual("81.40.9.9", string.Join(",", b.Servidor.Permitidas.ToArray()), "al encender otra vez, ya permitida");
            // 8 como mucho, la más reciente primero y sin repetir.
            for (int i = 1; i <= 9; i++) b.Config.Permitir("10.9.9." + i);
            b.Config.Permitir("10.9.9.5");
            List<string> p = b.Config.Permitidas();
            Afirmar.Igual(ConfiguracionLan.MaximoPermitidas, p.Count, "8 como mucho");
            Afirmar.Igual("10.9.9.5", p[0], "la última primero, sin repetir");
            Afirmar.Cierto(!p.Contains("81.40.9.9") && !p.Contains("10.9.9.1"), "las más viejas se van");
            b.Config.Permitir("no es una dirección");
            Afirmar.Igual("10.9.9.5", b.Config.Permitidas()[0], "lo que no es IPv4 no se guarda");
        }

        private static void YaLeVen()
        {
            Banco b = new Banco();
            b.M.Crear();
            b.Paso(1);
            Afirmar.Igual(QuienLeVe.NadieAun, b.V.Visto, "recién encendida");
            Afirmar.Igual(Textos.NadieAunTexto, b.V.PasoTexto, "aún no ha entrado nadie");
            // El juego de un amigo encuentra la partida: su consulta llega con su nombre.
            DireccionVista c = new DireccionVista();
            c.Direccion = IPAddress.Parse("100.64.1.2");
            c.Nombre = "Dormilona9";
            c.HaceMs = 1500;
            b.Servidor.EstadoFalso.ConsultasDeOtros.Add(c);
            b.Paso(1.1);
            Afirmar.Igual(QuienLeVe.YaLeVen, b.V.Visto, "ya le ven");
            Afirmar.Igual("Dormilona9", b.V.VistoPor, "con su nombre");
            c.Nombre = null;
            b.Paso(1.1);
            Afirmar.Igual(null, b.V.VistoPor, "sin nombre: «alguien»");
            // Pasa un rato sin consultar (dejó de esperar): ya no «te está esperando», pero tampoco «nadie le ve».
            c.HaceMs = 60000;
            b.Paso(ModeloLan.SegundosNadieLeVe + 1);
            Afirmar.Igual(QuienLeVe.NadieAun, b.V.Visto, "le vieron, ya no espera");
            // Otra partida: 45 s encendida sin que nadie la encuentre.
            b = new Banco();
            b.M.Crear();
            b.Paso(ModeloLan.SegundosNadieLeVe - 1);
            Afirmar.Igual(QuienLeVe.NadieAun, b.V.Visto, "a los 44 s, aún no");
            b.Paso(2);
            Afirmar.Igual(QuienLeVe.NadieLeVe, b.V.Visto, "a los 46 s: nadie le ve");
            // Con alguien dentro, la caja no sale.
            b.Juego.EnSala("0_Ana-R1", ModeloLan.ModoMenu, new JugadorJuego(1, "Ana", true, true), new JugadorJuego(2, "Luis", false, false));
            b.Paso(0.3);
            Afirmar.Igual(QuienLeVe.NadieAun, b.V.Visto, "con gente: ni lo uno ni lo otro");
        }

        private static void ConsultaConNombre()
        {
            Banco b = new Banco();
            b.M.CambiarNombre("Dormilona9");
            b.M.Unirse("100.64.1.2");
            Afirmar.Igual("Dormilona9", b.Consultor.Ultimo.Nombre, "la consulta lleva el nombre LAN");
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            Afirmar.Igual("Nombre De Steam", b.Consultor.Ultimo.Nombre, "sin nombre propio, el de Steam");
        }

        private static void DireccionRara()
        {
            string m;
            // Una VPN configurada con un rango «de internet» (p. ej. ZeroTier con 28.x) o un PC con IP pública.
            foreach (string ip in new string[] { "28.14.6.7", "8.8.8.8", "44.1.2.3" })
            {
                DireccionLan d = Direcciones.Leer(ip, 5055, out m);
                Afirmar.Cierto(d != null, ip + " se admite (antes: «es de internet»): " + m);
                Afirmar.Cierto(d.Rara, ip + " va marcada como rara");
                Afirmar.Igual(ip, d.Texto, "texto");
            }
            foreach (string ip in new string[] { "100.64.1.2", "192.168.1.20", "10.147.17.4", "26.10.20.30", "127.0.0.1" })
            {
                DireccionLan d = Direcciones.Leer(ip, 5055, out m);
                Afirmar.Cierto(d != null && !d.Rara, ip + ": de casa o de VPN, sin aviso");
            }
            Afirmar.Cierto(Direcciones.Leer("0.0.0.0", 5055, out m) == null, "0.0.0.0 sigue sin valer");
            Afirmar.Cierto(Direcciones.Leer("224.0.0.1", 5055, out m) == null, "multidifusión sigue sin valer");

            Banco b = new Banco();
            b.M.Unirse("28.14.6.7");
            Afirmar.Igual(EstadoInvitado.Conectando, b.V.Invitado, "se une igual");
            Afirmar.Igual(1, b.Consultor.Pedidos.Count, "y pregunta");
            Afirmar.Igual("28.14.6.7", b.Consultor.Ultimo.Ip, "a esa dirección");
            Afirmar.Cierto(b.V.DireccionRara, "la vista lleva el aviso");
            Afirmar.Igual(Textos.DireccionRara, b.V.AvisoDireccion, "con el texto del diseño");
            Afirmar.Igual("28.14.6.7", b.Config.UltimaDireccion, "se recuerda");
            b.M.Unirse("100.64.1.2");
            Afirmar.Cierto(!b.V.DireccionRara && b.V.AvisoDireccion == null, "una de VPN no lleva aviso");
        }

        private static void TresIntentos()
        {
            Banco b = new Banco();
            b.M.Unirse("100.64.1.2");
            for (int i = 1; i < 3; i++)
            {
                b.Responder(Banco.Fallo(ResultadoConsulta.SinRespuesta, false));
                Afirmar.Igual(EstadoInvitado.Conectando, b.V.Invitado, "intento " + i + " sin respuesta: sigue llamando, misma pantalla");
                Afirmar.Igual("LLAMANDO A 100.64.1.2", b.V.Titulo, "mismo título (" + i + ")");
                Afirmar.Igual(i + 1, b.Consultor.Pedidos.Count, "vuelve a preguntar solo (" + i + ")");
            }
            b.Responder(Banco.Fallo(ResultadoConsulta.SinRespuesta, false));
            Afirmar.Igual(EstadoInvitado.NoResponde, b.V.Invitado, "tres sin respuesta: no responde");
            Afirmar.Igual("NO RESPONDE NADIE EN 100.64.1.2", b.V.Titulo, "título");
            Afirmar.Igual("Pregunta al anfitrión si tiene la partida encendida y comprobad que los dos tenéis la VPN abierta.", b.V.Texto, "texto del diseño");
            Afirmar.Igual(TipoAccion.ProbarOtraVez, b.V.Acciones[0].Accion, "probar otra vez");
            Afirmar.Igual(TipoAccion.CambiarDireccion, b.V.Acciones[1].Accion, "cambiar dirección");
            Afirmar.Igual(0, b.Juego.Ordenes.Count, "el juego sin tocar");
            b.Paso(30);
            Afirmar.Igual(3, b.Consultor.Pedidos.Count, "después no reintenta solo");
            // La que se queda sin contestar en el plazo del modelo cuenta como intento.
            b.M.Ejecutar(TipoAccion.ProbarOtraVez);
            Afirmar.Igual(4, b.Consultor.Pedidos.Count, "probar otra vez: de nuevo");
            b.Paso(ModeloLan.SegundosMaximoConsulta + 0.5);
            Afirmar.Igual(EstadoInvitado.Conectando, b.V.Invitado, "una perdida: sigue llamando");
            Afirmar.Igual(5, b.Consultor.Pedidos.Count, "segundo intento");
            // Al segundo intento contesta: se sigue como siempre.
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            Afirmar.Igual(EstadoInvitado.Esperando, b.V.Invitado, "contesta al segundo: esperando");

            // Su PC contesta y corta: es una respuesta, no un intento más.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            Afirmar.Igual(EstadoInvitado.NoLeDejan, b.V.Invitado, "rechazada: no le dejan, a la primera");
            Afirmar.Igual("100.64.1.2 NO TE DEJA ENTRAR", b.V.Titulo, "título del diseño");
            Afirmar.Igual("Su PC contesta, pero no tiene la partida encendida o no te reconoce. Dile que mire su pantalla: puede dejarte entrar desde ahí.", b.V.Texto, "texto");
            Afirmar.Igual(TipoAccion.ProbarOtraVez, b.V.Acciones[0].Accion, "probar otra vez");
            Afirmar.Igual(TipoAccion.CambiarDireccion, b.V.Acciones[1].Accion, "cambiar dirección");
            Afirmar.Igual(1, b.Consultor.Pedidos.Count, "sin reintentos");

            // Esperando: los fallos sueltos se aguantan (P23); el tercero seguido decide por lo que contestó.
            b = new Banco();
            b.M.Unirse("100.64.1.2");
            b.Responder(Banco.Info(Banco.Version, Banco.Mod, "Ana"));
            for (int i = 0; i < ModeloLan.FallosSeguidosParaNoResponde; i++)
            {
                b.Paso(ModeloLan.SegundosEntreConsultas + 0.1);
                b.Responder(Banco.Fallo(ResultadoConsulta.Rechazada, false));
            }
            Afirmar.Igual(EstadoInvitado.NoLeDejan, b.V.Invitado, "esperando, tres cortes: no le dejan");
        }
    }
}
