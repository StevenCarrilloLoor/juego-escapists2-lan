// El cortafuegos de Windows visto por el instalador, sin consola ni COM: la forma de una regla, las dos interfaces que las
// pruebas sustituyen (leer y cambiar reglas; relanzarse como administrador) y la lectura de qué hay para el juego.
// La implementación de verdad (COM y «runas») está en CortafuegosWindows.cs y solo la construye Entorno.Real().
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EscapistsLAN.Instalador
{
    /// <summary>Valores de la API del cortafuegos (NET_FW_*), los mismos números que devuelve COM. No dependen del idioma.</summary>
    public static class Fw
    {
        public const int Entrada = 1;          // NET_FW_RULE_DIR_IN
        public const int Salida = 2;           // NET_FW_RULE_DIR_OUT
        public const int Bloquear = 0;         // NET_FW_ACTION_BLOCK
        public const int Permitir = 1;         // NET_FW_ACTION_ALLOW
        public const int Tcp = 6;              // NET_FW_IP_PROTOCOL_TCP
        public const int Udp = 17;             // NET_FW_IP_PROTOCOL_UDP
        public const int Cualquiera = 256;     // NET_FW_IP_PROTOCOL_ANY
        public const int Dominio = 1;          // NET_FW_PROFILE2_DOMAIN
        public const int Privada = 2;          // NET_FW_PROFILE2_PRIVATE
        public const int Publica = 4;          // NET_FW_PROFILE2_PUBLIC
        public const int LasTres = Dominio | Privada | Publica;
        public const int Todas = 0x7FFFFFFF;   // NET_FW_PROFILE2_ALL
    }

    /// <summary>Una regla del cortafuegos tal como la ve el instalador (los campos que importan para decidir).</summary>
    public sealed class ReglaCortafuegos
    {
        public string Nombre;
        public string Descripcion;
        public string Programa;            // ApplicationName (puede llevar variables como %ProgramFiles%); null si no es de un programa
        public int Direccion;              // Fw.Entrada / Fw.Salida
        public int Accion;                 // Fw.Bloquear / Fw.Permitir
        public bool Activa;
        public int Protocolo;              // Fw.Tcp, Fw.Udp, Fw.Cualquiera…
        public int Perfiles;               // bits de Fw.Dominio, Fw.Privada y Fw.Publica
        public string PuertosLocales;      // null o «*»: todos
        public string DireccionesRemotas;  // null o «*»: todas
        // Lo que también puede acotar una regla (S3 de la verificación del 28-nov-2026). En las reglas reales de este PC (la del
        // juego del dueño, las del laboratorio y los bloqueos del aviso de Windows) vienen todos sin acotar: MEDIDO.
        public string PuertosRemotos;      // RemotePorts: null o «*»: todos
        public string DireccionesLocales;  // LocalAddresses: null o «*»: todas
        public string TiposDeInterfaz;     // InterfaceTypes: null o «All»: todos
        public string Interfaces;          // Interfaces (nombres unidos por «,»): null o vacío: todas
        public string Servicio;            // ServiceName: null, vacío o «*»: cualquiera
        public int MarcaSegura;            // SecureFlags (INetFwRule3): 0 = no exige conexión segura
        public string PaqueteApp;          // LocalAppPackageId (INetFwRule3): null o vacío: no es de una app de la Tienda

        public ReglaCortafuegos Copia()
        {
            return (ReglaCortafuegos)MemberwiseClone();
        }

        /// <summary>¿Es la misma regla? Todos los campos menos la descripción (para quitar exactamente esa y no otra).</summary>
        public bool MismaQue(ReglaCortafuegos o)
        {
            return o != null
                && string.Equals(Nombre, o.Nombre, StringComparison.Ordinal)
                && string.Equals(Programa, o.Programa, StringComparison.OrdinalIgnoreCase)
                && Direccion == o.Direccion && Accion == o.Accion && Activa == o.Activa && Protocolo == o.Protocolo && Perfiles == o.Perfiles
                && string.Equals(PuertosLocales, o.PuertosLocales, StringComparison.Ordinal)
                && string.Equals(DireccionesRemotas, o.DireccionesRemotas, StringComparison.Ordinal)
                && string.Equals(PuertosRemotos, o.PuertosRemotos, StringComparison.Ordinal)
                && string.Equals(DireccionesLocales, o.DireccionesLocales, StringComparison.Ordinal)
                && string.Equals(TiposDeInterfaz, o.TiposDeInterfaz, StringComparison.Ordinal)
                && string.Equals(Interfaces, o.Interfaces, StringComparison.Ordinal)
                && string.Equals(Servicio, o.Servicio, StringComparison.Ordinal)
                && MarcaSegura == o.MarcaSegura
                && string.Equals(PaqueteApp, o.PaqueteApp, StringComparison.Ordinal);
        }

        /// <summary>La regla que pone el instalador: deja entrar conexiones TCP al exe del juego, en cualquier puerto, desde
        /// cualquier dirección y en las tres clases de red. Por programa y no por puerto, porque el puerto cambia (5055, 5057…).</summary>
        public static ReglaCortafuegos LaNuestra(string exe)
        {
            ReglaCortafuegos r = new ReglaCortafuegos();
            r.Nombre = Constantes.NombreReglaCortafuegos;
            r.Descripcion = Constantes.DescripcionReglaCortafuegos;
            r.Programa = exe;
            r.Direccion = Fw.Entrada;
            r.Accion = Fw.Permitir;
            r.Activa = true;
            r.Protocolo = Fw.Tcp;
            r.Perfiles = Fw.Todas;
            r.PuertosLocales = "*";
            r.DireccionesRemotas = "*";
            r.PuertosRemotos = "*";
            r.DireccionesLocales = "*";
            r.TiposDeInterfaz = "All";
            return r;
        }

        public override string ToString()
        {
            return Nombre + " [" + Programa + ", dir " + Direccion + ", acc " + Accion + ", " + (Activa ? "activa" : "inactiva") + ", prot " + Protocolo
                + ", perf " + Perfiles + ", puertos " + (PuertosLocales ?? "null") + ", remotas " + (DireccionesRemotas ?? "null") + "]";
        }
    }

    /// <summary>Leer y cambiar reglas del cortafuegos. Leer no necesita administrador; añadir y quitar, sí.</summary>
    public interface ICortafuegos
    {
        /// <summary>Solo lee: las reglas cuyo programa es este exe o que se llaman como la nuestra (EstadoCortafuegos.Interesa).</summary>
        IList<ReglaCortafuegos> ReglasDe(string exe);

        /// <summary>Añade la regla tal cual. Necesita administrador.</summary>
        void Anadir(ReglaCortafuegos regla);

        /// <summary>Quita UNA regla igual a esta (ReglaCortafuegos.MismaQue); si no hay ninguna, no hace nada. Necesita administrador.</summary>
        void Quitar(ReglaCortafuegos regla);
    }

    /// <summary>Relanzar este mismo programa como administrador. Windows enseña su aviso y lo acepta la persona.</summary>
    public interface IElevador
    {
        /// <summary>Lanza este exe elevado con estos argumentos y espera a que acabe. Devuelve su código de salida, o null si la
        /// persona dijo que no en el aviso de Windows.</summary>
        int? LanzarElevado(string[] argumentos);

        /// <summary>¿Este proceso corre como administrador (elevado)?</summary>
        bool EsAdministrador();
    }

    /// <summary>Por qué una regla nuestra no vale tal como está.</summary>
    public enum ProblemaRegla
    {
        Desactivada,
        Bloquea,
        NoEsDeEntrada,
        OtroTipoDeConexion,
        NoTodasLasRedes,
        SoloAlgunosPuertos,
        SoloAlgunasDirecciones,
        SoloAlgunosPuertosRemotos,
        SoloAlgunasDireccionesLocales,
        SoloAlgunasInterfaces,
        SoloUnServicio,
        SoloConexionSegura,
        SoloUnaApp
    }

    /// <summary>Lo que hay en el cortafuegos para el exe del juego. Se calcula sin cambiar nada.</summary>
    public sealed class EstadoCortafuegos
    {
        public string Exe;
        public string Error;                                                          // no se pudo leer; null si se leyó
        public readonly List<ReglaCortafuegos> Nuestras = new List<ReglaCortafuegos>();               // con nuestro nombre y este exe
        public readonly List<ReglaCortafuegos> NuestrasDeOtroPrograma = new List<ReglaCortafuegos>(); // con nuestro nombre y otro exe
        public ReglaCortafuegos NuestraBien;                                          // la primera de Nuestras sin problemas
        public readonly List<ReglaCortafuegos> Bloqueos = new List<ReglaCortafuegos>();               // de entrada, que bloquean, activas, de este exe, TCP o cualquiera
        public readonly List<ReglaCortafuegos> OtrasQuePermiten = new List<ReglaCortafuegos>();       // de otros que ya dejan entrar a este exe
        public readonly List<ReglaCortafuegos> BloqueosAcotados = new List<ReglaCortafuegos>();       // bloquean a este exe solo en parte: no se tocan

        /// <summary>No está nuestra regla en condiciones (y se pudo leer).</summary>
        public bool HaceFaltaRegla
        {
            get { return Error == null && NuestraBien == null; }
        }

        /// <summary>Nuestra regla está bien y nada la bloquea.</summary>
        public bool Abierto
        {
            get { return Error == null && NuestraBien != null && Bloqueos.Count == 0; }
        }

        /// <summary>Sin bloqueos, otras reglas (activas, de entrada, que permiten a este exe por TCP o cualquier protocolo, sin
        /// acotar puertos ni direcciones: las de OtrasQuePermiten) ya dejan pasar al juego en las redes privadas y públicas,
        /// sumando sus redes. El dominio no hace falta: es de redes de empresa. (Nuestra regla, en cambio, pide las tres.)</summary>
        public bool AbiertoPorOtras
        {
            get
            {
                if (Error != null || Bloqueos.Count > 0) return false;
                int redes = 0;
                foreach (ReglaCortafuegos r in OtrasQuePermiten) redes |= r.Perfiles;
                return (redes & (Fw.Privada | Fw.Publica)) == (Fw.Privada | Fw.Publica);
            }
        }

        /// <summary>Hay algo que el instalador puede arreglar: hay reglas que bloquean, o falta nuestra regla y ninguna otra deja
        /// pasar ya al juego. Cuanto menos se toque Windows, mejor.</summary>
        public bool HayQueOfrecer
        {
            get { return Error == null && (Bloqueos.Count > 0 || (NuestraBien == null && !AbiertoPorOtras)); }
        }

        public static EstadoCortafuegos Analizar(string exe, IList<ReglaCortafuegos> reglas)
        {
            EstadoCortafuegos e = new EstadoCortafuegos();
            e.Exe = exe;
            foreach (ReglaCortafuegos r in reglas)
            {
                bool nuestra = string.Equals(r.Nombre, Constantes.NombreReglaCortafuegos, StringComparison.Ordinal);
                bool deEsteExe = MismoPrograma(r.Programa, exe);
                if (nuestra && !deEsteExe)
                {
                    e.NuestrasDeOtroPrograma.Add(r);
                    continue;
                }
                if (!deEsteExe) continue;
                if (nuestra)
                {
                    e.Nuestras.Add(r);
                    if (e.NuestraBien == null && Problemas(r).Count == 0) e.NuestraBien = r;
                }
                // Lo que llega por TCP al juego. Un bloqueo de esto SIN ACOTAR (como los que deja el aviso de Windows: MEDIDO) gana a
                // cualquier permiso; uno acotado (un puerto, una dirección, un adaptador…) solo se menciona y no se toca (L6).
                bool tocaAlJuego = r.Direccion == Fw.Entrada && r.Activa && (r.Protocolo == Fw.Tcp || r.Protocolo == Fw.Cualquiera);
                bool sinAcotar = SinAcotar(r);
                if (tocaAlJuego && r.Accion == Fw.Bloquear)
                {
                    if (sinAcotar) e.Bloqueos.Add(r);
                    else e.BloqueosAcotados.Add(r);
                }
                else if (tocaAlJuego && r.Accion == Fw.Permitir && !nuestra && sinAcotar && r.Perfiles >= 0)
                    e.OtrasQuePermiten.Add(r);
            }
            return e;
        }

        public static List<ProblemaRegla> Problemas(ReglaCortafuegos r)
        {
            List<ProblemaRegla> p = new List<ProblemaRegla>();
            if (!r.Activa) p.Add(ProblemaRegla.Desactivada);
            if (r.Accion != Fw.Permitir) p.Add(ProblemaRegla.Bloquea);
            if (r.Direccion != Fw.Entrada) p.Add(ProblemaRegla.NoEsDeEntrada);
            if (r.Protocolo != Fw.Tcp) p.Add(ProblemaRegla.OtroTipoDeConexion);
            // Perfiles < 0: no se pudo leer (COM devolvió otra cosa); no se da por buena.
            if (r.Perfiles < 0 || (r.Perfiles & Fw.LasTres) != Fw.LasTres) p.Add(ProblemaRegla.NoTodasLasRedes);
            if (!Todos(r.PuertosLocales)) p.Add(ProblemaRegla.SoloAlgunosPuertos);
            if (!Todos(r.DireccionesRemotas)) p.Add(ProblemaRegla.SoloAlgunasDirecciones);
            if (!Todos(r.PuertosRemotos)) p.Add(ProblemaRegla.SoloAlgunosPuertosRemotos);
            if (!Todos(r.DireccionesLocales)) p.Add(ProblemaRegla.SoloAlgunasDireccionesLocales);
            if (!TodasLasInterfaces(r)) p.Add(ProblemaRegla.SoloAlgunasInterfaces);
            if (!Todos(r.Servicio)) p.Add(ProblemaRegla.SoloUnServicio);
            if (r.MarcaSegura != 0) p.Add(ProblemaRegla.SoloConexionSegura);
            if (!string.IsNullOrEmpty(r.PaqueteApp)) p.Add(ProblemaRegla.SoloUnaApp);
            return p;
        }

        /// <summary>Ningún campo de la regla la acota: todos los puertos y direcciones (de los dos lados), todos los adaptadores,
        /// ningún servicio, sin exigir conexión segura y sin ser de una app de la Tienda.</summary>
        public static bool SinAcotar(ReglaCortafuegos r)
        {
            return Todos(r.PuertosLocales) && Todos(r.DireccionesRemotas) && Todos(r.PuertosRemotos) && Todos(r.DireccionesLocales)
                && TodasLasInterfaces(r) && Todos(r.Servicio) && r.MarcaSegura == 0 && string.IsNullOrEmpty(r.PaqueteApp);
        }

        private static bool TodasLasInterfaces(ReglaCortafuegos r)
        {
            return (string.IsNullOrEmpty(r.TiposDeInterfaz) || string.Equals(r.TiposDeInterfaz, "All", StringComparison.OrdinalIgnoreCase))
                && string.IsNullOrEmpty(r.Interfaces);
        }

        private static bool Todos(string valor)
        {
            return string.IsNullOrEmpty(valor) || valor == "*";
        }

        /// <summary>¿Interesa esta regla para este exe? Si se llama como la nuestra o es de ese programa.</summary>
        public static bool Interesa(string nombre, string programa, string exe)
        {
            return string.Equals(nombre, Constantes.NombreReglaCortafuegos, StringComparison.Ordinal) || MismoPrograma(programa, exe);
        }

        /// <summary>¿El programa de una regla es este exe? Sin importar mayúsculas (Windows guarda a veces la ruta en minúsculas) y
        /// expandiendo las variables de entorno SOLO del lado de la regla (puede guardar «%ProgramFiles%…»). El exe ya validado se
        /// toma al pie de la letra: si se expandiera, el paso elevado podría acabar tocando reglas de otra carpeta (S1).</summary>
        public static bool MismoPrograma(string programaDeLaRegla, string exe)
        {
            string na = Normalizar(programaDeLaRegla, true), nb = Normalizar(exe, false);
            return na != null && nb != null && string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
        }

        private static string Normalizar(string ruta, bool expandir)
        {
            if (string.IsNullOrEmpty(ruta)) return null;
            try
            {
                string r = ruta.Trim();
                return Path.GetFullPath(expandir ? Environment.ExpandEnvironmentVariables(r) : r);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>Une argumentos en una línea de órdenes de Windows que el programa que la recibe parte igual (reglas de
    /// CommandLineToArgvW). No pasa por cmd ni PowerShell: «&amp;», «|» o «%» son letras como las demás.</summary>
    public static class LineaDeOrdenes
    {
        public static string Unir(string[] argumentos)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < argumentos.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                Citar(argumentos[i] ?? "", sb);
            }
            return sb.ToString();
        }

        private static void Citar(string a, StringBuilder sb)
        {
            if (a.Length > 0 && a.IndexOfAny(new char[] { ' ', '\t', '\n', '\v', '"' }) < 0)
            {
                sb.Append(a);
                return;
            }
            sb.Append('"');
            for (int i = 0; ; i++)
            {
                int barras = 0;
                while (i < a.Length && a[i] == '\\')
                {
                    i++;
                    barras++;
                }
                if (i == a.Length)
                {
                    // Las barras de antes de la comilla de cierre se doblan para que no la escapen.
                    sb.Append('\\', barras * 2);
                    break;
                }
                if (a[i] == '"')
                {
                    sb.Append('\\', barras * 2 + 1);
                    sb.Append('"');
                }
                else
                {
                    sb.Append('\\', barras);
                    sb.Append(a[i]);
                }
            }
            sb.Append('"');
        }
    }
}
