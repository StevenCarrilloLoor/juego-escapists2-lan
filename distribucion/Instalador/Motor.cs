// La lógica del instalador, sin consola ni ventana: la consola (Consola.cs) y la ventana futura llaman a estas tres órdenes.
// Cada orden decide leyendo y no cambia nada hasta haber decidido; lo que escribe o borra pasa por el Diario, que sabe
// deshacerlo si algo falla a mitad.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EscapistsLAN.Instalador
{
    public sealed class Motor
    {
        private readonly Entorno entorno;

        public Motor(Entorno entorno)
        {
            this.entorno = entorno;
        }

        // ------------------------------------------------------------------------------------------------
        // Leer y decidir (no escribe nada)
        // ------------------------------------------------------------------------------------------------

        public Diagnostico Analizar(string carpeta)
        {
            IPaquete paquete = entorno.Paquete;
            Diagnostico d = new Diagnostico();
            d.Carpeta = carpeta;
            d.EsElJuego = BuscadorJuego.EsCarpetaDelJuego(carpeta);
            if (!d.EsElJuego)
            {
                d.Accion = Accion.NoSePuede;
                return d;
            }
            d.JuegoAbierto = entorno.Procesos.JuegoAbiertoEn(carpeta);
            d.BepInEx = InspectorBepInEx.Inspeccionar(carpeta, paquete);
            d.Registro = RegistroInstalacion.Cargar(carpeta);
            if (d.BepInEx.Tipo != TipoBepInEx.Nuestro && d.BepInEx.Tipo != TipoBepInEx.Ninguno)
                d.BepInEx = InspectorBepInEx.NuestroAMedias(carpeta, d.Registro) ?? d.BepInEx;

            string mod = Path.Combine(carpeta, Constantes.RutaMod);
            d.ModInstalado = File.Exists(mod);
            if (d.ModInstalado)
            {
                string huella = Huella.DeArchivo(mod);
                d.ModAlDia = huella == paquete.Mod.Sha256;
                if (d.ModAlDia) d.VersionModInstalada = paquete.VersionMod;
                else if (d.Registro != null)
                {
                    EntradaRegistro e = d.Registro.Buscar(Constantes.RutaMod);
                    if (e != null && e.Sha256 == huella && d.Registro.ModVersion.Length > 0) d.VersionModInstalada = d.Registro.ModVersion;
                }
            }

            string cfg = Path.Combine(carpeta, Constantes.RutaCfg);
            d.CfgExiste = File.Exists(cfg);
            if (d.CfgExiste)
            {
                bool bom;
                d.CfgTieneEntrada = ConfigBepInEx.TieneEntrada(ConfigBepInEx.Decodificar(File.ReadAllBytes(cfg), out bom));
            }
            d.HayQueTocarCfg = !d.CfgExiste || !d.CfgTieneEntrada;
            d.HayQueTocarMod = !d.ModInstalado || !d.ModAlDia;
            d.FaltaRegistro = d.Registro == null;

            switch (d.BepInEx.Tipo)
            {
                case TipoBepInEx.Ninguno:
                case TipoBepInEx.NuestroIncompleto:
                    d.Accion = Accion.InstalarTodo;
                    break;
                case TipoBepInEx.Nuestro:
                case TipoBepInEx.Otro5x32:
                    d.Accion = (d.HayQueTocarCfg || d.HayQueTocarMod || d.FaltaRegistro) ? Accion.PonerMod : Accion.NadaQueHacer;
                    break;
                default:
                    d.Accion = Accion.NoSePuede;
                    d.MotivoRechazo = Textos.Rechazo(d.BepInEx);
                    break;
            }
            return d;
        }

        /// <summary>Solo lee: dónde está el juego, si está abierto, qué BepInEx y qué mod hay y qué haría «instalar».</summary>
        public Resultado Comprobar(string carpeta)
        {
            Resultado r = new Resultado();
            Diagnostico d = Analizar(carpeta);
            if (!d.EsElJuego)
            {
                r.Codigo = 1;
                r.Di(Textos.NoEsElJuego(carpeta));
                return r;
            }
            IPaquete p = entorno.Paquete;
            r.Di(Textos.JuegoEn(carpeta));
            r.Di(Textos.EstadoDelJuego(d.JuegoAbierto));
            r.Di(Textos.EstadoBepInEx(d.BepInEx));
            r.Di(Textos.EstadoMod(d, p.VersionMod));
            r.Di(Textos.QueHariaInstalar(d, p.VersionBepInEx, p.VersionMod));
            r.Codigo = 0;
            return r;
        }

        // ------------------------------------------------------------------------------------------------
        // instalar
        // ------------------------------------------------------------------------------------------------

        public Resultado Instalar(string carpeta)
        {
            Resultado r = new Resultado();
            Diagnostico d = Analizar(carpeta);
            if (!d.EsElJuego)
            {
                r.Codigo = 1;
                r.Di(Textos.NoEsElJuego(carpeta));
                return r;
            }
            if (d.JuegoAbierto)
            {
                r.Codigo = 1;
                r.Di(Textos.CierraElJuego);
                return r;
            }
            if (d.Accion == Accion.NoSePuede)
            {
                r.Codigo = 1;
                r.Di(d.MotivoRechazo);
                return r;
            }
            if (d.Accion == Accion.NadaQueHacer)
            {
                r.Codigo = 0;
                r.Di(Textos.YaEstabaTodoInstalado(entorno.Paquete.VersionMod));
                return r;
            }

            Diario diario = new Diario(carpeta);
            try
            {
                List<string> hecho = EjecutarInstalacion(d, diario);
                r.Codigo = 0;
                r.Di(Textos.Listo);
                foreach (string linea in hecho) r.Di(linea);
                r.Di(Textos.AbreElJuego);
            }
            catch (Exception ex)
            {
                diario.Revertir();
                r = new Resultado();
                r.Codigo = 2;
                r.Di(Textos.FalloYDeshecho(ex));
                if (diario.ErroresAlDeshacer.Count > 0) r.Di(Textos.NoPudeDeshacer(diario.ErroresAlDeshacer));
            }
            return r;
        }

        private List<string> EjecutarInstalacion(Diagnostico d, Diario diario)
        {
            string carpeta = d.Carpeta;
            IPaquete p = entorno.Paquete;
            List<string> hecho = new List<string>();
            RegistroInstalacion reg = d.Registro ?? new RegistroInstalacion();

            // 1. BepInEx
            if (d.BepInEx.Tipo == TipoBepInEx.Ninguno)
            {
                foreach (ArchivoPaquete f in p.ArchivosBepInEx)
                {
                    diario.Escribir(Path.Combine(carpeta, f.Ruta), f.Bytes, null);
                    reg.Poner(f.Ruta, f.Sha256, Constantes.RolBepInEx);
                }
                reg.BepInExNuestro = true;
                reg.BepInExVersion = p.VersionBepInEx;
                hecho.Add(Textos.BepInExPuesto(p.VersionBepInEx));
            }
            else if (d.BepInEx.Tipo == TipoBepInEx.NuestroIncompleto)
            {
                int repuestos = 0;
                foreach (ArchivoPaquete f in p.ArchivosBepInEx)
                {
                    string ruta = Path.Combine(carpeta, f.Ruta);
                    if (!File.Exists(ruta) || Huella.DeArchivo(ruta) != f.Sha256)
                    {
                        diario.Escribir(ruta, f.Bytes, null);
                        repuestos++;
                    }
                    reg.Poner(f.Ruta, f.Sha256, Constantes.RolBepInEx);
                }
                reg.BepInExVersion = p.VersionBepInEx;
                hecho.Add(Textos.BepInExCompletado(repuestos));
            }
            else if (d.BepInEx.Tipo == TipoBepInEx.Nuestro)
            {
                // Sigue siendo nuestro solo si un registro anterior dice que lo pusimos nosotros.
                reg.BepInExNuestro = d.Registro != null && d.Registro.BepInExNuestro;
                reg.BepInExVersion = p.VersionBepInEx;
                hecho.Add(Textos.BepInExYaEstaba(p.VersionBepInEx));
            }
            else
            {
                reg.BepInExNuestro = false;
                reg.BepInExVersion = d.BepInEx.Version ?? "";
                reg.QuitarRol(Constantes.RolBepInEx);
                hecho.Add(Textos.UsaElTuyo(d.BepInEx.Version));
            }

            // 2. El punto de entrada en BepInEx.cfg
            string cfg = Path.Combine(carpeta, Constantes.RutaCfg);
            if (!File.Exists(cfg))
            {
                byte[] bytes = ConfigBepInEx.Codificar(ConfigBepInEx.TextoNuestro(), false);
                diario.Escribir(cfg, bytes, null);
                reg.Poner(Constantes.RutaCfg, Huella.Sha256(bytes), Constantes.RolCfg);
                hecho.Add(Textos.CfgCreado);
            }
            else
            {
                byte[] original = File.ReadAllBytes(cfg);
                bool bom;
                string texto = ConfigBepInEx.Decodificar(original, out bom);
                if (!ConfigBepInEx.TieneEntrada(texto))
                {
                    string copia = NombreDeCopia(carpeta);
                    diario.Escribir(copia, original, File.GetLastWriteTimeUtc(cfg));
                    diario.Escribir(cfg, ConfigBepInEx.Codificar(ConfigBepInEx.Asegurar(texto), bom), null);
                    reg.CopiasCfg.Add(Relativa(carpeta, copia));
                    hecho.Add(Textos.CfgAjustado(Path.GetFileName(copia)));
                }
            }

            // 3. El mod
            string mod = Path.Combine(carpeta, Constantes.RutaMod);
            if (!d.ModInstalado)
            {
                diario.Escribir(mod, p.Mod.Bytes, null);
                hecho.Add(Textos.ModPuesto(p.VersionMod));
            }
            else if (!d.ModAlDia)
            {
                diario.Escribir(mod, p.Mod.Bytes, null);
                hecho.Add(Textos.ModActualizado(d.VersionModInstalada, p.VersionMod));
            }
            else
            {
                hecho.Add(Textos.ModYaEstaba(p.VersionMod));
            }
            reg.Poner(Constantes.RutaMod, p.Mod.Sha256, Constantes.RolMod);

            // 4. El registro de lo instalado (lo último: si falla, se deshace todo lo anterior)
            diario.AsegurarDirectorio(Path.Combine(carpeta, Constantes.CarpetaMod));
            foreach (string creada in diario.DirectoriosCreados) reg.AnadirCarpeta(Relativa(carpeta, creada));
            reg.Instalador = Constantes.VersionInstalador;
            reg.ModVersion = p.VersionMod;
            reg.FechaUtc = entorno.Ahora().ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
            diario.Escribir(Path.Combine(carpeta, Constantes.RutaRegistro), new UTF8Encoding(false).GetBytes(reg.ATexto()), null);
            return hecho;
        }

        private string NombreDeCopia(string carpeta)
        {
            string baseNombre = Path.Combine(carpeta, Path.GetDirectoryName(Constantes.RutaCfg), Constantes.PrefijoCopiaCfg + entorno.Ahora().ToString("yyyyMMdd-HHmmss"));
            string nombre = baseNombre;
            int n = 2;
            while (File.Exists(nombre)) nombre = baseNombre + "-" + (n++);
            return nombre;
        }

        // ------------------------------------------------------------------------------------------------
        // quitar
        // ------------------------------------------------------------------------------------------------

        public Resultado Quitar(string carpeta, bool borrarAjustes)
        {
            Resultado r = new Resultado();
            Diagnostico d = Analizar(carpeta);
            if (!d.EsElJuego)
            {
                r.Codigo = 1;
                r.Di(Textos.NoEsElJuego(carpeta));
                return r;
            }
            if (d.JuegoAbierto)
            {
                r.Codigo = 1;
                r.Di(Textos.CierraElJuego);
                return r;
            }
            bool hayAjustes = File.Exists(Path.Combine(carpeta, Constantes.RutaAjustes));
            if (d.Registro == null && !d.ModInstalado && !(borrarAjustes && hayAjustes))
            {
                r.Codigo = 0;
                r.Di(Textos.NadaQueQuitar);
                if (hayAjustes) r.Di(Textos.AjustesConservados);
                return r;
            }

            Diario diario = new Diario(carpeta);
            try
            {
                List<string> hecho = EjecutarQuitar(d, diario, borrarAjustes);
                r.Codigo = 0;
                r.Di(Textos.Listo);
                foreach (string linea in hecho) r.Di(linea);
            }
            catch (Exception ex)
            {
                diario.Revertir();
                r = new Resultado();
                r.Codigo = 2;
                r.Di(Textos.FalloYDeshecho(ex));
                if (diario.ErroresAlDeshacer.Count > 0) r.Di(Textos.NoPudeDeshacer(diario.ErroresAlDeshacer));
            }
            return r;
        }

        private List<string> EjecutarQuitar(Diagnostico d, Diario diario, bool borrarAjustes)
        {
            string carpeta = d.Carpeta;
            RegistroInstalacion reg = d.Registro;
            List<string> hecho = new List<string>();
            List<string> conservados = new List<string>();
            string mod = Path.Combine(carpeta, Constantes.RutaMod);

            // 1. El mod y el registro
            if (reg != null)
            {
                foreach (EntradaRegistro e in reg.Archivos)
                    if (e.Rol == Constantes.RolMod) BorrarSiNoCambio(carpeta, e, diario, conservados);
            }
            else if (d.ModInstalado)
            {
                diario.Borrar(mod);
                hecho.Add(Textos.SinRegistro);
            }
            diario.Borrar(Path.Combine(carpeta, Constantes.RutaRegistro));
            diario.BorrarDirectorioVacio(Path.Combine(carpeta, Constantes.CarpetaMod));
            if (d.ModInstalado && !File.Exists(mod)) hecho.Insert(0, Textos.ModQuitado);

            // 2. Si cambiamos un BepInEx.cfg ajeno, su copia de seguridad vuelve a su sitio
            string cfg = Path.Combine(carpeta, Constantes.RutaCfg);
            bool cfgRestaurado = false;
            if (reg != null && reg.CopiasCfg.Count > 0)
            {
                string primera = Path.Combine(carpeta, reg.CopiasCfg[0]);
                if (File.Exists(primera))
                {
                    diario.Escribir(cfg, File.ReadAllBytes(primera), File.GetLastWriteTimeUtc(primera));
                    cfgRestaurado = true;
                    hecho.Add(Textos.CfgRestaurado);
                }
                foreach (string c in reg.CopiasCfg) diario.Borrar(Path.Combine(carpeta, c));
            }

            // 3. BepInEx: se quita solo si lo pusimos nosotros y no lo usa nadie más
            if (reg != null)
            {
                bool otros = HayOtrosMods(carpeta);
                bool quitarBepInEx = reg.BepInExNuestro && !otros;

                // El BepInEx.cfg que creó el instalador (en una carpeta sin cfg) se va con el mod si BepInEx no se queda para otros.
                if (!cfgRestaurado && (quitarBepInEx || !reg.BepInExNuestro))
                {
                    foreach (EntradaRegistro e in reg.Archivos)
                        if (e.Rol == Constantes.RolCfg) BorrarCfgSiEsNuestro(carpeta, e, diario, conservados);
                }

                if (quitarBepInEx)
                {
                    foreach (EntradaRegistro e in reg.Archivos)
                        if (e.Rol == Constantes.RolBepInEx) BorrarSiNoCambio(carpeta, e, diario, conservados);
                    // Lo que genera BepInEx al arrancar.
                    diario.Borrar(Path.Combine(carpeta, Constantes.RutaLog));
                    BorrarArbol(Path.Combine(carpeta, Constantes.CarpetaCache), diario);
                    hecho.Add(Textos.BepInExQuitado);
                }
                else if (reg.BepInExNuestro) hecho.Add(Textos.BepInExSeQuedaPorOtrosMods);
                else hecho.Add(Textos.BepInExSeQuedaEraTuyo);
            }

            // 4. Ajustes del jugador
            string ajustes = Path.Combine(carpeta, Constantes.RutaAjustes);
            if (File.Exists(ajustes))
            {
                if (borrarAjustes)
                {
                    diario.Borrar(ajustes);
                    hecho.Add(Textos.AjustesBorrados);
                }
                else hecho.Add(Textos.AjustesConservados);
            }

            // 5. Carpetas que quedan vacías
            if (reg != null && reg.BepInExNuestro && !HayOtrosMods(carpeta))
                BorrarVacias(Path.Combine(carpeta, Constantes.CarpetaBepInEx), diario);
            if (reg != null)
            {
                List<string> carpetas = new List<string>(reg.Carpetas);
                carpetas.Sort(delegate(string a, string b) { return b.Length.CompareTo(a.Length); });
                foreach (string c in carpetas) diario.BorrarDirectorioVacio(Path.Combine(carpeta, c));
            }

            if (conservados.Count > 0) hecho.Add(Textos.ArchivosConservados(conservados));
            return hecho;
        }

        /// <summary>Borra el archivo del registro solo si su huella sigue siendo la anotada; si no, lo conserva y lo dice.</summary>
        private static void BorrarSiNoCambio(string carpeta, EntradaRegistro e, Diario diario, List<string> conservados)
        {
            string ruta = Path.Combine(carpeta, e.Ruta);
            if (!File.Exists(ruta)) return;
            if (Huella.DeArchivo(ruta) == e.Sha256) diario.Borrar(ruta);
            else conservados.Add(e.Ruta);
        }

        /// <summary>BepInEx añade comentarios y valores por defecto a su .cfg cuando arranca, así que la huella no sirve: vale que
        /// siga con las claves que escribimos nosotros y con el mismo valor.</summary>
        private static void BorrarCfgSiEsNuestro(string carpeta, EntradaRegistro e, Diario diario, List<string> conservados)
        {
            string ruta = Path.Combine(carpeta, e.Ruta);
            if (!File.Exists(ruta)) return;
            bool bom;
            string texto = ConfigBepInEx.Decodificar(File.ReadAllBytes(ruta), out bom);
            if (Huella.DeArchivo(ruta) == e.Sha256 || ConfigBepInEx.ConservaNuestrosValores(texto)) diario.Borrar(ruta);
            else conservados.Add(e.Ruta);
        }

        /// <summary>Hay mods o parches de otros en BepInEx: cualquier cosa en plugins aparte de la carpeta del mod, o archivos en patchers o monomod.</summary>
        private static bool HayOtrosMods(string carpeta)
        {
            string plugins = Path.Combine(carpeta, Constantes.CarpetaPlugins);
            if (Directory.Exists(plugins))
            {
                foreach (string entrada in Directory.GetFileSystemEntries(plugins))
                    if (!string.Equals(Path.GetFileName(entrada), Constantes.NombreCarpetaMod, StringComparison.OrdinalIgnoreCase)) return true;
            }
            foreach (string nombre in new string[] { "patchers", "monomod" })
            {
                string dir = Path.Combine(carpeta, Constantes.CarpetaBepInEx, nombre);
                if (Directory.Exists(dir) && Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length > 0) return true;
            }
            return false;
        }

        private static void BorrarArbol(string dir, Diario diario)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) diario.Borrar(f);
            BorrarVacias(dir, diario);
        }

        /// <summary>Borra las carpetas vacías de dentro afuera, incluida la propia si queda vacía.</summary>
        private static void BorrarVacias(string dir, Diario diario)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string sub in Directory.GetDirectories(dir)) BorrarVacias(sub, diario);
            diario.BorrarDirectorioVacio(dir);
        }

        private static string Relativa(string carpeta, string ruta)
        {
            string c = Path.GetFullPath(carpeta).TrimEnd('\\') + "\\";
            string r = Path.GetFullPath(ruta);
            return r.StartsWith(c, StringComparison.OrdinalIgnoreCase) ? r.Substring(c.Length) : r;
        }
    }
}
