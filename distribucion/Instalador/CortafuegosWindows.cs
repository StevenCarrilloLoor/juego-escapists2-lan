// Las piezas de verdad del cortafuegos: la API COM del cortafuegos de Windows por enlace tardío y el relanzamiento elevado
// con «runas». Solo las construye Entorno.Real(); las pruebas usan dobles y comprueban que estas nunca se construyen.
//
// Por qué COM y no netsh: COM devuelve números (dirección, acción, protocolo, perfiles) que no dependen del idioma de Windows,
// mientras que la salida de netsh viene traducida; y no hay que montar ninguna línea de órdenes con la ruta del juego dentro.
// Se activa por CLSID, no por nombre: un proceso elevado solo usa los registros COM de la máquina (HKLM), así que un registro
// plantado por el usuario en HKCU no lo puede secuestrar.
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace EscapistsLAN.Instalador
{
    public sealed class CortafuegosWindows : ICortafuegos
    {
        /// <summary>Cuántas se han construido en este proceso (las pruebas exigen 0).</summary>
        internal static int Construidos;

        private static readonly Guid ClsidPoliza = new Guid("E2B3C97F-6AE1-41AC-817A-F6F92166D7DD");   // HNetCfg.FwPolicy2
        private static readonly Guid ClsidRegla = new Guid("2C5BC43E-3369-4C33-AB0C-BE9469677AF4");    // HNetCfg.FWRule

        public CortafuegosWindows()
        {
            Construidos++;
        }

        /// <summary>Solo lee. Recorre las reglas (unas 1 100 en un Windows normal, ~50 ms MEDIDO el 28-nov-2026) leyendo de cada
        /// una el nombre y el programa, y del resto de campos solo de las que interesan.</summary>
        public IList<ReglaCortafuegos> ReglasDe(string exe)
        {
            List<ReglaCortafuegos> r = new List<ReglaCortafuegos>();
            object poliza = Crear(ClsidPoliza);
            try
            {
                object reglas = Reglas(poliza);
                try
                {
                    foreach (object o in (IEnumerable)reglas)
                    {
                        try
                        {
                            string nombre = Leer(o, "Name") as string;
                            string programa = Leer(o, "ApplicationName") as string;
                            if (EstadoCortafuegos.Interesa(nombre, programa, exe)) r.Add(Convertir(o, nombre, programa));
                        }
                        finally
                        {
                            Soltar(o);
                        }
                    }
                }
                finally
                {
                    Soltar(reglas);
                }
            }
            finally
            {
                Soltar(poliza);
            }
            return r;
        }

        /// <summary>Necesita administrador. SIN COMPROBAR en un PC de verdad (el dueño la prueba: docs\INSTALADOR.md).</summary>
        public void Anadir(ReglaCortafuegos regla)
        {
            object poliza = Crear(ClsidPoliza);
            object nueva = Crear(ClsidRegla);
            try
            {
                Poner(nueva, "Name", regla.Nombre);
                Poner(nueva, "Description", regla.Descripcion ?? "");
                Poner(nueva, "ApplicationName", regla.Programa);
                Poner(nueva, "Protocol", regla.Protocolo);          // antes que los puertos: la API lo exige
                Poner(nueva, "Direction", regla.Direccion);
                Poner(nueva, "Action", regla.Accion);
                Poner(nueva, "Profiles", regla.Perfiles);
                Poner(nueva, "InterfaceTypes", "All");
                if (!string.IsNullOrEmpty(regla.PuertosLocales)) Poner(nueva, "LocalPorts", regla.PuertosLocales);
                if (!string.IsNullOrEmpty(regla.DireccionesRemotas)) Poner(nueva, "RemoteAddresses", regla.DireccionesRemotas);
                Poner(nueva, "Enabled", regla.Activa);
                object reglas = Reglas(poliza);
                try
                {
                    Invocar(reglas, "Add", nueva);
                }
                finally
                {
                    Soltar(reglas);
                }
            }
            finally
            {
                Soltar(nueva);
                Soltar(poliza);
            }
        }

        /// <summary>Necesita administrador. La API solo quita por nombre y Windows repite nombres (las que crea su aviso se llaman
        /// todas como el exe), así que primero se le pone a ESA regla un nombre único y luego se quita por ese nombre.
        /// SIN COMPROBAR en un PC de verdad.</summary>
        public void Quitar(ReglaCortafuegos regla)
        {
            object poliza = Crear(ClsidPoliza);
            try
            {
                object reglas = Reglas(poliza);
                try
                {
                    object hallada = null;
                    foreach (object o in (IEnumerable)reglas)
                    {
                        string nombre = Leer(o, "Name") as string;
                        string programa = Leer(o, "ApplicationName") as string;
                        if (hallada == null && string.Equals(nombre, regla.Nombre, StringComparison.Ordinal) && Convertir(o, nombre, programa).MismaQue(regla))
                            hallada = o;
                        else
                            Soltar(o);
                    }
                    if (hallada == null) return;
                    try
                    {
                        string temporal = "Escapists 2 LAN (quitando " + Guid.NewGuid().ToString("N") + ")";
                        Poner(hallada, "Name", temporal);
                        try
                        {
                            Invocar(reglas, "Remove", temporal);
                        }
                        catch (Exception)
                        {
                            // No se pudo quitar: se le devuelve su nombre para que no quede una regla viva con el temporal.
                            try { Poner(hallada, "Name", regla.Nombre); } catch (Exception) { }
                            throw;
                        }
                    }
                    finally
                    {
                        Soltar(hallada);
                    }
                }
                finally
                {
                    Soltar(reglas);
                }
            }
            finally
            {
                Soltar(poliza);
            }
        }

        private static ReglaCortafuegos Convertir(object o, string nombre, string programa)
        {
            ReglaCortafuegos r = new ReglaCortafuegos();
            r.Nombre = nombre;
            r.Programa = programa;
            r.Descripcion = Leer(o, "Description") as string;
            r.Direccion = Entero(Leer(o, "Direction"));
            r.Accion = Entero(Leer(o, "Action"));
            object activa = Leer(o, "Enabled");
            r.Activa = activa is bool && (bool)activa;
            r.Protocolo = Entero(Leer(o, "Protocol"));
            r.Perfiles = Entero(Leer(o, "Profiles"));
            r.PuertosLocales = Leer(o, "LocalPorts") as string;
            r.DireccionesRemotas = Leer(o, "RemoteAddresses") as string;
            // Lo que también acota (S3). MEDIDO en las reglas del juego de este PC: RemotePorts y LocalAddresses «*», InterfaceTypes
            // «All», Interfaces, ServiceName y LocalAppPackageId null, SecureFlags 0.
            r.PuertosRemotos = Leer(o, "RemotePorts") as string;
            r.DireccionesLocales = Leer(o, "LocalAddresses") as string;
            r.TiposDeInterfaz = Leer(o, "InterfaceTypes") as string;
            r.Interfaces = Unir(Leer(o, "Interfaces"));
            r.Servicio = Leer(o, "ServiceName") as string;
            object segura = Leer(o, "SecureFlags");          // INetFwRule3: en un Windows sin ella, null = no exige nada
            r.MarcaSegura = segura == null ? 0 : Entero(segura);
            r.PaqueteApp = Leer(o, "LocalAppPackageId") as string;
            return r;
        }

        /// <summary>Interfaces viene como una lista (VARIANT de cadenas) o null; se une con «,». Vacía = null.</summary>
        private static string Unir(object v)
        {
            if (v == null) return null;
            if (v is string) return ((string)v).Length == 0 ? null : (string)v;
            IEnumerable lista = v as IEnumerable;
            if (lista == null) return v.ToString();
            List<string> partes = new List<string>();
            foreach (object x in lista) if (x != null) partes.Add(x.ToString());
            return partes.Count == 0 ? null : string.Join(",", partes.ToArray());
        }

        private static int Entero(object v)
        {
            try
            {
                return v == null ? -1 : Convert.ToInt32(v);
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static object Crear(Guid clsid)
        {
            return Activator.CreateInstance(Type.GetTypeFromCLSID(clsid, true));
        }

        /// <summary>Una propiedad por IDispatch; null si la regla no la tiene (p. ej. puertos en una de cualquier protocolo).</summary>
        private static object Leer(object o, string propiedad)
        {
            try
            {
                return o.GetType().InvokeMember(propiedad, BindingFlags.GetProperty, null, o, null);
            }
            catch (Exception)
            {
                // Propiedad que la regla no tiene, o que esta versión de Windows no conoce (p. ej. las de INetFwRule3).
                return null;
            }
        }

        /// <summary>La colección de reglas; si no se puede leer, el error de verdad (no un null que acabe en «referencia nula»).</summary>
        private static object Reglas(object poliza)
        {
            object reglas = Llamar(poliza, "Rules", BindingFlags.GetProperty, null);
            if (reglas == null) throw new COMException("el cortafuegos de Windows no ha devuelto su lista de reglas");
            return reglas;
        }

        private static void Poner(object o, string propiedad, object valor)
        {
            Llamar(o, propiedad, BindingFlags.SetProperty, new object[] { valor });
        }

        private static void Invocar(object o, string metodo, object argumento)
        {
            Llamar(o, metodo, BindingFlags.InvokeMethod, new object[] { argumento });
        }

        /// <summary>Por IDispatch, sacando de TargetInvocationException el COMException de verdad (con su HRESULT) para quien lo trata.</summary>
        private static object Llamar(object o, string nombre, BindingFlags como, object[] argumentos)
        {
            try
            {
                return o.GetType().InvokeMember(nombre, como, null, o, argumentos);
            }
            catch (TargetInvocationException ex)
            {
                if (ex.InnerException != null) throw ex.InnerException;
                throw;
            }
        }

        private static void Soltar(object o)
        {
            if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
        }
    }

    /// <summary>Relanza este mismo exe como administrador con el verbo «runas»: Windows enseña su aviso y decide la persona.
    /// Se lanza por la ruta completa de este proceso (nunca por el PATH ni la carpeta actual) y con la carpeta de trabajo en
    /// System32; los argumentos van unidos con LineaDeOrdenes (sin cmd ni PowerShell).</summary>
    public sealed class ElevadorWindows : IElevador
    {
        internal static int Construidos;
        private const int ErrorCancelado = 1223;   // ERROR_CANCELLED: la persona pulsó «No» en el aviso

        public ElevadorWindows()
        {
            Construidos++;
        }

        /// <summary>SIN COMPROBAR en un PC de verdad (enseña el aviso de administrador; lo prueba el dueño).</summary>
        public int? LanzarElevado(string[] argumentos)
        {
            string yo;
            using (Process este = Process.GetCurrentProcess()) yo = este.MainModule.FileName;
            ProcessStartInfo psi = new ProcessStartInfo(yo, LineaDeOrdenes.Unir(argumentos));
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.WorkingDirectory = Environment.SystemDirectory;
            Process hijo;
            try
            {
                hijo = Process.Start(psi);
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == ErrorCancelado) return null;
                throw;
            }
            if (hijo == null) throw new InvalidOperationException("Windows no ha arrancado el paso de administrador.");
            using (hijo)
            {
                if (!hijo.WaitForExit(120000)) throw new TimeoutException("el paso de administrador no ha terminado en 2 minutos.");
                return hijo.ExitCode;
            }
        }

        public bool EsAdministrador()
        {
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}
