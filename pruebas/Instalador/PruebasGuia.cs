// Pruebas N85-N97: el menú que sale al abrir el instalador con doble clic (Guia). Cada una escribe las respuestas de la persona
// y mira lo que se le enseñó y cómo quedó la carpeta falsa.
using System;
using System.Collections.Generic;
using System.IO;
using EscapistsLAN.Instalador;

namespace PruebasInstalador
{
    internal static class PruebasGuia
    {
        public static void Registrar()
        {
            Programa.Registrar("N85 menú: sin instalar ofrece Instalar, lo hace y pasa a Jugar", N85);
            Programa.Registrar("N86 menú: quitar pregunta, «no» no cambia nada y «s» deja el juego como estaba", N86);
            Programa.Registrar("N87 menú: quitar conserva los ajustes salvo que se diga que se borren", N87);
            Programa.Registrar("N88 menú: versión anterior, archivos que faltan y mod sin su registro", N88);
            Programa.Registrar("N89 menú: con el juego abierto no se ofrece cambiar nada", N89);
            Programa.Registrar("N90 menú: otro cargador de mods explica por qué no y no toca nada", N90);
            Programa.Registrar("N91 menú: sin juego en Steam se pide la carpeta, también arrastrada o el propio .exe", N91);
            Programa.Registrar("N92 menú: entrada cerrada, vacía o disparatada no cambia nada ni se queda en bucle", N92);
            Programa.Registrar("N93 menú: el permiso para que entren los amigos se ofrece solo cuando falta y nunca manda escribir órdenes", N93);
            Programa.Registrar("N94 menú: líneas largas partidas por palabras; licencias dentro del exe", N94);
            Programa.Registrar("N95 menú: el resultado de jugar se dice, también si Steam no abre", N95);
            Programa.Registrar("N96 menú: un permiso que quedó puesto al quitar el mod se puede quitar después", N96);
            Programa.Registrar("N97 menú: con dos copias del juego pregunta en cuál", N97);
        }

        private static string Correr(Entorno e, string carpeta, out int codigo, params string[] respuestas)
        {
            StringWriter w = new StringWriter();
            codigo = Guia.Ejecutar(new StringReader(string.Join("\r\n", respuestas) + (respuestas.Length > 0 ? "\r\n" : "")), w, e, carpeta);
            return w.ToString();
        }

        private static string Correr(Entorno e, string carpeta, params string[] respuestas)
        {
            int c;
            return Correr(e, carpeta, out c, respuestas);
        }

        /// <summary>El número con el que sale una opción en el último menú pintado (0 si no está).</summary>
        private static int Numero(string salida, string opcion)
        {
            string[] lineas = salida.Replace("\r\n", "\n").Split('\n');
            for (int i = lineas.Length - 1; i >= 0; i--)
            {
                string l = lineas[i].Trim();
                int p = l.IndexOf(". ", StringComparison.Ordinal);
                int n;
                if (p > 0 && int.TryParse(l.Substring(0, p), out n) && l.Substring(p + 2) == opcion) return n;
                if (l.StartsWith("Juego: ", StringComparison.Ordinal)) return 0;
            }
            return 0;
        }

        private static string N(string salida, string opcion)
        {
            int n = Numero(salida, opcion);
            Afirmar.Cierto(n > 0, "debía ofrecer «" + opcion + "»: " + salida);
            return n.ToString();
        }

        private static void N85()
        {
            Banco b = Banco.Nuevo();
            b.Entorno.Cortafuegos = null;
            int abierto = 0;
            b.Entorno.AbrirJuego = delegate { abierto++; };
            List<string> antes = Mundo.Foto(b.Juego, true);
            string s = Correr(b.Entorno, b.Juego);
            Afirmar.Contiene("ESCAPISTS 2 LAN 0.1.0", s, "título con la versión del mod");
            Afirmar.Contiene("no reemplaza ninguno del juego ni toca tus partidas", s, "lo dice antes de instalar");
            Afirmar.Contiene(b.Juego, s, "enseña la carpeta");
            Afirmar.Contiene("El mod no está instalado.", s, "estado");
            Afirmar.Igual("1", N(s, "Instalar"), "instalar es lo primero");
            Afirmar.Igual(0, Numero(s, Textos.GuiaJugar), "sin instalar no ofrece jugar");
            Afirmar.Igual(0, Numero(s, Textos.GuiaQuitar), "sin instalar no ofrece quitar");
            Afirmar.MismaFoto(antes, Mundo.Foto(b.Juego, true), "mirar el menú no cambia nada");

            int c;
            s = Correr(b.Entorno, b.Juego, out c, "1", "1");
            Afirmar.Igual(0, c, "código");
            Afirmar.Contiene(Textos.Listo, s, "dice que acabó");
            Afirmar.Contiene("Crear partida", s, "enseña cómo se juega");
            Afirmar.Contiene("Listo para jugar: el mod 0.1.0 está instalado.", s, "estado nuevo");
            Afirmar.Igual("1", N(s, Textos.GuiaJugar), "jugar pasa a ser lo primero");
            Afirmar.Igual(1, abierto, "la segunda respuesta abrió el juego una vez");
            Afirmar.MismosBytes(b.Entorno.Paquete.Mod.Bytes, Path.Combine(b.Juego, Constantes.RutaMod), "el mod quedó puesto");
        }

        private static void N86()
        {
            Banco b = Banco.Nuevo();
            b.Entorno.Cortafuegos = null;
            List<string> original = Mundo.Foto(b.Juego, false);
            b.Instalar();
            List<string> puesto = Mundo.Foto(b.Juego, true);
            string n = N(Correr(b.Entorno, b.Juego), Textos.GuiaQuitar);
            foreach (string no in new string[] { "", "n", "no", "si", "1", "S I" })
            {
                string x = Correr(b.Entorno, b.Juego, n, no);
                Afirmar.Contiene(Textos.NoSeCambioNada, x, "«" + no + "» cancela");
                Afirmar.MismaFoto(puesto, Mundo.Foto(b.Juego, true), "«" + no + "» no cambia nada");
            }
            string s = Correr(b.Entorno, b.Juego, n, "s");
            Afirmar.Contiene(Textos.ModQuitado, s, "dice que lo quitó");
            Afirmar.NoContiene(Textos.GuiaPreguntaAjustes.Substring(0, 30), s, "sin ajustes guardados no pregunta por ellos");
            Afirmar.MismaFoto(original, Mundo.Foto(b.Juego, false), "el juego queda como estaba");
            N(s, "Instalar");
        }

        private static void N87()
        {
            foreach (string respuesta in new string[] { "n", "s" })
            {
                Banco b = Banco.Nuevo();
                b.Entorno.Cortafuegos = null;
                b.Instalar();
                Mundo.Poner(b.Juego, Constantes.RutaAjustes, "Nombre = Ana\r\n");
                string n = N(Correr(b.Entorno, b.Juego), Textos.GuiaQuitar);
                string s = Correr(b.Entorno, b.Juego, n, "s", respuesta);
                Afirmar.Contiene("¿Borro también tu nombre", s, "pregunta por los ajustes");
                Afirmar.Igual(respuesta == "n", File.Exists(Path.Combine(b.Juego, Constantes.RutaAjustes)), "ajustes con «" + respuesta + "»");
                Afirmar.NoExiste(Path.Combine(b.Juego, Constantes.RutaMod), "el mod se quitó");
            }
        }

        private static void N88()
        {
            Banco b = Banco.Nuevo();
            b.Entorno.Cortafuegos = null;
            b.Instalar();
            b.Entorno.Paquete = new PaqueteDePrueba("0.2.0", "mod de pega 0.2.0");
            string s = Correr(b.Entorno, b.Juego);
            Afirmar.Contiene("Tienes el mod 0.1.0. Este programa trae la 0.2.0.", s, "dice las dos versiones");
            Afirmar.Igual("1", N(s, "Poner la 0.2.0"), "actualizar es lo primero");
            s = Correr(b.Entorno, b.Juego, "1");
            Afirmar.Contiene(Textos.ModActualizado("0.1.0", "0.2.0"), s, "actualizado");
            Afirmar.Contiene("Listo para jugar: el mod 0.2.0 está instalado.", s, "estado tras actualizar");

            // El antivirus se lleva el cargador, una pieza suya o la DLL del mod: siempre es «Reparar» y no «Instalar».
            foreach (string rel in new string[] { Constantes.Winhttp, "BepInEx\\core\\0Harmony.dll", Constantes.RutaMod })
            {
                File.Delete(Path.Combine(b.Juego, rel));
                s = Correr(b.Entorno, b.Juego);
                Afirmar.Contiene("le faltan archivos", s, "sin " + rel);
                s = Correr(b.Entorno, b.Juego, N(s, "Reparar"));
                Afirmar.Contiene("Listo para jugar", s, "reparado " + rel);
                Afirmar.Existe(Path.Combine(b.Juego, rel), "vuelve a estar");
            }

            File.WriteAllText(Path.Combine(b.Juego, Constantes.RutaMod), "una compilación que no conozco");
            s = Correr(b.Entorno, b.Juego);
            Afirmar.Contiene("Hay otra versión del mod. Este programa trae la 0.2.0.", s, "no inventa qué versión es");
            N(s, "Poner la 0.2.0");
        }

        private static void N89()
        {
            Banco b = Banco.Nuevo();
            ProcesosFalsos procesos = new ProcesosFalsos();
            b.Entorno.Procesos = procesos;
            procesos.Abierto = true;
            List<string> antes = Mundo.Foto(b.Juego, true);
            string s = Correr(b.Entorno, b.Juego, "1", "1", "1");
            Afirmar.Contiene("está abierto. Ciérralo para seguir.", s, "lo dice");
            Afirmar.Igual("1", N(s, Textos.GuiaYaLoCerre), "volver a mirar es lo primero");
            Afirmar.Igual(0, Numero(s, "Instalar"), "no ofrece instalar");
            Afirmar.MismaFoto(antes, Mundo.Foto(b.Juego, true), "no cambia nada");
            procesos.Abierto = false;
            b.Instalar();
            procesos.Abierto = true;
            s = Correr(b.Entorno, b.Juego);
            Afirmar.Igual(0, Numero(s, Textos.GuiaQuitar), "abierto no ofrece quitar");
        }

        private static void N90()
        {
            Banco b = Banco.Nuevo();
            File.WriteAllBytes(Path.Combine(b.Juego, Constantes.Winhttp), Mundo.PeFalso(Pe.Maquina64, "otro cargador"));
            List<string> antes = Mundo.Foto(b.Juego, true);
            string s = Correr(b.Entorno, b.Juego);
            Afirmar.Igual(0, Numero(s, "Instalar"), "no ofrece instalar encima");
            Afirmar.Igual(0, Numero(s, "Reparar"), "ni reparar");
            Afirmar.Igual(0, Numero(s, Textos.GuiaJugar), "ni jugar con el mod");
            N(s, Textos.GuiaOtraCarpeta);
            Afirmar.MismaFoto(antes, Mundo.Foto(b.Juego, true), "no cambia nada");
        }

        private static void N91()
        {
            Banco b = Banco.Nuevo();
            b.Entorno.Cortafuegos = null;
            int c;
            string s = Correr(b.Entorno, null, out c);
            Afirmar.Igual(1, c, "sin juego y sin respuesta: no se hizo nada");
            Afirmar.Contiene("No encuentro The Escapists 2 en este PC", s, "lo dice");
            Afirmar.Contiene("Explorar archivos locales", s, "dice dónde mirar");
            string malo = Mundo.CarpetaNueva("no-es");
            foreach (string buena in new string[] { b.Juego, "\"" + b.Juego + "\"", "  " + b.Juego + "\\ ", "\"" + Path.Combine(b.Juego, Constantes.ExeJuego) + "\"" })
            {
                s = Correr(b.Entorno, null, out c, malo, "C:\\<mal>|", buena);
                Afirmar.Igual(0, c, "encontrada: " + buena);
                Afirmar.Contiene("Elige la carpeta donde Steam instaló el juego", s.Replace("\r\n", " "), "rechaza la que no es");
                Afirmar.Contiene("Juego: " + b.Juego, s, "la acepta: " + buena);
                N(s, "Instalar");
            }
            // Desde el menú se puede cambiar de copia; en blanco se queda en la que estaba.
            string otro = Mundo.JuegoFalso();
            string n = N(s, Textos.GuiaOtraCarpeta);
            Afirmar.Contiene("Juego: " + otro, Correr(b.Entorno, b.Juego, n, otro), "cambia a la otra");
            s = Correr(b.Entorno, b.Juego, n, "");
            Afirmar.NoContiene("Juego: " + otro, s, "en blanco no cambia");
        }

        private static void N92()
        {
            Banco b = Banco.Nuevo();
            List<string> antes = Mundo.Foto(b.Juego, true);
            int c;
            string s = Correr(b.Entorno, b.Juego, out c, "", "0", "-1", "99", "uno", "1 1", "٣", "99999999999999999999");
            Afirmar.Igual(0, c, "se cierra la entrada: sale");
            Afirmar.Contiene("Escribe un número del 1 al ", s, "explica qué vale");
            Afirmar.MismaFoto(antes, Mundo.Foto(b.Juego, true), "nada de eso cambia el juego");
            s = Correr(b.Entorno, b.Juego, out c, N(s, Textos.GuiaSalir), "1", "1");
            Afirmar.Igual(0, c, "salir");
            Afirmar.MismaFoto(antes, Mundo.Foto(b.Juego, true), "tras salir ya no lee más respuestas");
            // El número siguiente al último no es ninguna opción (y no revienta).
            int ultima = int.Parse(N(Correr(b.Entorno, b.Juego), Textos.GuiaSalir));
            s = Correr(b.Entorno, b.Juego, out c, (ultima + 1).ToString());
            Afirmar.Igual(0, c, "uno de más: sigue preguntando");
            Afirmar.Contiene(Textos.GuiaNumeroMalo(ultima), s, "uno de más: lo dice");

            // Si la instalación falla se dice por qué y no se explica cómo se juega, como si hubiera ido bien.
            b = Banco.Nuevo();
            b.Instalar();
            string dll = Path.Combine(b.Juego, Constantes.RutaMod);
            File.WriteAllBytes(dll, new byte[] { 1, 2, 3 });
            s = Correr(b.Entorno, b.Juego);
            using (new FileStream(dll, FileMode.Open, FileAccess.Read, FileShare.Read))
                s = Correr(b.Entorno, b.Juego, N(s, "Poner la 0.1.0"));
            Afirmar.NoContiene("Para jugar juntos:", s, "un fallo no enseña cómo se juega");
            N(s, "Poner la 0.1.0");
        }

        private static void N93()
        {
            Banco b = Banco.Nuevo();
            string s = Correr(b.Entorno, b.Juego);
            Afirmar.Igual(0, Numero(s, Textos.GuiaPermitirAmigos), "sin el mod no se ofrece el permiso");
            b.Instalar();
            s = Correr(b.Entorno, b.Juego);
            string permitir = N(s, Textos.GuiaPermitirAmigos);
            s = Correr(b.Entorno, b.Juego, permitir);
            Afirmar.Contiene(Textos.CortafuegosAbierto.Substring(0, 40), s, "lo abre");
            Afirmar.Igual(0, Numero(s, Textos.GuiaPermitirAmigos), "ya abierto no se vuelve a ofrecer");
            Afirmar.Cierto(b.Registro().CortafuegosRegla, "queda apuntado para quitarlo después");
            // Al quitar el mod se quita también la regla.
            s = Correr(b.Entorno, b.Juego, N(s, Textos.GuiaQuitar), "s");
            Afirmar.Contiene(Textos.ReglaQuitada.Substring(0, 30), s, "quita su regla");
            Afirmar.Igual(0, b.Estado().Nuestras.Count, "no queda ninguna nuestra");
            // Nunca manda escribir una orden: quien usa el menú no tiene dónde.
            Afirmar.Contiene("en este menú", ConGuia(delegate { return Textos.CortafuegosNoTocado(b.Juego); }), "nombra la opción");
            foreach (string t in new string[] {
                ConGuia(delegate { return Textos.CortafuegosNoTocado(b.Juego); }),
                ConGuia(delegate { return Textos.PermisoRechazado(true, null); }),
                ConGuia(delegate { return Textos.ReglaSigue(true, b.Juego); }),
                ConGuia(delegate { return Textos.HechoConError(1, b.Juego); }),
                ConGuia(delegate { return Textos.SinComprobarComoQuedo("x", b.Juego); }),
                ConGuia(delegate { return Textos.PasoElevadoSinTerminar(null); }), s })
                Afirmar.NoContiene(Constantes.NombreExe, t, "sin órdenes escritas");
            Afirmar.Contiene(Constantes.NombreExe + " cortafuegos", Textos.CortafuegosNoTocado(null), "fuera del menú sí dice la orden");
        }

        private delegate string Texto();

        /// <summary>Lo que diría el texto dentro del menú: se pide desde una entrada que se lee con el menú abierto.</summary>
        private static string ConGuia(Texto t)
        {
            Banco b = Banco.Nuevo();
            LectorCurioso l = new LectorCurioso(t);
            Guia.Ejecutar(l, new StringWriter(), b.Entorno, b.Juego);
            return l.Visto;
        }

        private sealed class LectorCurioso : TextReader
        {
            private readonly Texto texto;
            public string Visto;

            public LectorCurioso(Texto t)
            {
                texto = t;
            }

            public override string ReadLine()
            {
                Visto = texto();
                return null;
            }
        }

        private static void N94()
        {
            string larga = "  Una frase con muchas palabras que no cabe entera en una sola línea de la consola y hay que partir por donde toca, sin cortar.";
            string p = Guia.EscritorAncho.Partir(larga, 40);
            foreach (string l in p.Replace("\r\n", "\n").Split('\n'))
            {
                Afirmar.Cierto(l.Length <= 40, "cabe: " + l);
                Afirmar.Cierto(l.StartsWith("  ", StringComparison.Ordinal), "conserva la sangría: " + l);
            }
            Afirmar.Igual(larga.Trim(), p.Replace("\r\n  ", " ").Trim(), "no pierde ni una palabra");
            string ruta = new string('x', 120);
            Afirmar.Igual(ruta, Guia.EscritorAncho.Partir(ruta, 40), "lo que no tiene espacios no se rompe");
            Afirmar.Igual("a\r\n\r\nb", Guia.EscritorAncho.Partir("a\n\nb", 40), "respeta los saltos");

            string s;
            Afirmar.Igual(0, PruebasExe.Correr("licencias", out s), "licencias: " + s);
            foreach (string trozo in new string[] { "GNU LESSER GENERAL PUBLIC LICENSE", "HarmonyX (MIT)", "MonoMod (MIT)", "Mono.Cecil (MIT)", "Unity Doorstop", "https://github.com/BepInEx/BepInEx" })
                Afirmar.Contiene(trozo, s, "licencias del exe");
            string j = Mundo.JuegoFalso();
            Afirmar.Igual(0, PruebasExe.Correr("menu " + PruebasExe.Carpeta(j), out s), "menú del exe con la entrada cerrada: " + s);
            Afirmar.Contiene("ESCAPISTS 2 LAN ", s, "menú del exe");
            Afirmar.NoExiste(Path.Combine(j, "BepInEx"), "el menú solo no instala nada");
        }

        private static void N95()
        {
            Banco b = Banco.Nuevo();
            b.Entorno.Cortafuegos = null;
            b.Instalar();
            string s = Correr(b.Entorno, b.Juego);
            Afirmar.Igual(0, Numero(s, Textos.GuiaJugar), "sin forma de abrirlo no se ofrece");
            b.Entorno.AbrirJuego = delegate { };
            Afirmar.Contiene(Textos.GuiaAbriendo.Substring(0, 30), Correr(b.Entorno, b.Juego, "1"), "dice que se está abriendo");
            b.Entorno.AbrirJuego = delegate { throw new InvalidOperationException("no hay Steam"); };
            s = Correr(b.Entorno, b.Juego, "1");
            Afirmar.Contiene("No he podido abrirlo", s, "lo dice");
            Afirmar.Contiene(Textos.AbreElJuego, s, "y dice qué hacer");
            Afirmar.NoContiene(Textos.GuiaAbriendo.Substring(0, 30), s, "no dice que se abrió");
        }

        private static void N96()
        {
            Banco b = Banco.Nuevo();
            b.Instalar();
            string s = Correr(b.Entorno, b.Juego);
            s = Correr(b.Entorno, b.Juego, N(s, Textos.GuiaPermitirAmigos));
            b.Elevador.Rechaza = true;
            s = Correr(b.Entorno, b.Juego, N(s, Textos.GuiaQuitar), "s");
            Afirmar.Contiene("sigue puesta porque no has dado permiso", s.Replace("\r\n", " "), "dice que la regla queda");
            Afirmar.Igual(1, b.Estado().Nuestras.Count, "la regla sigue");
            string quitar = N(s, Textos.GuiaQuitarPermiso);
            b.Elevador.Rechaza = false;
            s = Correr(b.Entorno, b.Juego, quitar);
            Afirmar.Contiene(Textos.ReglaQuitada, s.Replace("\r\n", " "), "la quita");
            Afirmar.Igual(0, b.Estado().Nuestras.Count, "ya no está");
            Afirmar.Igual(0, Numero(s, Textos.GuiaQuitarPermiso), "y deja de ofrecerse");

            // Sin la DLL pero con el registro (se la llevó un antivirus) también se puede quitar lo que queda, y el permiso no
            // sale suelto: se va con el mod.
            b = Banco.Nuevo();
            b.Instalar();
            Correr(b.Entorno, b.Juego, N(Correr(b.Entorno, b.Juego), Textos.GuiaPermitirAmigos));
            File.Delete(Path.Combine(b.Juego, Constantes.RutaMod));
            s = Correr(b.Entorno, b.Juego);
            N(s, "Reparar");
            N(s, Textos.GuiaQuitar);
            Afirmar.Igual(0, Numero(s, Textos.GuiaQuitarPermiso), "el permiso no sale suelto");
            Afirmar.Igual(0, Numero(s, Textos.GuiaPermitirAmigos), "primero se repara");
        }

        private static void N97()
        {
            string raiz1 = Mundo.CarpetaNueva("steam1"), raiz2 = Mundo.CarpetaNueva("steam2");
            string[] juegos = new string[2];
            for (int i = 0; i < 2; i++)
            {
                string r = i == 0 ? raiz1 : raiz2;
                juegos[i] = Path.Combine(r, "steamapps\\common\\The Escapists 2");
                Mundo.Poner(juegos[i], Constantes.ExeJuego, "exe de pega");
                Mundo.Poner(juegos[i], Constantes.EnsamblajeJuego, "asm de pega");
                Mundo.Poner(r, "steamapps\\appmanifest_641990.acf", "\"AppState\"\r\n{\r\n\t\"installdir\"\t\t\"The Escapists 2\"\r\n}\r\n");
            }
            SteamFalso steam = new SteamFalso();
            steam.Usuario = raiz1;
            steam.Maquina = raiz2;
            Entorno e = Mundo.CrearEntorno(new PaqueteDePrueba(), new ProcesosFalsos(), steam);
            List<string> halladas = new BuscadorJuego(steam).Buscar();
            Afirmar.Igual(2, halladas.Count, "el buscador ve las dos");
            string s = Correr(e, null, "2").Replace("\r\n", " ");
            Afirmar.Contiene(Textos.GuiaVarias, s, "pregunta");
            Afirmar.Contiene("Juego: " + halladas[1], s, "usa la elegida");
            Afirmar.NoContiene("Juego: " + halladas[0], s, "y no la otra");
        }
    }
}
