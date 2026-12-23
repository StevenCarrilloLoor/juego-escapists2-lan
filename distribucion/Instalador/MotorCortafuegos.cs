// La opción del cortafuegos, sin consola: leer cómo está, abrirlo (poner nuestra regla y, si se pide aparte, quitar las que
// bloquean) y cerrarlo. Lo que necesita administrador lo hace OrdenElevada en un segundo proceso de este mismo exe, lanzado
// con el aviso de Windows; este proceso nunca se eleva.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace EscapistsLAN.Instalador
{
    public sealed class MotorCortafuegos
    {
        private readonly Entorno entorno;

        public MotorCortafuegos(Entorno entorno)
        {
            this.entorno = entorno;
        }

        /// <summary>Este entorno sabe tocar el cortafuegos (en el programa de verdad, siempre).</summary>
        public bool Disponible
        {
            get { return entorno.Cortafuegos != null && entorno.Elevador != null; }
        }

        /// <summary>La ruta completa del exe del juego de esa carpeta (también si la carpeta es la raíz de una unidad).</summary>
        public static string ExeDe(string carpeta)
        {
            return Path.GetFullPath(Path.Combine(carpeta.TrimEnd('\\') + "\\", Constantes.ExeJuego));
        }

        /// <summary>Solo lee. Si no se puede leer, el estado lleva Error.</summary>
        public EstadoCortafuegos Analizar(string carpeta)
        {
            string exe = ExeDe(carpeta);
            try
            {
                return EstadoCortafuegos.Analizar(exe, entorno.Cortafuegos.ReglasDe(exe));
            }
            catch (Exception ex)
            {
                EstadoCortafuegos e = new EstadoCortafuegos();
                e.Exe = exe;
                e.Error = ex.Message;
                return e;
            }
        }

        /// <summary>Pone nuestra regla y/o quita las que bloquean, en un solo paso de administrador. Código: 0 hecho, 1 la persona
        /// no dio permiso (nada cambió), 2 falló (las líneas dicen cómo quedó). <paramref name="carpetaDada"/> es la ruta que
        /// escribió el jugador con --carpeta (null si se buscó en Steam), para decirle la orden exacta.</summary>
        public Resultado Abrir(string carpeta, bool ponerRegla, bool quitarBloqueos, bool elModSiEsta, string carpetaDada)
        {
            Resultado r = new Resultado();
            EstadoCortafuegos antes = Analizar(carpeta);
            if (antes.Error != null)
            {
                r.Codigo = 2;
                r.Di(Textos.CortafuegosIlegible(antes.Error));
                return r;
            }
            // La misma validación que hará el paso elevado: si no la pasa, no se le pide a la persona un permiso que no serviría.
            if (!OrdenElevada.RutaDeExeValida(antes.Exe))
            {
                r.Codigo = 2;
                r.Di(Textos.RutaNoAdmitida);
                return r;
            }
            string accion = ponerRegla && quitarBloqueos ? OrdenElevada.AbrirYDesbloquear : ponerRegla ? OrdenElevada.Abrir : OrdenElevada.Desbloquear;
            int? codigo;
            try
            {
                codigo = entorno.Elevador.LanzarElevado(new string[] { OrdenElevada.Orden, accion, antes.Exe });
            }
            catch (TimeoutException)
            {
                // El paso elevado sigue en marcha y puede acabar poniendo la regla: se apunta por si acaso (de más no hace daño:
                // «quitar» solo actúa si la regla está).
                r.Codigo = 2;
                r.Di(Textos.PasoElevadoSinTerminar(carpetaDada));
                if (ponerRegla) Apuntar(carpeta, r, carpetaDada, delegate(RegistroInstalacion reg) { reg.CortafuegosRegla = true; });
                return r;
            }
            catch (Exception ex)
            {
                r.Codigo = 2;
                r.Di(Textos.FalloAlPedirPermiso(ex));
                return r;
            }
            if (codigo == null)
            {
                r.Codigo = 1;
                r.Di(Textos.PermisoRechazado(elModSiEsta, carpetaDada));
                return r;
            }

            // Se comprueba en el receptor: lo que dice el cortafuegos después, no lo que contestó el paso elevado.
            EstadoCortafuegos despues = Analizar(carpeta);
            if (despues.Error != null)
            {
                // No se sabe cómo quedó: se dice eso y nada más (L5). La regla se apunta igual si el paso dijo «hecho»: apuntar de
                // más no hace daño («quitar» solo actúa si la regla está).
                r.Codigo = 2;
                if (codigo.Value != OrdenElevada.Hecho) r.Di(Textos.FalloCortafuegos(codigo.Value));
                r.Di(Textos.SinComprobarComoQuedo(despues.Error, carpetaDada));
                if (ponerRegla && codigo.Value == OrdenElevada.Hecho)
                    Apuntar(carpeta, r, carpetaDada, delegate(RegistroInstalacion reg) { reg.CortafuegosRegla = true; });
                return r;
            }
            List<ReglaCortafuegos> quitados = Faltan(antes.Bloqueos, despues.Bloqueos);
            // Solo es «puesta por el instalador» si antes no había una buena con nuestro nombre (una puesta a mano no se apunta: L3).
            bool reglaPuesta = antes.NuestraBien == null && despues.NuestraBien != null;
            bool algoHecho = reglaPuesta || quitados.Count > 0;
            bool bien = codigo.Value == OrdenElevada.Hecho
                && (!ponerRegla || despues.NuestraBien != null) && (!quitarBloqueos || despues.Bloqueos.Count == 0);

            // Con error y nada hecho: no se cambió. Con error y algo hecho: se dice lo hecho y luego el error (L5).
            if (codigo.Value != OrdenElevada.Hecho && !algoHecho) r.Di(Textos.FalloCortafuegos(codigo.Value));
            if (reglaPuesta) r.Di(despues.Bloqueos.Count == 0 ? Textos.CortafuegosAbierto : Textos.ReglaPuestaPeroBloqueada);
            if (quitados.Count > 0) r.Di(Textos.BloqueosQuitados(quitados.Count));
            if (codigo.Value != OrdenElevada.Hecho && algoHecho) r.Di(Textos.HechoConError(codigo.Value, carpetaDada));
            if (codigo.Value == OrdenElevada.Hecho && !bien) r.Di(Textos.NoQuedoAbierto(despues));
            if (despues.Bloqueos.Count > 0) r.Di(Textos.SiguenBloqueos(despues, carpetaDada));
            else if (!ponerRegla && despues.NuestraBien == null && !despues.AbiertoPorOtras) r.Di(Textos.SigueSinAbrir(carpetaDada));
            r.Codigo = bien ? 0 : 2;

            if (algoHecho)
                Apuntar(carpeta, r, carpetaDada, delegate(RegistroInstalacion reg)
                {
                    if (reglaPuesta) reg.CortafuegosRegla = true;
                    foreach (ReglaCortafuegos b in quitados) reg.BloqueosQuitados.Add(Describir(b));
                });
            return r;
        }

        /// <summary>Quita nuestra regla de este exe. Mismos códigos que Abrir; 0 también si no había ninguna.
        /// Con <paramref name="trasDesinstalar"/>, los textos dicen que el mod ya se quitó.</summary>
        public Resultado QuitarRegla(string carpeta, bool trasDesinstalar, string carpetaDada)
        {
            Resultado r = new Resultado();
            EstadoCortafuegos antes = Analizar(carpeta);
            if (antes.Error != null)
            {
                r.Codigo = 2;
                r.Di(Textos.CortafuegosIlegible(antes.Error));
                if (trasDesinstalar) r.Di(Textos.ReglaSigue(false, carpetaDada));
                return r;
            }
            if (antes.Nuestras.Count == 0)
            {
                r.Codigo = 0;
                if (!trasDesinstalar) r.Di(Textos.NoHayReglaQueQuitar);
                return r;
            }
            if (!OrdenElevada.RutaDeExeValida(antes.Exe))
            {
                r.Codigo = 2;
                r.Di(Textos.RutaNoAdmitida);
                return r;
            }
            int? codigo;
            try
            {
                codigo = entorno.Elevador.LanzarElevado(new string[] { OrdenElevada.Orden, OrdenElevada.Cerrar, antes.Exe });
            }
            catch (TimeoutException)
            {
                r.Codigo = 2;
                r.Di(Textos.PasoElevadoSinTerminar(carpetaDada));
                return r;
            }
            catch (Exception ex)
            {
                r.Codigo = 2;
                r.Di(Textos.FalloAlPedirPermiso(ex));
                r.Di(Textos.ReglaSigue(false, carpetaDada));
                return r;
            }
            if (codigo == null)
            {
                r.Codigo = 1;
                r.Di(trasDesinstalar ? Textos.ReglaSigue(true, carpetaDada) : Textos.PermisoRechazadoAlQuitar);
                return r;
            }
            EstadoCortafuegos despues = Analizar(carpeta);
            if (despues.Error != null)
            {
                // No se sabe cómo quedó: ni «quitada» ni «sigue puesta» (L5).
                r.Codigo = 2;
                if (codigo.Value != OrdenElevada.Hecho) r.Di(Textos.FalloCortafuegos(codigo.Value));
                r.Di(Textos.SinComprobarComoQuedo(despues.Error, carpetaDada));
                return r;
            }
            bool yaNoEsta = despues.Nuestras.Count == 0;
            if (yaNoEsta) Apuntar(carpeta, r, null, delegate(RegistroInstalacion reg) { reg.CortafuegosRegla = false; });
            if (yaNoEsta && codigo.Value == OrdenElevada.Hecho)
            {
                r.Codigo = 0;
                r.Lineas.Insert(0, Textos.ReglaQuitada);
                return r;
            }
            r.Codigo = 2;
            // Sin su nombre ya no se ve, pero con un error por medio puede haber quedado renombrada («quitando …»).
            if (yaNoEsta) r.Di(Textos.ReglaQuitadaConError(codigo.Value));
            else
            {
                if (codigo.Value != OrdenElevada.Hecho) r.Di(Textos.FalloCortafuegos(codigo.Value));
                r.Di(Textos.ReglaSigue(false, carpetaDada));
            }
            return r;
        }

        /// <summary>Las reglas de <paramref name="antes"/> que ya no están en <paramref name="despues"/>, contando repetidas (Windows
        /// puede tener dos reglas iguales).</summary>
        private static List<ReglaCortafuegos> Faltan(List<ReglaCortafuegos> antes, List<ReglaCortafuegos> despues)
        {
            List<ReglaCortafuegos> quedan = new List<ReglaCortafuegos>(despues);
            List<ReglaCortafuegos> faltan = new List<ReglaCortafuegos>();
            foreach (ReglaCortafuegos b in antes)
            {
                int i = quedan.FindIndex(delegate(ReglaCortafuegos x) { return x.MismaQue(b); });
                if (i >= 0) quedan.RemoveAt(i);
                else faltan.Add(b);
            }
            return faltan;
        }

        /// <summary>Cómo queda apuntada en instalacion.json una regla que se quitó.</summary>
        public static string Describir(ReglaCortafuegos r)
        {
            return r.Nombre + " (" + Textos.Redes(r.Perfiles) + ", protocolo " + r.Protocolo + ", " + (r.Programa ?? "") + ")";
        }

        /// <summary>Cambia instalacion.json (si existe) pasando por el Diario, la única puerta de escritura en la carpeta del juego.
        /// Si falla y la regla quedó apuntada como puesta, el aviso dice cómo quitarla (con la carpeta que dio el jugador).</summary>
        private static void Apuntar(string carpeta, Resultado r, string carpetaDada, Action<RegistroInstalacion> cambio)
        {
            RegistroInstalacion reg = RegistroInstalacion.Cargar(carpeta);
            if (reg == null) return;
            cambio(reg);
            Diario diario = new Diario(carpeta);
            try
            {
                diario.Escribir(Path.Combine(carpeta, Constantes.RutaRegistro), new UTF8Encoding(false).GetBytes(reg.ATexto()), null);
            }
            catch (Exception ex)
            {
                diario.Revertir();
                r.Di(Textos.NoPudeApuntar(ex, reg.CortafuegosRegla, carpetaDada));
            }
        }
    }

    /// <summary>La orden interna que corre elevada. Hace una sola cosa con el cortafuegos para un exe, y antes vuelve a
    /// comprobar todo lo que recibe: no se fía de quien la lanzó.</summary>
    public static class OrdenElevada
    {
        public const string Orden = "--cortafuegos-elevado";
        public const string Abrir = "abrir";
        public const string AbrirYDesbloquear = "abrir-y-desbloquear";
        public const string Desbloquear = "desbloquear";
        public const string Cerrar = "cerrar";

        public const int Hecho = 0;
        public const int MalosArgumentos = 10;
        public const int RutaNoValida = 11;
        public const int SinAdministrador = 12;
        public const int FalloSinCodigo = 13;

        /// <summary>«--cortafuegos-elevado &lt;acción&gt; &lt;ruta del exe&gt;», exactamente. No escribe nada (corre sin ventana): todo lo
        /// dice el código de salida, y quien la lanzó vuelve a leer el cortafuegos para saber cómo quedó.</summary>
        public static int Ejecutar(string[] args, Entorno entorno)
        {
            if (args == null || args.Length != 3 || args[0] != Orden) return MalosArgumentos;
            string accion = args[1];
            bool abrir = accion == Abrir || accion == AbrirYDesbloquear;
            bool desbloquear = accion == Desbloquear || accion == AbrirYDesbloquear;
            bool cerrar = accion == Cerrar;
            if (!abrir && !desbloquear && !cerrar) return MalosArgumentos;
            string exe = args[2];
            if (!RutaDeExeValida(exe)) return RutaNoValida;
            if (entorno == null || entorno.Cortafuegos == null || entorno.Elevador == null) return FalloSinCodigo;
            if (!entorno.Elevador.EsAdministrador()) return SinAdministrador;
            try
            {
                ICortafuegos fw = entorno.Cortafuegos;
                EstadoCortafuegos e = EstadoCortafuegos.Analizar(exe, fw.ReglasDe(exe));
                if (abrir)
                {
                    // Primero la buena y después se quitan las nuestras que estén mal: si algo falla a mitad, no se queda sin ninguna.
                    // Solo las que PERMITEN: una nuestra que bloquea (cambiada a mano, del protocolo, sentido o estado que sea) nunca
                    // la quita «abrir»; los bloqueos son solo de «desbloquear», con su sí aparte (S2).
                    if (e.NuestraBien == null) fw.Anadir(ReglaCortafuegos.LaNuestra(exe));
                    foreach (ReglaCortafuegos r in e.Nuestras)
                        if (r.Accion == Fw.Permitir && EstadoCortafuegos.Problemas(r).Count > 0) fw.Quitar(r);
                }
                if (desbloquear)
                {
                    // Solo las de lo que llega, que bloquean, de este mismo exe (EstadoCortafuegos.Bloqueos). Nada más.
                    foreach (ReglaCortafuegos r in e.Bloqueos)
                        if (r.Direccion == Fw.Entrada && r.Accion == Fw.Bloquear && EstadoCortafuegos.MismoPrograma(r.Programa, exe)) fw.Quitar(r);
                }
                if (cerrar)
                {
                    foreach (ReglaCortafuegos r in e.Nuestras) fw.Quitar(r);
                }
                return Hecho;
            }
            catch (COMException ex)
            {
                return ex.ErrorCode != 0 ? ex.ErrorCode : FalloSinCodigo;
            }
            catch (UnauthorizedAccessException)
            {
                return unchecked((int)0x80070005);
            }
            catch (Exception)
            {
                return FalloSinCodigo;
            }
        }

        /// <summary>La ruta es un TheEscapists2.exe que existe, escrita entera y sin rodeos, dentro de una carpeta del juego.
        /// No vale: relativa, de red o de dispositivo (\\…), con «..» o «.» o barras dobles o normales, con comillas o
        /// caracteres que Windows no admite, con espacios o puntos al final, con «:» de flujo, otro archivo u otra carpeta.</summary>
        public static bool RutaDeExeValida(string exe)
        {
            try
            {
                if (string.IsNullOrEmpty(exe) || exe.Length > 1024) return false;
                // «%» tampoco: una ruta con %VARIABLE% compararía con las reglas de otra carpeta, la de la variable expandida (S1).
                if (exe.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || exe.IndexOfAny(new char[] { '"', '*', '?', '/', '%' }) >= 0) return false;
                // «C:\…» y nada más: ni «\\servidor\…», ni «\\?\…», ni «C:…» relativa a la carpeta actual de la unidad.
                if (exe.Length < 4 || !char.IsLetter(exe[0]) || exe[1] != ':' || exe[2] != '\\' || exe.IndexOf(':', 2) >= 0) return false;
                string completa = Path.GetFullPath(exe);
                if (!string.Equals(completa, exe, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.Equals(Path.GetFileName(completa), Constantes.ExeJuego, StringComparison.OrdinalIgnoreCase)) return false;
                if (!File.Exists(completa) || (File.GetAttributes(completa) & FileAttributes.Directory) != 0) return false;
                return BuscadorJuego.EsCarpetaDelJuego(Path.GetDirectoryName(completa));
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
