// P32: los parches de Harmony (plugin\EscapistsLAN\Juego\Parches.cs) no nombran miembros del juego en su propio cuerpo.
// Por qué: Harmony no compila el cuerpo del prefijo al parchear; Mono lo compila en la primera llamada y, si una
// actualización quitó un miembro que nombra, lanza ANTES de llegar a «if (!EstadoLan.Activo)»: el método original se
// rompería también con el modo LAN apagado (segunda revisión, P3). Regla: cada Pre_/Post_ lleva la guarda y, dentro de un
// try que coge Exception, una llamada a un auxiliar [NoInlining] que es el único que toca el juego.
// Se lee la DLL compilada (plugin\bin\EscapistsLAN.dll; probar-plugin.ps1 la compila antes) con Mono.Cecil, sin cargarla.
using System;
using System.Collections.Generic;
using System.IO;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PruebasPlugin
{
    internal static class PruebasParches
    {
        public static void Registrar()
        {
            Programa.Registrar("P32 parches: guarda y una llamada en un try a un auxiliar NoInlining (r2 P3)", ParchesAislados);
            Programa.Registrar("P53 interfaz: Update no nombra el juego; cada parte en su try y NoInlining (r f2-3 C5)", InterfazAislada);
        }

        private static readonly string[] DelJuego = { "Assembly-CSharp", "Assembly-CSharp-firstpass", "Photon3Unity3D", "Rewired_Core" };

        private static bool EsDelJuego(string ensamblado)
        {
            if (ensamblado == null) return false;
            if (ensamblado.StartsWith("UnityEngine", StringComparison.Ordinal)) return true;
            foreach (string s in DelJuego) if (s == ensamblado) return true;
            return false;
        }

        /// <summary>Apunta en «salida» cada tipo del juego que nombra t (también en sus argumentos genéricos y su elemento).</summary>
        private static void TiposDelJuego(TypeReference t, List<string> salida)
        {
            if (t == null || t is GenericParameter) return;
            GenericInstanceType g = t as GenericInstanceType;
            if (g != null) foreach (TypeReference a in g.GenericArguments) TiposDelJuego(a, salida);
            TypeSpecification e = t as TypeSpecification;
            if (e != null)
            {
                TiposDelJuego(e.ElementType, salida);
                return;
            }
            AssemblyNameReference ens = t.Scope as AssemblyNameReference; // el de un anidado es el del tipo que lo contiene
            if (ens != null && EsDelJuego(ens.Name)) salida.Add(t.FullName);
        }

        /// <summary>Tipos del juego que necesita el operando de una instrucción (el tipo, el campo o el método con su firma).</summary>
        private static List<string> DelJuegoEn(object operando)
        {
            List<string> l = new List<string>();
            TypeReference t = operando as TypeReference;
            if (t != null)
            {
                TiposDelJuego(t, l);
                return l;
            }
            FieldReference f = operando as FieldReference;
            if (f != null)
            {
                TiposDelJuego(f.DeclaringType, l);
                TiposDelJuego(f.FieldType, l);
                return l;
            }
            MethodReference m = operando as MethodReference;
            if (m != null)
            {
                GenericInstanceMethod gm = m as GenericInstanceMethod;
                if (gm != null) foreach (TypeReference a in gm.GenericArguments) TiposDelJuego(a, l);
                TiposDelJuego(m.DeclaringType, l);
                TiposDelJuego(m.ReturnType, l);
                foreach (ParameterDefinition p in m.Parameters) TiposDelJuego(p.ParameterType, l);
            }
            return l;
        }

        private static MethodDefinition Propio(object operando, ModuleDefinition modulo)
        {
            MethodReference m = operando as MethodReference;
            if (m == null) return null;
            GenericInstanceMethod gm = m as GenericInstanceMethod;
            if (gm != null) m = gm.ElementMethod;
            MethodDefinition d = m as MethodDefinition;
            return d != null && d.Module == modulo ? d : null;
        }

        /// <summary>El método (o lo que llama del propio plugin, en cadena) nombra algo del juego.</summary>
        private static bool TocaElJuego(MethodDefinition m, Dictionary<MethodDefinition, bool> vistos)
        {
            bool r;
            if (vistos.TryGetValue(m, out r)) return r;
            vistos[m] = false; // por si hay ciclos
            if (!m.HasBody) return false;
            foreach (Instruction i in m.Body.Instructions)
            {
                MethodDefinition propio = Propio(i.Operand, m.Module);
                if (DelJuegoEn(i.Operand).Count > 0 || (propio != null && TocaElJuego(propio, vistos)))
                {
                    vistos[m] = true;
                    return true;
                }
            }
            return false;
        }

        private static bool DentroDeUnTry(MethodBody b, Instruction i)
        {
            foreach (ExceptionHandler h in b.ExceptionHandlers)
            {
                if (h.HandlerType != ExceptionHandlerType.Catch || h.CatchType == null) continue;
                string tipo = h.CatchType.FullName;
                if (tipo != "System.Exception" && tipo != "System.Object") continue;
                int fin = h.TryEnd == null ? int.MaxValue : h.TryEnd.Offset;
                if (i.Offset >= h.TryStart.Offset && i.Offset < fin) return true;
            }
            return false;
        }

        private static void ParchesAislados()
        {
            string dll = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\plugin\bin\EscapistsLAN.dll"));
            Afirmar.Cierto(File.Exists(dll), "no está " + dll + ": probar-plugin.ps1 compila el plugin antes de las pruebas");
            List<string> fallos = new List<string>();
            int parches = 0;
            ReaderParameters lectura = new ReaderParameters();
            lectura.ReadingMode = ReadingMode.Immediate;
            using (ModuleDefinition modulo = ModuleDefinition.ReadModule(dll, lectura))
            {
                TypeDefinition tipo = modulo.GetType("EscapistsLAN.Juego.Parches");
                Afirmar.Cierto(tipo != null, "no encuentro EscapistsLAN.Juego.Parches en la DLL");
                // Un campo de un tipo del juego impide cargar la clase entera si ese tipo cambia: todos los parches caerían.
                foreach (TypeDefinition t in new TypeDefinition[] { tipo, modulo.GetType("EscapistsLAN.Juego.EstadoLan") })
                {
                    Afirmar.Cierto(t != null, "no encuentro la clase de estado de los parches");
                    foreach (FieldDefinition f in t.Fields)
                    {
                        List<string> l = new List<string>();
                        TiposDelJuego(f.FieldType, l);
                        foreach (string x in l) fallos.Add("el campo " + t.Name + "." + f.Name + " es de un tipo del juego (" + x + ")");
                    }
                }
                Dictionary<MethodDefinition, bool> vistos = new Dictionary<MethodDefinition, bool>();
                foreach (MethodDefinition m in tipo.Methods)
                {
                    if (!m.Name.StartsWith("Pre_", StringComparison.Ordinal) && !m.Name.StartsWith("Post_", StringComparison.Ordinal)) continue;
                    parches++;
                    // Los tipos de su propia firma ya existen si Harmony pudo poner el parche (los comprueba al parchear).
                    List<string> firma = new List<string>();
                    foreach (ParameterDefinition p in m.Parameters) TiposDelJuego(p.ParameterType, firma);
                    TiposDelJuego(m.ReturnType, firma);
                    foreach (Instruction i in m.Body.Instructions)
                    {
                        foreach (string t in DelJuegoEn(i.Operand))
                        {
                            if (firma.Contains(t) && i.Operand is TypeReference) continue;
                            fallos.Add(m.Name + " nombra " + t + " (" + i.OpCode.Name + " " + i.Operand + ")");
                        }
                        MethodDefinition propio = Propio(i.Operand, modulo);
                        if (propio == null || !TocaElJuego(propio, vistos)) continue;
                        if (!propio.NoInlining) fallos.Add(m.Name + " llama a " + propio.Name + ", que toca el juego y no es NoInlining");
                        if (!DentroDeUnTry(m.Body, i)) fallos.Add(m.Name + " llama a " + propio.Name + " fuera de un try que coja Exception");
                    }
                }
            }
            Afirmar.Cierto(parches >= 10, "solo " + parches + " métodos Pre_/Post_: ¿se renombraron? la prueba no comprobaría nada");
            Afirmar.Cierto(fallos.Count == 0, fallos.Count + " fallos:\n  " + string.Join("\n  ", fallos.ToArray()));
        }

        /// <summary>
        /// La misma regla que P32 para el Update de la interfaz (revisión f2-3, C5): si una actualización del juego quita un
        /// miembro que usa una parte (la ficha del menú, la vista, los diálogos), falla esa parte y no el Update entero; si
        /// no, Asegurar arrastraba a Dialogos y no salía ningún diálogo LAN, tampoco en la prisión.
        /// </summary>
        private static void InterfazAislada()
        {
            string dll = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\plugin\bin\EscapistsLAN.dll"));
            Afirmar.Cierto(File.Exists(dll), "no está " + dll);
            List<string> fallos = new List<string>();
            int partes = 0;
            ReaderParameters lectura = new ReaderParameters();
            lectura.ReadingMode = ReadingMode.Immediate;
            using (ModuleDefinition modulo = ModuleDefinition.ReadModule(dll, lectura))
            {
                Dictionary<MethodDefinition, bool> vistos = new Dictionary<MethodDefinition, bool>();
                foreach (string nombre in new string[] { "EscapistsLAN.Interfaz.InterfazLan", "EscapistsLAN.Interfaz.PausaLan" })
                {
                    TypeDefinition tipo = modulo.GetType(nombre);
                    Afirmar.Cierto(tipo != null, "no encuentro " + nombre);
                    MethodDefinition m = null;
                    foreach (MethodDefinition x in tipo.Methods) if (x.Name == "Update") m = x;
                    Afirmar.Cierto(m != null, nombre + " sin Update");
                    foreach (Instruction i in m.Body.Instructions)
                    {
                        foreach (string t in DelJuegoEn(i.Operand)) fallos.Add(tipo.Name + ".Update nombra " + t + " (" + i.OpCode.Name + " " + i.Operand + ")");
                        MethodDefinition propio = Propio(i.Operand, modulo);
                        if (propio == null || !TocaElJuego(propio, vistos)) continue;
                        partes++;
                        if (!propio.NoInlining) fallos.Add(tipo.Name + ".Update llama a " + propio.Name + ", que toca el juego y no es NoInlining");
                        if (!DentroDeUnTry(m.Body, i)) fallos.Add(tipo.Name + ".Update llama a " + propio.Name + " fuera de un try que coja Exception");
                    }
                }
            }
            Afirmar.Cierto(partes >= 5, "solo " + partes + " llamadas a partes que tocan el juego: la prueba no comprobaría nada");
            Afirmar.Cierto(fallos.Count == 0, fallos.Count + " fallos:\n  " + string.Join("\n  ", fallos.ToArray()));
        }
    }
}
