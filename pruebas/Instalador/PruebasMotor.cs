// Pruebas N01-N29: lo que hace Motor (comprobar, instalar, quitar) sobre carpetas de juego falsas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EscapistsLAN.Instalador;

namespace PruebasInstalador
{
    /// <summary>Una carpeta de juego falsa con su paquete de pega, su «juego abierto» y su motor.</summary>
    internal sealed class Caso
    {
        public string Juego;
        public PaqueteDePrueba Paquete;
        public ProcesosFalsos Procesos;
        public Entorno Entorno;
        public Motor Motor;

        public static Caso Nuevo()
        {
            return Nuevo(new PaqueteDePrueba());
        }

        public static Caso Nuevo(PaqueteDePrueba paquete)
        {
            Caso c = new Caso();
            c.Juego = Mundo.JuegoFalso();
            c.Paquete = paquete;
            c.Procesos = new ProcesosFalsos();
            c.Entorno = Mundo.CrearEntorno(paquete, c.Procesos, new SteamFalso());
            c.Motor = new Motor(c.Entorno);
            return c;
        }

        public Resultado Instalar()
        {
            return Motor.Instalar(Juego);
        }

        public Resultado Quitar()
        {
            return Motor.Quitar(Juego, false);
        }

        public string Ruta(string rel)
        {
            return Path.Combine(Juego, rel);
        }

        public List<string> Foto()
        {
            return Mundo.Foto(Juego, true);
        }

        /// <summary>Lo que hace BepInEx al arrancar con el mod: reescribe su cfg con comentarios y valores por defecto (sin tocar los
        /// valores que ya había), crea LogOutput.log, cache y patchers, y el mod guarda sus ajustes.</summary>
        public void SimularUnArranque()
        {
            string cfg = Ruta(Constantes.RutaCfg);
            File.WriteAllText(cfg, File.ReadAllText(cfg) + "\r\n## Anadido por BepInEx\r\n[Extra]\r\nOtro = 1\r\n", new UTF8Encoding(false));
            Mundo.Poner(Juego, Constantes.RutaLog, "registro de BepInEx");
            Mundo.Poner(Juego, "BepInEx\\cache\\chainloader.dat", "cache");
            Directory.CreateDirectory(Ruta("BepInEx\\patchers"));
            Mundo.Poner(Juego, Constantes.RutaAjustes, "[LAN]\r\nNombre = Pepe\r\n");
        }
    }

    internal static class PruebasMotor
    {
        public static void Registrar()
        {
            Programa.Registrar("N01 instalar en limpio: archivos, cfg con las tres claves y registro con lo creado", N01);
            Programa.Registrar("N02 repetir instalar no cambia nada (huellas y fechas) y lo dice", N02);
            Programa.Registrar("N03 instalar y quitar deja la carpeta idéntica (archivos, huellas, fechas y carpetas)", N03);
            Programa.Registrar("N04 otro BepInEx 5.x de 32 bits y otro plugin: solo se añade el mod, cfg con copia y 3 claves", N04);
            Programa.Registrar("N05 BepInEx de 64 bits: se rechaza y la carpeta no cambia", N05);
            Programa.Registrar("N06 BepInEx 6.x: se rechaza y la carpeta no cambia", N06);
            Programa.Registrar("N07 winhttp.dll suelto y restos de otro cargador: se rechaza y la carpeta no cambia", N07);
            Programa.Registrar("N98 a nuestro BepInEx le falta un archivo: instalar lo repone, quitar deja la carpeta como estaba", N98);
            Programa.Registrar("N99 BepInEx incompleto que no es nuestro o que alguien cambió: no se toca", N99);
            Programa.Registrar("N08 juego abierto: instalar y quitar se niegan y no cambian nada; comprobar lo cuenta", N08);
            Programa.Registrar("N09 un archivo nuestro cambiado después de instalar no se borra al quitar", N09);
            Programa.Registrar("N10 fallo a mitad (mod de solo lectura): se deshace y la carpeta queda como antes", N10);
            Programa.Registrar("N11 fallo en el último paso (el registro no se puede escribir): se deshace todo", N11);
            Programa.Registrar("N12 fallo a mitad con BepInEx ajeno: el cfg vuelve a como estaba y la copia desaparece", N12);
            Programa.Registrar("N13 quitar con un archivo bloqueado: falla, se deshace y la carpeta queda instalada", N13);
            Programa.Registrar("N14 una carpeta que no es el juego se rechaza en las tres órdenes", N14);
            Programa.Registrar("N15 comprobar solo lee y cuenta el estado de cada situación", N15);
            Programa.Registrar("N16 nuestro BepInEx ya puesto sin registro: solo se añade el mod y quitar no toca BepInEx", N16);
            Programa.Registrar("N17 actualizar el mod: cambia solo el mod y el registro; quitar deja la carpeta idéntica", N17);
            Programa.Registrar("N18 quitar tras un arranque: borra lo que genera BepInEx y conserva los ajustes del jugador", N18);
            Programa.Registrar("N19 quitar --borrar-ajustes tras un arranque deja la carpeta idéntica", N19);
            Programa.Registrar("N20 un cfg nuestro con un valor cambiado por el jugador no se borra", N20);
            Programa.Registrar("N21 con otros mods en plugins, BepInEx se queda y se dice", N21);
            Programa.Registrar("N22 BepInEx ajeno sin cfg: se crea el cfg y quitar lo borra dejando la carpeta idéntica", N22);
            Programa.Registrar("N23 repetir instalar tras un arranque (cfg reescrito por BepInEx) no cambia nada", N23);
            Programa.Registrar("N24 quitar sin nada instalado no cambia nada y lo dice", N24);
            Programa.Registrar("N25 instalar y quitar no tocan steam_api.dll, el exe ni TheEscapists2_Data (huella y fecha)", N25);
            Programa.Registrar("N26 BepInEx nuestro con un archivo cambiado cuenta como ajeno: se usa el suyo", N26);
            Programa.Registrar("N27 si el registro está roto, quitar solo borra el mod y no toca BepInEx", N27);
            Programa.Registrar("N28 instalar con el cfg de BepInEx de otro que ya tiene las tres claves no lo toca", N28);
            Programa.Registrar("N29 las copias de seguridad del cfg no se pisan entre sí", N29);
        }

        private static void N01()
        {
            Caso c = Caso.Nuevo();
            List<string> original = c.Foto();
            Resultado r = c.Instalar();
            Afirmar.Igual(0, r.Codigo, "código de salida: " + r.Texto());
            // Aparecen exactamente los archivos del paquete, el cfg, el mod y el registro: ni uno más (por ejemplo, ningún steam_appid.txt).
            List<string> nuevos = new List<string>();
            foreach (string l in c.Foto()) if (l.StartsWith("F ", StringComparison.Ordinal) && !original.Contains(l)) nuevos.Add(l);
            Afirmar.Igual(c.Paquete.ArchivosBepInEx.Count + 3, nuevos.Count, "archivos nuevos: " + string.Join(" | ", nuevos.ToArray()));
            Afirmar.NoExiste(c.Ruta("steam_appid.txt"), "el instalador no escribe steam_appid.txt (es del laboratorio)");
            foreach (ArchivoPaquete f in c.Paquete.ArchivosBepInEx)
                Afirmar.MismosBytes(f.Bytes, c.Ruta(f.Ruta), "archivo de BepInEx " + f.Ruta);
            Afirmar.MismosBytes(c.Paquete.Mod.Bytes, c.Ruta(Constantes.RutaMod), "el mod");

            string cfg = Mundo.Leer(c.Juego, Constantes.RutaCfg);
            Dictionary<string, string> v = ConfigBepInEx.LeerValores(cfg);
            Afirmar.Igual("UnityEngine.dll", v["Preloader.Entrypoint|Assembly"], "Assembly");
            Afirmar.Igual("Application", v["Preloader.Entrypoint|Type"], "Type");
            Afirmar.Igual(".cctor", v["Preloader.Entrypoint|Method"], "Method");
            Afirmar.Igual("false", v["Logging.Console|Enabled"], "la consola de BepInEx apagada");

            RegistroInstalacion reg = RegistroInstalacion.Cargar(c.Juego);
            Afirmar.Cierto(reg != null, "hay instalacion.json y se entiende");
            Afirmar.Cierto(reg.BepInExNuestro, "el registro dice que BepInEx lo pusimos nosotros");
            Afirmar.Igual("5.4.23.6", reg.BepInExVersion, "versión de BepInEx anotada");
            Afirmar.Igual("0.1.0", reg.ModVersion, "versión del mod anotada");
            Afirmar.Igual("2026-11-27", reg.FechaUtc.Substring(0, 10), "fecha anotada");
            foreach (ArchivoPaquete f in c.Paquete.ArchivosBepInEx)
            {
                EntradaRegistro e = reg.Buscar(f.Ruta);
                Afirmar.Cierto(e != null, "el registro lista " + f.Ruta);
                Afirmar.Igual(f.Sha256, e.Sha256, "huella de " + f.Ruta);
                Afirmar.Igual(Constantes.RolBepInEx, e.Rol, "rol de " + f.Ruta);
            }
            Afirmar.Igual(Huella.DeArchivo(c.Ruta(Constantes.RutaCfg)), reg.Buscar(Constantes.RutaCfg).Sha256, "huella del cfg creado");
            Afirmar.Igual(Constantes.RolCfg, reg.Buscar(Constantes.RutaCfg).Rol, "rol del cfg");
            Afirmar.Igual(c.Paquete.Mod.Sha256, reg.Buscar(Constantes.RutaMod).Sha256, "huella del mod");
            Afirmar.Igual(c.Paquete.ArchivosBepInEx.Count + 2, reg.Archivos.Count, "número de archivos listados (BepInEx + cfg + mod)");
            Afirmar.Cierto(reg.Carpetas.Contains("BepInEx\\core") && reg.Carpetas.Contains("BepInEx"), "el registro lista las carpetas que creó");
            Afirmar.Contiene(Textos.BepInExPuesto("5.4.23.6"), r.Texto(), "mensaje");
            Afirmar.Contiene(Textos.AbreElJuego, r.Texto(), "mensaje final");
        }

        private static void N02()
        {
            Caso c = Caso.Nuevo();
            Afirmar.Igual(0, c.Instalar().Codigo, "primera instalación");
            List<string> antes = c.Foto();
            Resultado r = c.Instalar();
            Afirmar.Igual(0, r.Codigo, "código de la repetición");
            Afirmar.Contiene(Textos.YaEstabaTodoInstalado("0.1.0"), r.Texto(), "debe decir que ya estaba");
            Afirmar.MismaFoto(antes, c.Foto(), "repetir instalar");
        }

        private static void N03()
        {
            Caso c = Caso.Nuevo();
            List<string> antes = c.Foto();
            Afirmar.Igual(0, c.Instalar().Codigo, "instalar");
            Afirmar.Cierto(Directory.Exists(c.Ruta("BepInEx\\core")), "instalado de verdad");
            Resultado r = c.Quitar();
            Afirmar.Igual(0, r.Codigo, "quitar: " + r.Texto());
            Afirmar.Contiene(Textos.ModQuitado, r.Texto(), "mensaje de quitar");
            Afirmar.Contiene(Textos.BepInExQuitado, r.Texto(), "mensaje de BepInEx");
            Afirmar.MismaFoto(antes, c.Foto(), "instalar y quitar");
            Afirmar.NoExiste(c.Ruta("BepInEx"), "la carpeta BepInEx");
        }

        private const string CfgAjena =
            "## Configuracion de otro programa\r\n[Logging.Console]\r\n\r\n## Consola\r\nEnabled = true\r\n\r\n"
            + "[Preloader.Entrypoint]\r\n\r\n## archivo\r\n# Default value: UnityEngine.dll\r\nAssembly = UnityEngine.CoreModule.dll\r\n\r\n"
            + "## tipo\r\nType = Camera\r\n\r\n## metodo\r\nMethod = Awake\r\n\r\n[Otra]\r\nValor = 7\r\n";

        private static Caso JuegoConBepInExAjeno()
        {
            Caso c = Caso.Nuevo();
            Mundo.PonerBepInExAjeno(c.Juego, "5.4.21.0", Pe.Maquina32, "BepInEx.dll");
            Mundo.Poner(c.Juego, Constantes.RutaCfg, CfgAjena);
            Mundo.Poner(c.Juego, "BepInEx\\plugins\\Otro\\Otro.dll", "plugin de otro");
            return c;
        }

        private static void N04()
        {
            Caso c = JuegoConBepInExAjeno();
            List<string> antes = c.Foto();
            byte[] cfgOriginal = File.ReadAllBytes(c.Ruta(Constantes.RutaCfg));
            Resultado r = c.Instalar();
            Afirmar.Igual(0, r.Codigo, "instalar: " + r.Texto());
            Afirmar.Contiene(Textos.UsaElTuyo("5.4.21"), r.Texto(), "debe decir que usa el BepInEx del jugador");

            // Solo aparecen 5 cosas nuevas: la carpeta del mod, el mod, el registro, la copia del cfg y el cfg cambiado.
            List<string> despues = c.Foto();
            List<string> nuevas = new List<string>();
            foreach (string l in despues) if (!antes.Contains(l)) nuevas.Add(l);
            Afirmar.Igual(5, nuevas.Count, "líneas nuevas o cambiadas: " + string.Join(" | ", nuevas.ToArray()));
            string[] esperadas = new string[]
            {
                "D BepInEx\\plugins\\EscapistsLAN", "F BepInEx\\plugins\\EscapistsLAN\\EscapistsLAN.dll ",
                "F BepInEx\\plugins\\EscapistsLAN\\instalacion.json ", "F BepInEx\\config\\BepInEx.cfg.antes-de-escapistslan-",
                "F BepInEx\\config\\BepInEx.cfg "
            };
            foreach (string e in esperadas)
            {
                bool hay = false;
                foreach (string n in nuevas) if (n.StartsWith(e, StringComparison.Ordinal)) hay = true;
                Afirmar.Cierto(hay, "falta lo nuevo «" + e + "»");
            }

            // La copia de seguridad es el cfg original, byte a byte, con la fecha original.
            string[] copias = Mundo.Copias(c.Juego);
            Afirmar.Igual(1, copias.Length, "copias del cfg");
            Afirmar.MismosBytes(cfgOriginal, copias[0], "copia de seguridad del cfg");
            Afirmar.Igual(Mundo.FechaVieja.Ticks, File.GetLastWriteTimeUtc(copias[0]).Ticks, "la copia conserva la fecha del cfg");

            // Del cfg solo cambian las tres claves (sus tres líneas), nada más.
            string[] lo = Encoding.UTF8.GetString(cfgOriginal).Split('\n');
            string[] ln = Mundo.Leer(c.Juego, Constantes.RutaCfg).Split('\n');
            Afirmar.Igual(lo.Length, ln.Length, "mismo número de líneas en el cfg");
            int distintas = 0;
            for (int i = 0; i < lo.Length; i++)
            {
                if (lo[i] == ln[i]) continue;
                distintas++;
                Afirmar.Cierto(ln[i].StartsWith("Assembly = ") || ln[i].StartsWith("Type = ") || ln[i].StartsWith("Method = "), "línea cambiada que no es de las tres claves: " + ln[i]);
            }
            Afirmar.Igual(3, distintas, "líneas cambiadas del cfg");
            Afirmar.Cierto(ConfigBepInEx.TieneEntrada(Mundo.Leer(c.Juego, Constantes.RutaCfg)), "el cfg ya tiene el punto de entrada");

            RegistroInstalacion reg = RegistroInstalacion.Cargar(c.Juego);
            Afirmar.Cierto(!reg.BepInExNuestro, "BepInEx no es nuestro");
            Afirmar.Igual("5.4.21", reg.BepInExVersion, "versión del BepInEx del jugador");
            Afirmar.Igual(1, reg.CopiasCfg.Count, "copias anotadas");
            Afirmar.Igual(1, reg.Archivos.Count, "solo el mod está en la lista de archivos");

            // Quitar: el cfg vuelve a como estaba, su BepInEx y su plugin se quedan.
            Resultado q = c.Quitar();
            Afirmar.Igual(0, q.Codigo, "quitar: " + q.Texto());
            Afirmar.Contiene(Textos.CfgRestaurado, q.Texto(), "mensaje del cfg");
            Afirmar.Contiene(Textos.BepInExSeQuedaEraTuyo, q.Texto(), "mensaje de BepInEx");
            Afirmar.MismosBytes(cfgOriginal, c.Ruta(Constantes.RutaCfg), "cfg tras quitar");
            Afirmar.Igual(0, Mundo.Copias(c.Juego).Length, "la copia de seguridad se borra al restaurar");
            Afirmar.Existe(c.Ruta("BepInEx\\plugins\\Otro\\Otro.dll"), "el plugin del jugador");
            Afirmar.MismaFoto(antes, c.Foto(), "instalar y quitar con BepInEx ajeno");
        }

        private static List<string> Rechazar(Caso c, TipoBepInEx tipoEsperado)
        {
            List<string> antes = c.Foto();
            Resultado r = c.Instalar();
            Afirmar.Igual(1, r.Codigo, "código de salida (nada cambia): " + r.Texto());
            Afirmar.Contiene(Textos.NoSeCambioNada, r.Texto(), "debe decir que no cambió nada");
            Afirmar.MismaFoto(antes, c.Foto(), "instalar rechazado");
            Afirmar.Igual(tipoEsperado, c.Motor.Analizar(c.Juego).BepInEx.Tipo, "tipo de BepInEx reconocido");
            Afirmar.Igual(Accion.NoSePuede, c.Motor.Analizar(c.Juego).Accion, "acción decidida");
            // Quitar tampoco cambia nada si no hay nada nuestro.
            Resultado q = c.Quitar();
            Afirmar.Igual(0, q.Codigo, "quitar sin nada nuestro");
            Afirmar.MismaFoto(antes, c.Foto(), "quitar sin nada nuestro");
            return antes;
        }

        private static void N05()
        {
            Caso c = Caso.Nuevo();
            Mundo.PonerBepInExAjeno(c.Juego, "5.4.23.6", Pe.Maquina64, "BepInEx.dll");
            Rechazar(c, TipoBepInEx.De64Bits);
            Afirmar.Contiene("64 bits", c.Instalar().Texto(), "el mensaje dice por qué");
        }

        private static void N06()
        {
            Caso c = Caso.Nuevo();
            Mundo.PonerBepInExAjeno(c.Juego, "6.0.0.738", Pe.Maquina32, "BepInEx.Core.dll");
            Rechazar(c, TipoBepInEx.Version6);
            Afirmar.Contiene("BepInEx 5", c.Instalar().Texto(), "el mensaje dice qué versión hace falta");
        }

        private static void N07()
        {
            // winhttp.dll suelto, sin BepInEx\core: otro cargador.
            Caso suelto = Caso.Nuevo();
            Mundo.Poner(suelto.Juego, "winhttp.dll", Mundo.PeFalso(Pe.Maquina32, "otro cargador"));
            Rechazar(suelto, TipoBepInEx.OtroCargador);
            // BepInEx\core sin winhttp.dll.
            Caso sinWin = Caso.Nuevo();
            Mundo.Poner(sinWin.Juego, "BepInEx\\core\\BepInEx.dll", Mundo.DllFalsa("5.4.23.6", "anycpu"));
            Rechazar(sinWin, TipoBepInEx.OtroCargador);
            // Restos de doorstop sin nada más.
            Caso restos = Caso.Nuevo();
            Mundo.Poner(restos.Juego, "doorstop_config.ini", "[General]\r\n");
            Rechazar(restos, TipoBepInEx.OtroCargador);
            // winhttp.dll que no es una librería de verdad.
            Caso roto = Caso.Nuevo();
            Mundo.Poner(roto.Juego, "winhttp.dll", "esto no es una dll");
            Mundo.Poner(roto.Juego, "BepInEx\\core\\BepInEx.dll", Mundo.DllFalsa("5.4.23.6", "anycpu"));
            Rechazar(roto, TipoBepInEx.NoReconocido);
        }

        private static void N98()
        {
            foreach (string rel in new string[] { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "BepInEx\\core\\0Harmony.dll", "BepInEx\\core\\BepInEx.dll" })
            {
                Caso c = Caso.Nuevo();
                List<string> limpio = c.Foto();
                Afirmar.Igual(0, c.Instalar().Codigo, "instalar");
                byte[] habia = File.ReadAllBytes(c.Ruta(rel));
                File.Delete(c.Ruta(rel));
                Diagnostico d = c.Motor.Analizar(c.Juego);
                Afirmar.Igual(TipoBepInEx.NuestroIncompleto, d.BepInEx.Tipo, "tipo sin " + rel);
                Afirmar.Contiene("repondría", c.Motor.Comprobar(c.Juego).Texto(), "comprobar lo dice sin " + rel);
                Resultado r = c.Instalar();
                Afirmar.Igual(0, r.Codigo, "reparar " + rel);
                Afirmar.Contiene(Textos.BepInExCompletado(1), r.Texto(), "dice qué hizo con " + rel);
                Afirmar.Igual(Huella.Sha256(habia), Huella.DeArchivo(c.Ruta(rel)), "vuelve igual " + rel);
                Afirmar.Igual(Accion.NadaQueHacer, c.Motor.Analizar(c.Juego).Accion, "queda listo " + rel);

                // Sin repararlo antes, quitar también deja la carpeta como estaba.
                File.Delete(c.Ruta(rel));
                Afirmar.Igual(0, c.Quitar().Codigo, "quitar sin " + rel);
                Afirmar.MismaFoto(limpio, c.Foto(), "limpio sin " + rel);
            }
        }

        private static void N99()
        {
            // El nuestro, pero alguien cambió una pieza y falta otra: no se sabe qué quiere, así que no se pisa.
            Caso c = Caso.Nuevo();
            c.Instalar();
            Mundo.Poner(c.Juego, "BepInEx\\core\\0Harmony.dll", "otra harmony");
            File.Delete(c.Ruta("winhttp.dll"));
            NoSePisa(c);
            // Uno ajeno al que le falta winhttp.dll, con nuestro mod dentro: el registro dice que no lo pusimos nosotros.
            Caso ajeno = Caso.Nuevo();
            Mundo.PonerBepInExAjeno(ajeno.Juego, "5.4.21.0", Pe.Maquina32, "BepInEx.dll");
            Afirmar.Igual(0, ajeno.Instalar().Codigo, "instalar sobre el ajeno");
            File.Delete(ajeno.Ruta("winhttp.dll"));
            NoSePisa(ajeno);
            // El nuestro con una pieza cambiada y ninguna de menos: se usa como está.
            Caso cambiado = Caso.Nuevo();
            cambiado.Instalar();
            Mundo.Poner(cambiado.Juego, "BepInEx\\core\\0Harmony.dll", "otra harmony");
            Afirmar.Igual(TipoBepInEx.Otro5x32, cambiado.Motor.Analizar(cambiado.Juego).BepInEx.Tipo, "cambiado sin faltar nada");
        }

        private static void NoSePisa(Caso c)
        {
            List<string> antes = c.Foto();
            Afirmar.Igual(TipoBepInEx.OtroCargador, c.Motor.Analizar(c.Juego).BepInEx.Tipo, "tipo");
            Afirmar.Igual(1, c.Instalar().Codigo, "instalar se niega");
            Afirmar.MismaFoto(antes, c.Foto(), "instalar no cambia nada");
        }

        private static void N08()
        {
            Caso c = Caso.Nuevo();
            c.Procesos.Abierto = true;
            List<string> antes = c.Foto();
            Resultado r = c.Instalar();
            Afirmar.Igual(1, r.Codigo, "instalar con el juego abierto");
            Afirmar.Igual(Textos.CierraElJuego, r.Texto(), "mensaje");
            Afirmar.MismaFoto(antes, c.Foto(), "instalar con el juego abierto");

            c.Procesos.Abierto = false;
            Afirmar.Igual(0, c.Instalar().Codigo, "instalar con el juego cerrado");
            List<string> instalado = c.Foto();
            c.Procesos.Abierto = true;
            Resultado q = c.Quitar();
            Afirmar.Igual(1, q.Codigo, "quitar con el juego abierto");
            Afirmar.Igual(Textos.CierraElJuego, q.Texto(), "mensaje de quitar");
            Afirmar.MismaFoto(instalado, c.Foto(), "quitar con el juego abierto");

            Resultado comp = c.Motor.Comprobar(c.Juego);
            Afirmar.Igual(0, comp.Codigo, "comprobar con el juego abierto");
            Afirmar.Contiene(Textos.EstadoDelJuego(true), comp.Texto(), "comprobar dice que está abierto");
        }

        private static void N09()
        {
            Caso c = Caso.Nuevo();
            Afirmar.Igual(0, c.Instalar().Codigo, "instalar");
            // El jugador cambia a mano un archivo de BepInEx y el mod.
            File.WriteAllText(c.Ruta("BepInEx\\core\\0Harmony.dll"), "version del jugador");
            File.WriteAllText(c.Ruta(Constantes.RutaMod), "mod modificado por el jugador");
            Resultado q = c.Quitar();
            Afirmar.Igual(0, q.Codigo, "quitar: " + q.Texto());
            Afirmar.Existe(c.Ruta("BepInEx\\core\\0Harmony.dll"), "el archivo de BepInEx cambiado se conserva");
            Afirmar.Igual("version del jugador", File.ReadAllText(c.Ruta("BepInEx\\core\\0Harmony.dll")), "contenido conservado de 0Harmony.dll");
            Afirmar.Existe(c.Ruta(Constantes.RutaMod), "el mod cambiado se conserva");
            Afirmar.Igual("mod modificado por el jugador", File.ReadAllText(c.Ruta(Constantes.RutaMod)), "contenido conservado del mod");
            Afirmar.Contiene("BepInEx\\core\\0Harmony.dll", q.Texto(), "lo dice");
            Afirmar.Contiene(Constantes.RutaMod, q.Texto(), "lo dice (mod)");
            // Lo que no se cambió sí se borra.
            Afirmar.NoExiste(c.Ruta("winhttp.dll"), "winhttp.dll sin cambios se borra");
            Afirmar.NoExiste(c.Ruta("BepInEx\\core\\BepInEx.dll"), "BepInEx.dll sin cambios se borra");
            Afirmar.NoExiste(c.Ruta(Constantes.RutaRegistro), "el registro se borra");
        }

        private static void N10()
        {
            Caso c = Caso.Nuevo();
            Mundo.Poner(c.Juego, Constantes.RutaMod, "mod viejo");
            string mod = c.Ruta(Constantes.RutaMod);
            File.SetAttributes(mod, FileAttributes.ReadOnly);
            try
            {
                List<string> antes = c.Foto();
                Resultado r = c.Instalar();
                Afirmar.Igual(2, r.Codigo, "código de un fallo a mitad: " + r.Texto());
                Afirmar.Contiene("deshecho", r.Texto(), "debe decir que deshizo");
                Afirmar.MismaFoto(antes, c.Foto(), "fallo a mitad");
                Afirmar.NoExiste(c.Ruta("winhttp.dll"), "BepInEx no se queda a medias");
                Afirmar.Cierto((File.GetAttributes(mod) & FileAttributes.ReadOnly) != 0, "el mod viejo sigue de solo lectura");
            }
            finally
            {
                File.SetAttributes(mod, FileAttributes.Normal);
            }
        }

        private static void N11()
        {
            Caso c = Caso.Nuevo();
            // El registro es una carpeta con algo dentro: no se puede crear el archivo, y es lo último que se escribe.
            Mundo.Poner(c.Juego, Constantes.RutaRegistro + "\\dentro.txt", "x");
            List<string> antes = c.Foto();
            Resultado r = c.Instalar();
            Afirmar.Igual(2, r.Codigo, "código de un fallo en el último paso: " + r.Texto());
            Afirmar.MismaFoto(antes, c.Foto(), "fallo en el último paso");
            Afirmar.NoExiste(c.Ruta("winhttp.dll"), "BepInEx deshecho");
            Afirmar.NoExiste(c.Ruta(Constantes.RutaMod), "mod deshecho");
        }

        private static void N12()
        {
            Caso c = JuegoConBepInExAjeno();
            Mundo.Poner(c.Juego, Constantes.RutaMod, "mod viejo");
            string mod = c.Ruta(Constantes.RutaMod);
            File.SetAttributes(mod, FileAttributes.ReadOnly);
            try
            {
                List<string> antes = c.Foto();
                byte[] cfgOriginal = File.ReadAllBytes(c.Ruta(Constantes.RutaCfg));
                Resultado r = c.Instalar();
                Afirmar.Igual(2, r.Codigo, "código: " + r.Texto());
                Afirmar.MismosBytes(cfgOriginal, c.Ruta(Constantes.RutaCfg), "el cfg ajeno vuelve a como estaba");
                Afirmar.Igual(0, Mundo.Copias(c.Juego).Length, "la copia de seguridad no se queda");
                Afirmar.MismaFoto(antes, c.Foto(), "fallo a mitad con BepInEx ajeno");
            }
            finally
            {
                File.SetAttributes(mod, FileAttributes.Normal);
            }
        }

        private static void N13()
        {
            Caso c = Caso.Nuevo();
            Afirmar.Igual(0, c.Instalar().Codigo, "instalar");
            List<string> instalado = c.Foto();
            // winhttp.dll es el último archivo de BepInEx que se borra: lo bloqueamos (se puede leer, no borrar).
            Resultado r;
            using (new FileStream(c.Ruta("winhttp.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                r = c.Quitar();
            }
            Afirmar.Igual(2, r.Codigo, "código con un archivo bloqueado: " + r.Texto());
            Afirmar.MismaFoto(instalado, c.Foto(), "quitar fallido");
            // Con el bloqueo quitado, quitar funciona y deja la carpeta como al principio.
            Afirmar.Igual(0, c.Quitar().Codigo, "quitar sin bloqueo");
            Afirmar.NoExiste(c.Ruta("BepInEx"), "BepInEx tras quitar");
        }

        private static void N14()
        {
            Caso c = Caso.Nuevo();
            // Le quitamos el ensamblado del juego: ya no vale.
            File.Delete(c.Ruta(Constantes.EnsamblajeJuego));
            Caso vacio = Caso.Nuevo();
            string soloExe = Mundo.CarpetaNueva("soloexe");
            Mundo.Poner(soloExe, Constantes.ExeJuego, "exe");
            string[] carpetas = new string[] { c.Juego, soloExe, Mundo.CarpetaNueva("vacia"), Path.Combine(Mundo.Base, "no-existe") };
            foreach (string carpeta in carpetas)
            {
                bool existe = Directory.Exists(carpeta);
                List<string> antes = existe ? Mundo.Foto(carpeta, true) : null;
                Resultado i = vacio.Motor.Instalar(carpeta);
                Resultado q = vacio.Motor.Quitar(carpeta, true);
                Resultado k = vacio.Motor.Comprobar(carpeta);
                Afirmar.Igual(1, i.Codigo, "instalar en " + carpeta);
                Afirmar.Igual(1, q.Codigo, "quitar en " + carpeta);
                Afirmar.Igual(1, k.Codigo, "comprobar en " + carpeta);
                Afirmar.Contiene("no parece la de The Escapists 2", i.Texto(), "mensaje de instalar");
                if (existe) Afirmar.MismaFoto(antes, Mundo.Foto(carpeta, true), "carpeta que no es el juego: " + carpeta);
                else Afirmar.NoExiste(carpeta, "no se debe crear una carpeta que no existe");
            }
        }

        private static void N15()
        {
            // Limpia.
            Caso c = Caso.Nuevo();
            List<string> antes = c.Foto();
            Resultado r = c.Motor.Comprobar(c.Juego);
            Afirmar.Igual(0, r.Codigo, "comprobar limpia");
            Afirmar.Contiene(Textos.JuegoEn(c.Juego), r.Texto(), "dice dónde está el juego");
            Afirmar.Contiene("no hay.", r.Texto(), "dice que no hay BepInEx");
            Afirmar.Contiene("no está instalado", r.Texto(), "dice que no hay mod");
            Afirmar.Contiene("pondría BepInEx 5.4.23.6 y el mod 0.1.0", r.Texto(), "dice qué haría instalar");
            Afirmar.MismaFoto(antes, c.Foto(), "comprobar en limpio");

            // Instalada.
            c.Instalar();
            antes = c.Foto();
            r = c.Motor.Comprobar(c.Juego);
            Afirmar.Contiene("la misma que trae este instalador", r.Texto(), "BepInEx nuestro");
            Afirmar.Contiene("versión 0.1.0, al día", r.Texto(), "mod al día");
            Afirmar.Contiene("no cambiaría nada, ya está todo", r.Texto(), "no haría nada");
            Afirmar.MismaFoto(antes, c.Foto(), "comprobar instalada");

            // Con BepInEx ajeno.
            Caso a = JuegoConBepInExAjeno();
            antes = a.Foto();
            r = a.Motor.Comprobar(a.Juego);
            Afirmar.Contiene("la versión 5.4.21 de 32 bits", r.Texto(), "BepInEx ajeno con su versión");
            Afirmar.Contiene("ajustaría 3 líneas de BepInEx.cfg", r.Texto(), "dice que ajustaría el cfg");
            Afirmar.MismaFoto(antes, a.Foto(), "comprobar con BepInEx ajeno");

            // Rechazada.
            Caso d = Caso.Nuevo();
            Mundo.PonerBepInExAjeno(d.Juego, "5.4.23.6", Pe.Maquina64, "BepInEx.dll");
            antes = d.Foto();
            r = d.Motor.Comprobar(d.Juego);
            Afirmar.Contiene("de 64 bits", r.Texto(), "BepInEx de 64 bits");
            Afirmar.Contiene("no cambiaría nada", r.Texto(), "no instalaría");
            Afirmar.MismaFoto(antes, d.Foto(), "comprobar con 64 bits");
        }

        private static void N16()
        {
            // Como una instancia del laboratorio: exactamente nuestro BepInEx, puesto por otro, con su cfg ya bueno.
            Caso c = Caso.Nuevo();
            foreach (ArchivoPaquete f in c.Paquete.ArchivosBepInEx) Mundo.Poner(c.Juego, f.Ruta, f.Bytes);
            Mundo.Poner(c.Juego, Constantes.RutaCfg, ConfigBepInEx.TextoNuestro());
            List<string> antes = c.Foto();
            Afirmar.Igual(TipoBepInEx.Nuestro, c.Motor.Analizar(c.Juego).BepInEx.Tipo, "se reconoce como el nuestro");
            Resultado r = c.Instalar();
            Afirmar.Igual(0, r.Codigo, "instalar: " + r.Texto());
            Afirmar.Contiene(Textos.BepInExYaEstaba("5.4.23.6"), r.Texto(), "dice que BepInEx ya estaba");
            foreach (string linea in antes) Afirmar.Cierto(c.Foto().Contains(linea), "no se toca «" + linea + "»");
            Afirmar.Cierto(!RegistroInstalacion.Cargar(c.Juego).BepInExNuestro, "no lo puso este instalador");
            Afirmar.Igual(0, c.Quitar().Codigo, "quitar");
            Afirmar.MismaFoto(antes, c.Foto(), "quitar no toca el BepInEx que no puso el instalador");
        }

        private static void N17()
        {
            Caso c = Caso.Nuevo();
            List<string> original = c.Foto();
            Afirmar.Igual(0, c.Instalar().Codigo, "instalar la 0.1.0");
            List<string> v1 = c.Foto();
            // Sale una versión nueva del mod con otro instalador.
            PaqueteDePrueba p2 = new PaqueteDePrueba("0.2.0", "mod de pega 0.2.0");
            Motor m2 = new Motor(Mundo.CrearEntorno(p2));
            Resultado comp = m2.Comprobar(c.Juego);
            Afirmar.Contiene("versión 0.1.0; este instalador trae la 0.2.0", comp.Texto(), "comprobar cuenta que hay otra versión");
            Resultado r = m2.Instalar(c.Juego);
            Afirmar.Igual(0, r.Codigo, "actualizar: " + r.Texto());
            Afirmar.Contiene(Textos.ModActualizado("0.1.0", "0.2.0"), r.Texto(), "mensaje de actualizar");
            Afirmar.MismosBytes(p2.Mod.Bytes, c.Ruta(Constantes.RutaMod), "mod nuevo");
            // Solo cambian el mod y el registro.
            List<string> v2 = c.Foto();
            List<string> cambiadas = new List<string>();
            foreach (string l in v2) if (!v1.Contains(l)) cambiadas.Add(l);
            Afirmar.Igual(2, cambiadas.Count, "cambian solo el mod y el registro: " + string.Join(" | ", cambiadas.ToArray()));
            RegistroInstalacion reg = RegistroInstalacion.Cargar(c.Juego);
            Afirmar.Igual("0.2.0", reg.ModVersion, "versión anotada");
            Afirmar.Cierto(reg.BepInExNuestro, "BepInEx sigue siendo nuestro");
            Afirmar.Igual(0, m2.Quitar(c.Juego, false).Codigo, "quitar");
            Afirmar.MismaFoto(original, c.Foto(), "actualizar y quitar");
        }

        private static void N18()
        {
            Caso c = Caso.Nuevo();
            List<string> original = c.Foto();
            c.Instalar();
            c.SimularUnArranque();
            byte[] ajustes = File.ReadAllBytes(c.Ruta(Constantes.RutaAjustes));
            Resultado q = c.Quitar();
            Afirmar.Igual(0, q.Codigo, "quitar: " + q.Texto());
            Afirmar.Contiene(Textos.AjustesConservados, q.Texto(), "dice que conserva los ajustes");
            Afirmar.MismosBytes(ajustes, c.Ruta(Constantes.RutaAjustes), "ajustes del jugador");
            Afirmar.NoExiste(c.Ruta("winhttp.dll"), "winhttp.dll");
            Afirmar.NoExiste(c.Ruta(Constantes.RutaCfg), "el BepInEx.cfg reescrito por BepInEx (sigue con nuestros valores)");
            Afirmar.NoExiste(c.Ruta(Constantes.RutaLog), "LogOutput.log");
            Afirmar.NoExiste(c.Ruta(Constantes.CarpetaCache), "cache");
            Afirmar.NoExiste(c.Ruta("BepInEx\\patchers"), "patchers vacía");
            Afirmar.NoExiste(c.Ruta(Constantes.CarpetaMod), "la carpeta del mod");
            // Lo único que queda de más son los ajustes y la carpeta que los contiene.
            List<string> sobran = new List<string>();
            foreach (string l in c.Foto()) if (!original.Contains(l)) sobran.Add(l);
            Afirmar.Igual(3, sobran.Count, "sobran solo BepInEx, BepInEx\\config y los ajustes: " + string.Join(" | ", sobran.ToArray()));
            Afirmar.Cierto(sobran.Contains("D BepInEx") && sobran.Contains("D BepInEx\\config"), "carpetas que quedan: " + string.Join(" | ", sobran.ToArray()));
        }

        private static void N19()
        {
            Caso c = Caso.Nuevo();
            List<string> original = c.Foto();
            c.Instalar();
            c.SimularUnArranque();
            Resultado q = c.Motor.Quitar(c.Juego, true);
            Afirmar.Igual(0, q.Codigo, "quitar --borrar-ajustes: " + q.Texto());
            Afirmar.Contiene(Textos.AjustesBorrados, q.Texto(), "dice que borra los ajustes");
            Afirmar.MismaFoto(original, c.Foto(), "instalar, arrancar y quitar con --borrar-ajustes");
        }

        private static void N20()
        {
            Caso c = Caso.Nuevo();
            c.Instalar();
            // El jugador enciende la consola de BepInEx: un valor que escribió el instalador.
            string cfg = c.Ruta(Constantes.RutaCfg);
            File.WriteAllText(cfg, File.ReadAllText(cfg).Replace("[Logging.Console]\r\nEnabled = false", "[Logging.Console]\r\nEnabled = true"), new UTF8Encoding(false));
            Afirmar.Cierto(File.ReadAllText(cfg).Contains("Enabled = true"), "preparación: valor cambiado");
            Resultado q = c.Quitar();
            Afirmar.Igual(0, q.Codigo, "quitar: " + q.Texto());
            Afirmar.Existe(cfg, "el cfg que el jugador cambió se conserva");
            Afirmar.Contiene(Constantes.RutaCfg, q.Texto(), "lo dice");
            Afirmar.NoExiste(c.Ruta("winhttp.dll"), "el resto de BepInEx sí se quita");
        }

        private static void N21()
        {
            Caso c = Caso.Nuevo();
            c.Instalar();
            Mundo.Poner(c.Juego, "BepInEx\\plugins\\OtroMod\\OtroMod.dll", "mod de otro");
            Resultado q = c.Quitar();
            Afirmar.Igual(0, q.Codigo, "quitar: " + q.Texto());
            Afirmar.Contiene(Textos.BepInExSeQuedaPorOtrosMods, q.Texto(), "dice que BepInEx se queda");
            Afirmar.Existe(c.Ruta("winhttp.dll"), "BepInEx se queda (winhttp.dll)");
            Afirmar.Existe(c.Ruta(Constantes.RutaCfg), "BepInEx se queda (cfg)");
            Afirmar.Existe(c.Ruta("BepInEx\\plugins\\OtroMod\\OtroMod.dll"), "el mod de otro");
            Afirmar.NoExiste(c.Ruta(Constantes.CarpetaMod), "nuestro mod sí se quita");
            Afirmar.Igual(TipoBepInEx.Nuestro, c.Motor.Analizar(c.Juego).BepInEx.Tipo, "BepInEx queda entero");
        }

        private static void N22()
        {
            Caso c = Caso.Nuevo();
            Mundo.PonerBepInExAjeno(c.Juego, "5.4.21.0", Pe.Maquina32, "BepInEx.dll");
            List<string> antes = c.Foto();
            Resultado r = c.Instalar();
            Afirmar.Igual(0, r.Codigo, "instalar: " + r.Texto());
            Afirmar.Contiene(Textos.CfgCreado, r.Texto(), "dice que creó el cfg");
            Afirmar.Cierto(ConfigBepInEx.TieneEntrada(Mundo.Leer(c.Juego, Constantes.RutaCfg)), "el cfg creado tiene las tres claves");
            Afirmar.Igual(0, Mundo.Copias(c.Juego).Length, "sin cfg previo no hay copia que hacer");
            Afirmar.Igual(0, c.Quitar().Codigo, "quitar");
            Afirmar.MismaFoto(antes, c.Foto(), "BepInEx ajeno sin cfg, instalar y quitar");
        }

        private static void N23()
        {
            Caso c = Caso.Nuevo();
            c.Instalar();
            c.SimularUnArranque();
            List<string> antes = c.Foto();
            Resultado r = c.Instalar();
            Afirmar.Igual(0, r.Codigo, "repetir tras un arranque");
            Afirmar.Contiene(Textos.YaEstabaTodoInstalado("0.1.0"), r.Texto(), "debe decir que ya estaba");
            Afirmar.MismaFoto(antes, c.Foto(), "repetir instalar tras un arranque");
        }

        private static void N24()
        {
            Caso c = Caso.Nuevo();
            List<string> antes = c.Foto();
            Resultado q = c.Quitar();
            Afirmar.Igual(0, q.Codigo, "quitar sin nada");
            Afirmar.Contiene(Textos.NadaQueQuitar, q.Texto(), "mensaje");
            Afirmar.MismaFoto(antes, c.Foto(), "quitar sin nada instalado");
            Resultado q2 = c.Motor.Quitar(c.Juego, true);
            Afirmar.Igual(0, q2.Codigo, "quitar --borrar-ajustes sin nada");
            Afirmar.MismaFoto(antes, c.Foto(), "quitar --borrar-ajustes sin nada instalado");
        }

        private static void N25()
        {
            Caso c = Caso.Nuevo();
            List<string> protegido = Mundo.FotoProtegida(c.Juego);
            Afirmar.Cierto(protegido.Count >= 5, "preparación: hay archivos protegidos que vigilar (" + protegido.Count + ")");
            Afirmar.Igual(0, c.Instalar().Codigo, "instalar");
            Afirmar.MismaFoto(protegido, Mundo.FotoProtegida(c.Juego), "tras instalar");
            c.SimularUnArranque();
            Afirmar.Igual(0, c.Motor.Quitar(c.Juego, true).Codigo, "quitar");
            Afirmar.MismaFoto(protegido, Mundo.FotoProtegida(c.Juego), "tras quitar");
        }

        private static void N26()
        {
            // Nuestro BepInEx, pero con un archivo de core cambiado: ya no es «el nuestro» y no se pisa.
            Caso c = Caso.Nuevo();
            foreach (ArchivoPaquete f in c.Paquete.ArchivosBepInEx) Mundo.Poner(c.Juego, f.Ruta, f.Bytes);
            Mundo.Poner(c.Juego, "BepInEx\\core\\0Harmony.dll", "harmony cambiado por el jugador");
            Afirmar.Igual(TipoBepInEx.Otro5x32, c.Motor.Analizar(c.Juego).BepInEx.Tipo, "tipo");
            List<string> antes = c.Foto();
            Resultado r = c.Instalar();
            Afirmar.Igual(0, r.Codigo, "instalar: " + r.Texto());
            Afirmar.Contiene(Textos.UsaElTuyo("5.4.23.6"), r.Texto(), "usa el suyo");
            Afirmar.Igual("harmony cambiado por el jugador", File.ReadAllText(c.Ruta("BepInEx\\core\\0Harmony.dll")), "su archivo no se pisa");
            Afirmar.Igual(0, c.Quitar().Codigo, "quitar");
            Afirmar.Cierto(Directory.Exists(c.Ruta("BepInEx\\core")), "su BepInEx se queda");
            Afirmar.Igual(0, c.Foto().FindAll(delegate(string l) { return !antes.Contains(l); }).Count, "no queda nada de más");
        }

        private static void N27()
        {
            Caso c = Caso.Nuevo();
            Afirmar.Igual(0, c.Instalar().Codigo, "instalar");
            File.WriteAllText(c.Ruta(Constantes.RutaRegistro), "{ esto no es un registro valido");
            Resultado q = c.Quitar();
            Afirmar.Igual(0, q.Codigo, "quitar: " + q.Texto());
            Afirmar.Contiene(Textos.SinRegistro, q.Texto(), "avisa de que no hay registro");
            Afirmar.NoExiste(c.Ruta(Constantes.RutaMod), "el mod se quita");
            Afirmar.Existe(c.Ruta("winhttp.dll"), "BepInEx no se toca sin registro");
            Afirmar.Existe(c.Ruta("BepInEx\\core\\BepInEx.dll"), "BepInEx no se toca sin registro (core)");
        }

        private static void N28()
        {
            Caso c = Caso.Nuevo();
            Mundo.PonerBepInExAjeno(c.Juego, "5.4.21.0", Pe.Maquina32, "BepInEx.dll");
            string buena = "[Otra]\r\nValor = 1\r\n\r\n[Preloader.Entrypoint]\r\nAssembly = UnityEngine.dll\r\nType = Application\r\nMethod = .cctor\r\n";
            Mundo.Poner(c.Juego, Constantes.RutaCfg, buena);
            byte[] original = File.ReadAllBytes(c.Ruta(Constantes.RutaCfg));
            Resultado r = c.Instalar();
            Afirmar.Igual(0, r.Codigo, "instalar: " + r.Texto());
            Afirmar.MismosBytes(original, c.Ruta(Constantes.RutaCfg), "el cfg no se toca");
            Afirmar.Igual(Mundo.FechaVieja.Ticks, File.GetLastWriteTimeUtc(c.Ruta(Constantes.RutaCfg)).Ticks, "ni su fecha");
            Afirmar.Igual(0, Mundo.Copias(c.Juego).Length, "ni se hace copia");
            Afirmar.NoContiene(Textos.CfgAjustado("x").Substring(0, 20), r.Texto(), "no dice que lo ajustó");
        }

        private static void N29()
        {
            Caso c = JuegoConBepInExAjeno();
            Afirmar.Igual(0, c.Instalar().Codigo, "primera instalación");
            string copia1 = Mundo.Copias(c.Juego)[0];
            byte[] original = File.ReadAllBytes(copia1);
            // El jugador (u otro programa) vuelve a poner un punto de entrada distinto y se instala otra vez.
            string cfg = c.Ruta(Constantes.RutaCfg);
            File.WriteAllText(cfg, File.ReadAllText(cfg).Replace("Type = Application", "Type = Otro"), new UTF8Encoding(false));
            Afirmar.Igual(0, c.Instalar().Codigo, "segunda instalación");
            string[] copias = Mundo.Copias(c.Juego);
            Afirmar.Igual(2, copias.Length, "dos copias distintas");
            Afirmar.MismosBytes(original, copia1, "la primera copia (la original del jugador) no se toca");
            // Quitar devuelve el cfg ORIGINAL y borra las dos copias.
            Afirmar.Igual(0, c.Quitar().Codigo, "quitar");
            Afirmar.MismosBytes(original, c.Ruta(Constantes.RutaCfg), "el cfg original vuelve");
            Afirmar.Igual(0, Mundo.Copias(c.Juego).Length, "no queda ninguna copia");
        }
    }
}
