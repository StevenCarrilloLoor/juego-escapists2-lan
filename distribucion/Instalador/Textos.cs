// Todo lo que ve el jugador, en un solo sitio y en español sencillo. La consola y la ventana futura usan estas mismas frases.
// Cada error dice qué hacer. Nada de jerga: el jugador no sabe qué es BepInEx; el nombre solo sale donde hace falta para
// que quien le ayude lo reconozca.
using System;
using System.Collections.Generic;
using System.IO;

namespace EscapistsLAN.Instalador
{
    public static class Textos
    {
        public const string PaqueteIncompleto =
            "Este instalador está incompleto (le faltan archivos por dentro). Vuelve a descargarlo.";

        public const string JuegoNoEncontrado =
            "No encuentro The Escapists 2 en este ordenador. Instálalo desde Steam y vuelve a probar, o indica su carpeta con --carpeta \"<ruta>\".";

        public const string CierraElJuego = "Cierra The Escapists 2 y vuelve a probar.";
        public const string NoSeCambioNada = "No he cambiado nada.";
        public const string AbreElJuego = "Abre The Escapists 2 desde Steam.";
        public const string Listo = "Listo.";

        // ---- El menú del doble clic (Guia) ----

        /// <summary>Con el menú abierto, los textos que sugieren una orden escrita nombran en su lugar la opción del menú.</summary>
        internal static bool EnGuia;

        public const string GuiaQueEs = "Juega The Escapists 2 con tus amigos por la red de casa o por una VPN.\r\n"
            + "Solo añade archivos: no reemplaza ninguno del juego ni toca tus partidas.";
        public const string GuiaJugar = "Jugar (abre The Escapists 2)";
        public const string GuiaPermitirAmigos = "Dejar que tus amigos entren en las partidas que crees";
        public const string GuiaQuitarPermiso = "Quitar el permiso del cortafuegos que puso este programa";
        public const string GuiaQuitar = "Quitar el mod";
        public const string GuiaOtraCarpeta = "Elegir otra carpeta del juego";
        public const string GuiaSalir = "Salir";
        public const string GuiaYaLoCerre = "Ya lo cerré: mirar otra vez";
        public const string GuiaEscribeNumero = "Escribe un número y pulsa Intro: ";
        public const string GuiaCarpeta = "Carpeta (en blanco, nada): ";
        public const string GuiaInstalando = "Instalando…";
        public const string GuiaAbriendo = "Abriendo The Escapists 2 en Steam. Ya puedes cerrar esta ventana.";
        public const string GuiaIntroParaCerrar = "Pulsa Intro para cerrar.";
        public const string GuiaVarias = "Hay más de una copia de The Escapists 2. ¿En cuál?";
        public const string GuiaPreguntaQuitar =
            "¿Quito el mod? Tus partidas no se tocan. Escribe s y pulsa Intro para quitarlo (cualquier otra respuesta cancela): ";
        public const string GuiaPreguntaAjustes =
            "¿Borro también tu nombre y las direcciones que guardaste en el mod? [s/N] ";
        public const string GuiaPideCarpeta =
            "Arrastra hasta aquí la carpeta del juego (o pega su ruta) y pulsa Intro.\r\n"
            + "En Steam: clic derecho en The Escapists 2 > Administrar > Explorar archivos locales.";
        public const string GuiaNoEncontrado = "No encuentro The Escapists 2 en este PC. ¿Está instalado desde Steam?\r\n" + GuiaPideCarpeta;
        public const string GuiaComoSeJuega =
            "Para jugar juntos:\r\n"
            + "  1. Todos con este mod y en la misma red: la de casa o la misma VPN (ZeroTier, Tailscale, Radmin VPN).\r\n"
            + "  2. Uno abre JUGAR POR LAN en el menú del juego, pulsa Crear partida y dice la dirección que sale en grande.\r\n"
            + "  3. Los demás pulsan Unirse a una partida y escriben esa dirección.";

        public static string GuiaTitulo(string version)
        {
            return "ESCAPISTS 2 LAN " + version;
        }

        public static string GuiaNumeroMalo(int hasta)
        {
            return "Escribe un número del 1 al " + hasta + ".";
        }

        public static string GuiaNoAbrio(Exception ex)
        {
            return "No he podido abrirlo (" + Causa(ex) + "). " + AbreElJuego;
        }

        public static string GuiaSinLeer(string carpeta, Exception ex)
        {
            return "No he podido mirar la carpeta " + carpeta + " (" + Causa(ex) + "). " + NoSeCambioNada;
        }

        /// <summary>En qué estado está, en una frase. El orden importa: con el juego abierto no se puede hacer nada más.</summary>
        public static string GuiaEstado(Diagnostico d, string versionDelInstalador)
        {
            if (d.JuegoAbierto) return "The Escapists 2 está abierto. Ciérralo para seguir.";
            switch (d.Accion)
            {
                case Accion.NoSePuede: return d.MotivoRechazo;
                case Accion.NadaQueHacer: return "Listo para jugar: el mod " + versionDelInstalador + " está instalado.";
            }
            if (GuiaFaltanArchivos(d)) return "El mod está instalado, pero le faltan archivos o ajustes. Quizá los quitó un antivirus.";
            if (d.ModInstalado)
                return d.VersionModInstalada == null
                    ? "Hay otra versión del mod. Este programa trae la " + versionDelInstalador + "."
                    : "Tienes el mod " + d.VersionModInstalada + ". Este programa trae la " + versionDelInstalador + ".";
            return "El mod no está instalado."
                + (d.BepInEx.Tipo == TipoBepInEx.Otro5x32 ? " Ya usas otros mods: este se añade a ellos y no toca lo tuyo." : "");
        }

        private static bool GuiaFaltanArchivos(Diagnostico d)
        {
            if (d.ModInstalado) return d.ModAlDia;
            return d.Registro != null;
        }

        public static string GuiaBotonInstalar(Diagnostico d, string versionDelInstalador)
        {
            if (GuiaFaltanArchivos(d)) return "Reparar";
            return d.ModInstalado ? "Poner la " + versionDelInstalador : "Instalar";
        }

        public static string Ayuda()
        {
            return string.Join("\r\n", new string[]
            {
                "Escapists 2 LAN - instalador " + Constantes.VersionInstalador,
                "Pone o quita el mod para jugar a The Escapists 2 por LAN o VPN.",
                "",
                "Uso:",
                "  " + Constantes.NombreExe + " comprobar   [--carpeta <ruta>]",
                "  " + Constantes.NombreExe + " instalar    [--carpeta <ruta>] [--cortafuegos | --sin-cortafuegos]",
                "  " + Constantes.NombreExe + " quitar      [--carpeta <ruta>] [--borrar-ajustes]",
                "  " + Constantes.NombreExe + " cortafuegos [--carpeta <ruta>] [--quitar]",
                "",
                "  comprobar   Solo mira: dónde está el juego, qué hay puesto y si el cortafuegos de Windows deja entrar a tus",
                "              amigos. No cambia nada.",
                "  instalar    Pone el mod (y lo que necesita). Repetirlo lo actualiza. Al final pregunta si abres el",
                "              cortafuegos de Windows (solo hace falta para CREAR partidas): --cortafuegos dice que sí sin",
                "              preguntar (Windows pide igual su permiso de administrador) y --sin-cortafuegos no lo toca.",
                "  quitar      Deja la carpeta del juego como estaba y quita la regla del cortafuegos que puso el instalador.",
                "              Se conservan tus ajustes (nombre y direcciones recientes) salvo con --borrar-ajustes.",
                "  cortafuegos Abre el cortafuegos de Windows para que tus amigos entren en las partidas que crees (pide",
                "              permiso de administrador). Con --quitar quita esa regla.",
                "",
                "Con doble clic (o con la orden «menu») sale un menú con lo mismo. «licencias» enseña las de BepInEx.",
                "Sin --carpeta busca el juego en Steam y te enseña la ruta antes de cambiar nada: hay que escribir s.",
                "Códigos de salida: 0 hecho, 1 no se ha cambiado nada, 2 falló a mitad (instalar y quitar lo deshacen)."
            });
        }

        public static string OrdenDesconocida(string orden)
        {
            return "No entiendo \"" + orden + "\". Las órdenes son: comprobar, instalar, quitar y cortafuegos.";
        }

        public static string OpcionDesconocida(string opcion)
        {
            return "No entiendo la opción \"" + opcion + "\". " + NoSeCambioNada;
        }

        public static string FaltaLaRuta
        {
            get { return "Después de --carpeta falta la ruta. " + NoSeCambioNada; }
        }

        public static string CarpetaMala(string ruta)
        {
            return "La ruta \"" + ruta + "\" no es válida. " + NoSeCambioNada;
        }

        public static string VariasCarpetas(IList<string> carpetas)
        {
            return "He encontrado The Escapists 2 en varios sitios:\r\n  " + string.Join("\r\n  ", new List<string>(carpetas).ToArray())
                + "\r\nIndica cuál con --carpeta \"<ruta>\". " + NoSeCambioNada;
        }

        public static string NoEsElJuego(string ruta)
        {
            return "La carpeta \"" + ruta + "\" no parece la de The Escapists 2 (faltan TheEscapists2.exe o TheEscapists2_Data). "
                + "Elige la carpeta donde Steam instaló el juego. " + NoSeCambioNada;
        }

        // ---- Confirmación por teclado (instalar y quitar sin --carpeta) ----

        public static string PreguntaInstalar(string ruta)
        {
            return "Voy a instalar el mod en esta carpeta de The Escapists 2:\r\n  " + ruta
                + "\r\nEscribe s y pulsa Intro para seguir (cualquier otra respuesta cancela): ";
        }

        public static string PreguntaQuitar(string ruta)
        {
            return "Voy a quitar el mod de esta carpeta de The Escapists 2:\r\n  " + ruta
                + "\r\nEscribe s y pulsa Intro para seguir (cualquier otra respuesta cancela): ";
        }

        // ---- comprobar ----

        public static string JuegoEn(string ruta)
        {
            return "Juego: " + ruta;
        }

        public static string EstadoDelJuego(bool abierto)
        {
            return abierto
                ? "The Escapists 2 está abierto. Ciérralo antes de instalar o quitar."
                : "The Escapists 2 está cerrado.";
        }

        public static string EstadoBepInEx(InfoBepInEx b)
        {
            string v = b.Version == null ? "" : " " + b.Version;
            switch (b.Tipo)
            {
                case TipoBepInEx.Ninguno: return "BepInEx (el cargador de mods): no hay.";
                case TipoBepInEx.Nuestro: return "BepInEx (el cargador de mods): la versión " + b.Version + " de 32 bits, la misma que trae este instalador.";
                case TipoBepInEx.NuestroIncompleto: return "BepInEx (el cargador de mods): el que puso este instalador, pero " + b.Detalle + ". Quizá se lo llevó un antivirus.";
                case TipoBepInEx.Otro5x32: return "BepInEx (el cargador de mods): la versión " + b.Version + " de 32 bits, que no es la de este instalador. Se usaría la tuya.";
                case TipoBepInEx.De64Bits: return "BepInEx (el cargador de mods): de 64 bits" + (b.Version == null ? "" : " (versión " + b.Version + ")") + ". No sirve con este juego, que es de 32 bits.";
                case TipoBepInEx.Version6: return "BepInEx (el cargador de mods): la versión " + b.Version + ". Este mod necesita la 5.";
                case TipoBepInEx.OtroCargador: return "BepInEx (el cargador de mods): hay algo que no reconozco (" + b.Detalle + ").";
                default: return "BepInEx (el cargador de mods): no reconozco sus archivos (" + b.Detalle + ")." + v;
            }
        }

        public static string EstadoMod(Diagnostico d, string versionDelInstalador)
        {
            if (!d.ModInstalado) return "Mod Escapists 2 LAN: no está instalado.";
            if (d.ModAlDia) return "Mod Escapists 2 LAN: instalado, versión " + d.VersionModInstalada + ", al día.";
            if (d.VersionModInstalada != null)
                return "Mod Escapists 2 LAN: instalado, versión " + d.VersionModInstalada + "; este instalador trae la " + versionDelInstalador + ".";
            return "Mod Escapists 2 LAN: instalado, de una versión que no reconozco; este instalador trae la " + versionDelInstalador + ".";
        }

        /// <summary>Qué haría «instalar» ahora mismo, en una frase.</summary>
        public static string QueHariaInstalar(Diagnostico d, string versionBepInEx, string versionMod)
        {
            switch (d.Accion)
            {
                case Accion.NoSePuede:
                    return "Si ejecutas \"instalar\": no cambiaría nada. " + d.MotivoRechazo;
                case Accion.NadaQueHacer:
                    return "Si ejecutas \"instalar\": no cambiaría nada, ya está todo.";
                case Accion.InstalarTodo:
                    if (d.BepInEx.Tipo == TipoBepInEx.NuestroIncompleto)
                        return "Si ejecutas \"instalar\": repondría lo que falta de BepInEx" + (d.HayQueTocarMod ? " y pondría el mod " + versionMod : "") + ".";
                    return "Si ejecutas \"instalar\": pondría BepInEx " + versionBepInEx + " y el mod " + versionMod + ".";
                default:
                    List<string> pasos = new List<string>();
                    if (!d.ModInstalado) pasos.Add("pondría el mod " + versionMod);
                    else if (!d.ModAlDia) pasos.Add("actualizaría el mod a la " + versionMod);
                    if (d.HayQueTocarCfg)
                        pasos.Add(d.CfgExiste ? "ajustaría 3 líneas de BepInEx.cfg (con copia de seguridad)" : "crearía BepInEx.cfg");
                    if (d.FaltaRegistro && pasos.Count == 0) pasos.Add("anotaría la instalación");
                    return "Si ejecutas \"instalar\": " + string.Join(", ", pasos.ToArray()) + ". Usaría el BepInEx que ya hay.";
            }
        }

        // ---- Rechazos de instalar (nada cambia) ----

        public static string Rechazo(InfoBepInEx b)
        {
            string borrar = "borra de la carpeta del juego winhttp.dll, doorstop_config.ini y la carpeta BepInEx (guárdalos antes si los usas en otro programa), y vuelve a probar";
            switch (b.Tipo)
            {
                case TipoBepInEx.De64Bits:
                    return "Tienes BepInEx de 64 bits" + (b.Version == null ? "" : " (versión " + b.Version + ")") + " y The Escapists 2 es de 32 bits: no funcionaría. "
                        + NoSeCambioNada + " Para seguir, " + borrar + ".";
                case TipoBepInEx.Version6:
                    return "Tienes BepInEx " + b.Version + " y este mod necesita BepInEx 5. " + NoSeCambioNada + " Para seguir, " + borrar + ".";
                case TipoBepInEx.OtroCargador:
                    return "Hay archivos de otro programa que carga mods y no sé qué hacen (" + b.Detalle + "). " + NoSeCambioNada
                        + " Si no los necesitas, " + borrar + "; si no, pide ayuda a quien te pasó este instalador.";
                default:
                    return "No reconozco los archivos de BepInEx que hay en la carpeta (" + b.Detalle + "). " + NoSeCambioNada
                        + " Si no los necesitas, " + borrar + "; si no, pide ayuda a quien te pasó este instalador.";
            }
        }

        // ---- instalar: lo que se hizo ----

        public static string BepInExPuesto(string version)
        {
            return "He puesto BepInEx " + version + " (el cargador de mods).";
        }

        public static string BepInExCompletado(int archivos)
        {
            return archivos == 1
                ? "Le faltaba 1 archivo a BepInEx (el cargador de mods): ya está otra vez."
                : "Le faltaban " + archivos + " archivos a BepInEx (el cargador de mods): ya están otra vez.";
        }

        public static string BepInExYaEstaba(string version)
        {
            return "BepInEx " + version + " ya estaba puesto.";
        }

        public static string UsaElTuyo(string version)
        {
            return "Ya tenías BepInEx " + version + "; se usa el tuyo.";
        }

        public static string CfgCreado
        {
            get { return "He creado BepInEx\\config\\BepInEx.cfg con el ajuste que necesita este juego."; }
        }

        public static string CfgAjustado(string copia)
        {
            return "He ajustado 3 líneas de BepInEx\\config\\BepInEx.cfg. Copia de seguridad: BepInEx\\config\\" + copia + ".";
        }

        public static string ModPuesto(string version)
        {
            return "He puesto el mod Escapists 2 LAN " + version + ".";
        }

        public static string ModActualizado(string de, string a)
        {
            return de == null
                ? "He actualizado el mod Escapists 2 LAN a la versión " + a + "."
                : "He actualizado el mod Escapists 2 LAN de la versión " + de + " a la " + a + ".";
        }

        public static string ModYaEstaba(string version)
        {
            return "El mod Escapists 2 LAN " + version + " ya estaba puesto.";
        }

        public static string YaEstabaTodoInstalado(string versionMod)
        {
            return "Ya estaba todo instalado (mod Escapists 2 LAN " + versionMod + "). " + NoSeCambioNada;
        }

        // ---- fallos ----

        public static string FalloYDeshecho(Exception ex)
        {
            return "No he podido terminar: " + Causa(ex) + "\r\nHe deshecho lo que había hecho: la carpeta del juego está como estaba.";
        }

        public static string NoPudeDeshacer(IList<string> errores)
        {
            return "Ojo: no he podido deshacer del todo esto: " + string.Join("; ", new List<string>(errores).ToArray())
                + ". Pide ayuda a quien te pasó este instalador antes de abrir el juego.";
        }

        public static string ErrorInesperado(Exception ex)
        {
            return "Algo ha ido mal: " + Causa(ex);
        }

        public static string Causa(Exception ex)
        {
            if (ex is UnauthorizedAccessException)
                return "Windows no me deja escribir en la carpeta del juego. Cierra Steam y los programas que la usen, o abre el instalador como administrador. (" + ex.Message + ")";
            if (ex is IOException)
                return "un archivo está en uso o no hay sitio en el disco. Cierra el juego y Steam, y vuelve a probar. (" + ex.Message + ")";
            return ex.Message;
        }

        // ---- quitar ----

        public static string NadaQueQuitar
        {
            get { return "El mod Escapists 2 LAN no está instalado aquí. " + NoSeCambioNada; }
        }

        public const string ModQuitado = "He quitado el mod Escapists 2 LAN.";

        public const string SinRegistro =
            "No encuentro el registro de la instalación (instalacion.json): he quitado solo el mod y no he tocado BepInEx.";

        public const string BepInExQuitado = "También he quitado BepInEx (lo había puesto este instalador) y sus archivos.";

        public const string BepInExSeQuedaPorOtrosMods =
            "BepInEx se queda: hay otros mods o parches en BepInEx\\plugins (o patchers).";

        public const string BepInExSeQuedaEraTuyo = "BepInEx se queda: ya lo tenías antes de instalar el mod.";

        public const string CfgRestaurado = "He devuelto BepInEx\\config\\BepInEx.cfg a como estaba (copia de seguridad restaurada).";

        public const string AjustesConservados =
            "He conservado tus ajustes (BepInEx\\config\\escapistslan.cfg: nombre y direcciones recientes). Para borrarlos también: quitar --borrar-ajustes.";

        public const string AjustesBorrados = "He borrado tus ajustes (BepInEx\\config\\escapistslan.cfg).";

        public static string ArchivosConservados(IList<string> rutas)
        {
            return "No he borrado estos archivos porque se cambiaron después de instalarlos: "
                + string.Join(", ", new List<string>(rutas).ToArray()) + ".";
        }

        // ---- cortafuegos de Windows ----
        // Para quien no sabe de redes: nada de «entrada», «TCP» ni «perfil». Las clases de red de Windows se llaman como en su
        // propio panel (redes de dominio, privadas y públicas).

        public const string PreguntaCortafuegos =
            "¿Abrir el cortafuegos de Windows para que tus amigos entren en tus partidas? Solo hace falta si vas a CREAR partidas. "
            + "Windows te pedirá permiso de administrador. [s/N] ";

        public static string PreguntaQuitarBloqueos(int n)
        {
            return (n == 1 ? "¿Quito esa regla que bloquea" : "¿Quito esas " + n + " reglas que bloquean") + " a The Escapists 2? "
                + "Si dices que no, tus amigos seguirán sin poder entrar. [s/N] ";
        }

        public static string PreguntaAbrirCortafuegos(string ruta)
        {
            return "Voy a abrir el cortafuegos de Windows para The Escapists 2 de esta carpeta:\r\n  " + ruta
                + "\r\nEscribe s y pulsa Intro para seguir (cualquier otra respuesta cancela): ";
        }

        public static string PreguntaCerrarCortafuegos(string ruta)
        {
            return "Voy a quitar la regla del cortafuegos de Windows de The Escapists 2 de esta carpeta:\r\n  " + ruta
                + "\r\nEscribe s y pulsa Intro para seguir (cualquier otra respuesta cancela): ";
        }

        /// <summary>La orden que tiene que escribir el jugador; con la carpeta si la dio él a mano.</summary>
        public static string OrdenCortafuegos(string carpetaDada, bool quitar)
        {
            if (EnGuia) return quitar ? "abre otra vez este programa y elige «" + GuiaQuitarPermiso + "»" : "elige «" + GuiaPermitirAmigos + "» en este menú";
            return Constantes.NombreExe + " cortafuegos" + (carpetaDada == null ? "" : " --carpeta \"" + carpetaDada + "\"") + (quitar ? " --quitar" : "");
        }

        public static string OrdenComprobar(string carpetaDada)
        {
            if (EnGuia) return "el estado que sale aquí debajo";
            return Constantes.NombreExe + " comprobar" + (carpetaDada == null ? "" : " --carpeta \"" + carpetaDada + "\"");
        }

        public const string AvisoPermiso =
            "Windows te va a pedir permiso de administrador para cambiar su cortafuegos: acéptalo para seguir.";

        public static string Redes(int perfiles)
        {
            List<string> r = new List<string>();
            if ((perfiles & Fw.Dominio) != 0) r.Add("de dominio");
            if ((perfiles & Fw.Privada) != 0) r.Add("privadas");
            if ((perfiles & Fw.Publica) != 0) r.Add("públicas");
            if (r.Count == 0) return "ninguna red";
            if (r.Count == 3) return "todas las redes";
            return "redes " + (r.Count == 1 ? r[0] : r[0] + " y " + r[1]);
        }

        private static string Problema(ProblemaRegla p, ReglaCortafuegos r)
        {
            switch (p)
            {
                case ProblemaRegla.Desactivada: return "está desactivada";
                case ProblemaRegla.Bloquea: return "bloquea en vez de dejar entrar";
                case ProblemaRegla.NoEsDeEntrada: return "es para lo que sale del juego, no para lo que llega";
                case ProblemaRegla.OtroTipoDeConexion: return "no vale para el tipo de conexión que usa el juego";
                case ProblemaRegla.NoTodasLasRedes: return "solo vale en " + Redes(r.Perfiles);
                case ProblemaRegla.SoloAlgunosPuertos: return "solo deja entrar por algunos puertos (" + r.PuertosLocales + ")";
                case ProblemaRegla.SoloAlgunasDirecciones: return "solo deja entrar desde algunas direcciones (" + r.DireccionesRemotas + ")";
                case ProblemaRegla.SoloAlgunosPuertosRemotos: return "solo deja entrar desde algunos puertos del otro equipo (" + r.PuertosRemotos + ")";
                case ProblemaRegla.SoloAlgunasDireccionesLocales: return "solo vale para algunas direcciones de este PC (" + r.DireccionesLocales + ")";
                case ProblemaRegla.SoloAlgunasInterfaces:
                    return "solo vale en algunos adaptadores de red (" + (string.IsNullOrEmpty(r.Interfaces) ? r.TiposDeInterfaz : r.Interfaces) + ")";
                case ProblemaRegla.SoloUnServicio: return "solo vale para un servicio de Windows (" + r.Servicio + ")";
                case ProblemaRegla.SoloConexionSegura: return "solo deja entrar conexiones «seguras» (cifradas con IPsec)";
                default: return "solo vale para una aplicación de la Tienda de Windows";
            }
        }

        private static string Nombres(IList<ReglaCortafuegos> reglas)
        {
            List<string> n = new List<string>();
            foreach (ReglaCortafuegos r in reglas)
            {
                string s = "«" + r.Nombre + "»";
                if (!n.Contains(s)) n.Add(s);
            }
            return string.Join(", ", n.ToArray());
        }

        private static int UnionDePerfiles(IList<ReglaCortafuegos> reglas)
        {
            int p = 0;
            foreach (ReglaCortafuegos r in reglas) p |= r.Perfiles;
            return p;
        }

        /// <summary>Las líneas de «comprobar» sobre el cortafuegos.</summary>
        public static List<string> LineasCortafuegos(EstadoCortafuegos e, string carpetaDada)
        {
            List<string> l = new List<string>();
            if (e.Error != null)
            {
                l.Add("Cortafuegos de Windows: no he podido mirarlo (" + e.Error + ").");
                return l;
            }
            string orden = "«" + OrdenCortafuegos(carpetaDada, false) + "»";
            if (e.NuestraBien != null && e.Bloqueos.Count > 0)
                l.Add("Cortafuegos de Windows: la regla «" + Constantes.NombreReglaCortafuegos + "» está bien, pero hay reglas que la bloquean (mira abajo).");
            else if (e.NuestraBien != null)
                l.Add("Cortafuegos de Windows: abierto para tus partidas (regla «" + Constantes.NombreReglaCortafuegos + "»).");
            else if (e.AbiertoPorOtras)
                l.Add("Cortafuegos de Windows: ya deja pasar al juego por " + (e.OtrasQuePermiten.Count == 1 ? "otra regla" : "otras reglas")
                    + " que no puso este instalador (" + Nombres(e.OtrasQuePermiten) + ", en " + Redes(UnionDePerfiles(e.OtrasQuePermiten))
                    + "): no hace falta la de este instalador.");
            else if (e.Nuestras.Count > 0)
            {
                List<string> p = new List<string>();
                foreach (ProblemaRegla x in EstadoCortafuegos.Problemas(e.Nuestras[0])) p.Add(Problema(x, e.Nuestras[0]));
                l.Add("Cortafuegos de Windows: la regla «" + Constantes.NombreReglaCortafuegos + "» está, pero " + string.Join(", ", p.ToArray())
                    + ". Para arreglarla: " + orden + ".");
            }
            else if (e.NuestrasDeOtroPrograma.Count > 0)
                l.Add("Cortafuegos de Windows: sin abrir para esta carpeta (la regla «" + Constantes.NombreReglaCortafuegos + "» que hay es para otra: "
                    + e.NuestrasDeOtroPrograma[0].Programa + "). Si vas a crear partidas: " + orden + ".");
            else if (e.Bloqueos.Count > 0)
                // Con un bloqueo, lo que importa es el bloqueo: ni «ya dejan entrar» ni «no hace falta» (L2).
                l.Add("Cortafuegos de Windows: Windows está bloqueando el juego (mira abajo).");
            else if (e.OtrasQuePermiten.Count > 0)
                l.Add("Cortafuegos de Windows: la regla de este instalador no está. Si vas a crear partidas y tus amigos no entran: " + orden + ".");
            else
                l.Add("Cortafuegos de Windows: sin abrir para tus partidas. Solo hace falta si vas a crear partidas: " + orden + ".");
            if (e.NuestraBien == null && e.OtrasQuePermiten.Count > 0 && !e.AbiertoPorOtras && e.Bloqueos.Count == 0) l.Add("  " + OtrasPermiten(e));
            if (e.Bloqueos.Count > 0) l.Add(HayBloqueos(e, orden));
            if (e.BloqueosAcotados.Count > 0) l.Add("  " + BloqueosAcotados(e));
            return l;
        }

        /// <summary>Reglas que bloquean al juego solo en parte (a un puerto, una dirección, un adaptador…): no son las del aviso de
        /// Windows, el instalador no las toca y no afirma de dónde salen (L6).</summary>
        public static string BloqueosAcotados(EstadoCortafuegos e)
        {
            int n = e.BloqueosAcotados.Count;
            return (n == 1 ? "Hay 1 regla que bloquea" : "Hay " + n + " reglas que bloquean") + " a The Escapists 2 solo en parte (" + Nombres(e.BloqueosAcotados)
                + ": a un puerto, una dirección o un adaptador concretos): no las toco; si tus amigos no entran, míralas en wf.msc («Reglas de entrada»).";
        }

        public const string RutaNoAdmitida =
            "La ruta del juego tiene caracteres que el paso de administrador no acepta por seguridad (por ejemplo «%»), así que no te pido el permiso. "
            + "Si hace falta, crea la regla a mano: Win+R, wf.msc, «Reglas de entrada», «Nueva regla…», «Programa», TheEscapists2.exe, «Permitir la conexión».";

        /// <summary>Hay reglas de otros que ya dejan entrar al juego (en el PC del dueño hay una «The Escapists 2» en las tres redes,
        /// seguramente de Steam).</summary>
        public static string OtrasPermiten(EstadoCortafuegos e)
        {
            return "Otras reglas que no puso este instalador ya dejan entrar a The Escapists 2 (" + Nombres(e.OtrasQuePermiten) + ", en "
                + Redes(UnionDePerfiles(e.OtrasQuePermiten)) + "): si con ellas tus amigos entran, no hace falta más.";
        }

        /// <summary>Hay reglas que bloquean el juego. Con <paramref name="orden"/>, dice además qué orden las quita.</summary>
        public static string HayBloqueos(EstadoCortafuegos e, string orden)
        {
            int n = e.Bloqueos.Count;
            return "Ojo: Windows tiene " + (n == 1 ? "1 regla que bloquea" : n + " reglas que bloquean") + " a The Escapists 2 en "
                + Redes(UnionDePerfiles(e.Bloqueos)) + " (" + Nombres(e.Bloqueos) + "). Se crean al pulsar «Cancelar» en el aviso de Windows y ganan "
                + "a cualquier permiso: mientras estén, tus amigos no podrán entrar en tus partidas."
                + (orden == null ? "" : " " + orden + " puede quitarlas (te pregunta antes).");
        }

        public const string CortafuegosYaAbierto = "El cortafuegos de Windows ya deja entrar a tus amigos en tus partidas.";

        /// <summary>Otras reglas ya dejan pasar al juego (en privadas y públicas, sin bloqueos): no hace falta la nuestra.</summary>
        public static string YaPasaPorOtra(EstadoCortafuegos e)
        {
            return "El cortafuegos de Windows ya deja pasar al juego por " + (e.OtrasQuePermiten.Count == 1 ? "otra regla que ya había (" : "otras reglas que ya había (")
                + Nombres(e.OtrasQuePermiten) + ", en " + Redes(UnionDePerfiles(e.OtrasQuePermiten)) + "): no hace falta abrirlo.";
        }

        public static string CortafuegosNoTocado(string carpetaDada)
        {
            return "No he tocado el cortafuegos de Windows. Si creas partidas y tus amigos no pueden entrar: " + OrdenCortafuegos(carpetaDada, false);
        }

        public static string CortafuegosIlegible(string error)
        {
            return "No he podido mirar el cortafuegos de Windows (" + error + "); no lo he tocado.";
        }

        public const string CortafuegosAbierto =
            "He abierto el cortafuegos de Windows para The Escapists 2: tus amigos ya pueden entrar en las partidas que crees.";

        public const string ReglaPuestaPeroBloqueada =
            "He puesto la regla del cortafuegos de Windows para The Escapists 2, pero hay reglas que la bloquean (mira abajo).";

        public static string BloqueosQuitados(int n)
        {
            return n == 1 ? "He quitado 1 regla de Windows que bloqueaba a The Escapists 2." : "He quitado " + n + " reglas de Windows que bloqueaban a The Escapists 2.";
        }

        public static string SiguenBloqueos(EstadoCortafuegos e, string carpetaDada)
        {
            return HayBloqueos(e, "«" + OrdenCortafuegos(carpetaDada, false) + "»");
        }

        public static string PermisoRechazado(bool elModSiEsta, string carpetaDada)
        {
            return "No has dado permiso de administrador: el cortafuegos de Windows sigue como estaba." + (elModSiEsta ? " El mod sí está instalado." : "")
                + " Si creas partidas y tus amigos no pueden entrar: " + OrdenCortafuegos(carpetaDada, false);
        }

        public const string PermisoRechazadoAlQuitar =
            "No has dado permiso de administrador: la regla del cortafuegos de Windows sigue puesta. No he cambiado nada.";

        /// <summary>El paso dijo «hecho» y, al volver a leer (que sí se pudo), no está como debía.</summary>
        public static string NoQuedoAbierto(EstadoCortafuegos despues)
        {
            return "Windows dice que lo ha hecho, pero al volver a mirar la regla no está bien. Prueba otra vez o pide ayuda.";
        }

        /// <summary>No se pudo volver a leer el cortafuegos después del paso de administrador: no se sabe cómo quedó (L5).</summary>
        public static string SinComprobarComoQuedo(string error, string carpetaDada)
        {
            return "El paso de administrador ha terminado, pero no he podido comprobar cómo ha quedado (no he podido leer el cortafuegos: " + error
                + "). Míralo con: " + OrdenComprobar(carpetaDada);
        }

        /// <summary>Se hizo algo (lo dicen las líneas de antes, comprobado al volver a leer) pero el paso acabó con error.</summary>
        public static string HechoConError(int codigo, string carpetaDada)
        {
            return "Pero el paso de administrador acabó con un error (" + CausaDelPaso(codigo) + "): puede que no haya terminado todo. Míralo con: "
                + OrdenComprobar(carpetaDada);
        }

        /// <summary>Se quitaron bloqueos, pero sin una regla que deje pasar el juego sigue sin poder recibir a nadie.</summary>
        public static string SigueSinAbrir(string carpetaDada)
        {
            return "Aun así, el cortafuegos de Windows sigue sin dejar pasar al juego: falta una regla que lo permita. Si vas a crear partidas: "
                + OrdenCortafuegos(carpetaDada, false);
        }

        /// <summary>El paso de administrador acabó con un código que no es «hecho» y no cambió nada.</summary>
        public static string FalloCortafuegos(int codigo)
        {
            return "No he podido cambiar el cortafuegos de Windows: " + CausaDelPaso(codigo) + ".";
        }

        private static string CausaDelPaso(int codigo)
        {
            if (codigo == OrdenElevada.MalosArgumentos) return "el paso de administrador no ha entendido la orden (código 10)";
            if (codigo == OrdenElevada.RutaNoValida)
                return "el paso de administrador no ha reconocido la carpeta del juego (código 11; pasa si el juego está en una unidad de red o hecha con SUBST, que el administrador no ve)";
            if (codigo == OrdenElevada.SinAdministrador) return "el paso de administrador no tenía permiso de administrador (código 12)";
            if (codigo < 0) return "Windows ha contestado con el error 0x" + codigo.ToString("X8");
            return "el paso de administrador ha fallado (código " + codigo + ")";
        }

        public static string FalloAlPedirPermiso(Exception ex)
        {
            return "No he podido pedir el permiso de administrador: " + ex.Message;
        }

        public static string NoPudeApuntar(Exception ex, bool reglaPuesta, string carpetaDada)
        {
            return "Ojo: no he podido apuntarlo en instalacion.json (" + Causa(ex) + ")."
                + (reglaPuesta ? " Al quitar el mod no sabré que la regla es mía; para quitarla: " + OrdenCortafuegos(carpetaDada, true) : "");
        }

        public static string PasoElevadoSinTerminar(string carpetaDada)
        {
            return "El paso de administrador no ha terminado en 2 minutos y puede que aún esté cambiando el cortafuegos. Espera un poco y mira cómo quedó: "
                + OrdenComprobar(carpetaDada);
        }

        public static string ReglaQuitadaConError(int codigo)
        {
            return "Al volver a mirar ya no veo la regla con su nombre, pero el paso de administrador acabó con un error (" + CausaDelPaso(codigo)
                + "): si en wf.msc («Reglas de entrada») ves una llamada «Escapists 2 LAN (quitando …)», bórrala a mano.";
        }

        public const string CortafuegosNoDisponible = "Este instalador no puede tocar el cortafuegos aquí. No he cambiado nada.";

        public const string ModNoInstaladoParaCortafuegos =
            "El mod Escapists 2 LAN no está instalado en esta carpeta. Instálalo primero (orden instalar): al final te ofrece abrir el cortafuegos. No he cambiado nada.";

        public const string NoHayReglaQueQuitar =
            "No hay ninguna regla del cortafuegos de este instalador para esta carpeta. No he cambiado nada.";

        public const string ReglaQuitada = "He quitado la regla del cortafuegos de Windows que puso este instalador.";

        public static string ReglaSigue(bool porPermiso, string carpetaDada)
        {
            return (porPermiso
                    ? "La regla del cortafuegos de Windows «" + Constantes.NombreReglaCortafuegos + "» sigue puesta porque no has dado permiso de administrador."
                    : "La regla del cortafuegos de Windows «" + Constantes.NombreReglaCortafuegos + "» sigue puesta.")
                + " Para quitarla: " + OrdenCortafuegos(carpetaDada, true) + ", o a mano: Win+R, wf.msc, «Reglas de entrada», clic derecho en la regla y «Eliminar».";
        }

        /// <summary>Queda una regla con nuestro nombre que esta instalación no tiene apuntada: no se toca y no se afirma quién la
        /// puso (puede ser de una desinstalación anterior en la que se dijo que no al permiso: L7).</summary>
        public static string ReglaConNuestroNombreSinApuntar(string carpetaDada)
        {
            return "Queda una regla del cortafuegos de Windows con el nombre de este instalador («" + Constantes.NombreReglaCortafuegos
                + "»), pero no la tengo apuntada, así que no la he tocado. Para quitarla: " + OrdenCortafuegos(carpetaDada, true);
        }

        public static string BloqueosNoSeRecrean(IList<string> quitados)
        {
            int n = quitados.Count;
            return "Al instalar quité " + (n == 1 ? "1 regla de Windows que bloqueaba" : n + " reglas de Windows que bloqueaban")
                + " a The Escapists 2; no las vuelvo a poner.";
        }

        public static string OpcionesIncompatibles(string a, string b)
        {
            return "Las opciones " + a + " y " + b + " no van juntas: elige una. " + NoSeCambioNada;
        }
    }
}
