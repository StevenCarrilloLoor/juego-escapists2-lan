// P75: el cableado de los arreglos de botones, leído en la DLL compilada con Mono.Cecil (como P32 y P53).
// Por qué: P64-P74 prueban las reglas de Logica (DobleClic, FocoDialogo, TeclaAtras, PrimerClic...) sueltas. Si alguien
// borra la llamada que las usa desde la interfaz (el «&& !Rebote()» de un botón, un Clics.Cambio(), el DialogoEnCamino de
// BotonesCallados), esas pruebas siguen en verde y el fallo solo lo vería el barrido en el juego real (revisión del
// 17-dic, raton-pruebas-no-cubren-cableado y teclado-pruebas-sin-cableado). Aquí cada arreglo es una línea: «este método
// (o un delegado que crea) llama a este otro».
using System;
using System.Collections.Generic;
using System.IO;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PruebasPlugin
{
    internal static class PruebasCableado
    {
        public static void Registrar()
        {
            Programa.Registrar("P75 cableado de los arreglos de botones: cada regla se usa donde toca (revisión 17-dic)", Cableado);
        }

        private const string Interfaz = "EscapistsLAN.Interfaz.InterfazLan";
        private const string Piezas = "EscapistsLAN.Interfaz.Piezas";
        private const string DobleClic = "EscapistsLAN.Logica.DobleClic";
        private const string TeclaAtras = "EscapistsLAN.Logica.TeclaAtras";

        private static List<MethodDefinition> Metodos(ModuleDefinition modulo, string tipo, string nombre)
        {
            TypeDefinition t = modulo.GetType(tipo);
            Afirmar.Cierto(t != null, "no encuentro " + tipo + " en la DLL");
            List<MethodDefinition> l = new List<MethodDefinition>();
            foreach (MethodDefinition m in t.Methods) if (m.Name == nombre && m.HasBody) l.Add(m);
            Afirmar.Cierto(l.Count > 0, "no encuentro " + tipo + "." + nombre + ": ¿se renombró? la prueba no comprobaría nada");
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

        /// <summary>Los delegados que crea el método: los cuerpos de sus «delegate { … }» (ldftn a un método del plugin).</summary>
        private static List<MethodDefinition> Delegados(MethodDefinition m)
        {
            List<MethodDefinition> l = new List<MethodDefinition>();
            foreach (Instruction i in m.Body.Instructions)
            {
                if (i.OpCode.Code != Code.Ldftn) continue;
                MethodDefinition d = Propio(i.Operand, m.Module);
                if (d != null && d.HasBody) l.Add(d);
            }
            return l;
        }

        private static bool Nombra(MethodDefinition m, string tipo, string nombre, Code[] codigos)
        {
            foreach (Instruction i in m.Body.Instructions)
            {
                if (Array.IndexOf(codigos, i.OpCode.Code) < 0) continue;
                MemberReference r = i.Operand as MemberReference;
                if (r != null && r.Name == nombre && r.DeclaringType != null && r.DeclaringType.FullName == tipo) return true;
            }
            return false;
        }

        private static readonly Code[] Llamadas = { Code.Call, Code.Callvirt, Code.Newobj, Code.Ldftn };

        private static bool Llama(MethodDefinition m, string tipo, string nombre)
        {
            return Nombra(m, tipo, nombre, Llamadas);
        }

        private static string Corto(string tipo)
        {
            return tipo.Substring(tipo.LastIndexOf('.') + 1);
        }

        private static void Cableado()
        {
            string dll = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\plugin\bin\EscapistsLAN.dll"));
            Afirmar.Cierto(File.Exists(dll), "no está " + dll + ": probar-plugin.ps1 compila el plugin antes de las pruebas");
            List<string> fallos = new List<string>();
            int cables = 0;
            ReaderParameters lectura = new ReaderParameters();
            lectura.ReadingMode = ReadingMode.Immediate;
            using (ModuleDefinition modulo = ModuleDefinition.ReadModule(dll, lectura))
            {
                // «tipo.metodo llama a tipoB.metodoB»: en su propio cuerpo.
                Action<string, string, string, string, string> directo = delegate(string tipo, string metodo, string tipoB, string metodoB, string porque)
                {
                    cables++;
                    bool alguno = false;
                    foreach (MethodDefinition m in Metodos(modulo, tipo, metodo)) alguno |= Llama(m, tipoB, metodoB);
                    if (!alguno) fallos.Add(Corto(tipo) + "." + metodo + " no llama a " + Corto(tipoB) + "." + metodoB + " (" + porque + ")");
                };
                // «cada delegado de tipo.metodo que hace X llama a tipoB.metodoB»: el cuerpo de sus «delegate { … }».
                Action<string, string, string, string, string, string, string> enSusDelegados =
                    delegate(string tipo, string metodo, string tipoX, string metodoX, string tipoB, string metodoB, string porque)
                {
                    cables++;
                    int vistos = 0;
                    foreach (MethodDefinition m in Metodos(modulo, tipo, metodo))
                        foreach (MethodDefinition d in Delegados(m))
                        {
                            if (tipoX != null && !Llama(d, tipoX, metodoX)) continue;
                            vistos++;
                            if (!Llama(d, tipoB, metodoB))
                                fallos.Add("un delegado de " + Corto(tipo) + "." + metodo + " (" + d.Name + ") no llama a " + Corto(tipoB) + "." + metodoB + " (" + porque + ")");
                        }
                    if (vistos == 0) fallos.Add(Corto(tipo) + "." + metodo + " no crea ningún delegado" + (tipoX == null ? "" : " que llame a " + Corto(tipoX) + "." + metodoX) + ": ¿se movió? (" + porque + ")");
                };

                // Doble clic y doble tecla (B3, 16-dic): cada botón propio pregunta por el rebote y por Callar.
                enSusDelegados(Piezas, "Boton", null, null, Piezas, "Rebote", "B3: la segunda pulsación de un doble clic");
                enSusDelegados(Piezas, "BotonDibujado", null, null, Piezas, "Rebote", "B3");
                foreach (string b in new[] { "Boton", "BotonDibujado" })
                {
                    cables++;
                    foreach (MethodDefinition m in Metodos(modulo, Piezas, b))
                        foreach (MethodDefinition d in Delegados(m))
                            if (!Nombra(d, Piezas, "Callar", new[] { Code.Ldsfld }))
                                fallos.Add("un delegado de Piezas." + b + " no mira Piezas.Callar (el hueco entre diálogos y el Espacio de «Tu nombre»)");
                }
                enSusDelegados("EscapistsLAN.Interfaz.FichaMenu", "Crear", null, null, Piezas, "Rebote", "B3: la ficha del menú");
                enSusDelegados(Interfaz, "Dialogos", Interfaz, "Accion", Piezas, "Rebote", "B3: los botones de un diálogo LAN");
                directo(Piezas, "Rebote", DobleClic, "ReboteDeTecla", "el segundo Intro o Espacio rápido (teclado-doble-intro)");
                directo(Piezas, "Rebote", Piezas, "ReboteDelRaton", "el segundo clic");
                directo(Piezas, "ReboteDelRaton", DobleClic, "Rebote", "el segundo clic");
                // Lo que hay debajo del puntero o del foco cambia: la generación sube.
                foreach (string m in new[] { "Abrir", "Despues", "Dialogos", "Refrescar" })
                    directo(Interfaz, m, DobleClic, "Cambio", "B3: otra cosa debajo del puntero");
                directo(Interfaz, "Refrescar", DobleClic, "CambiaLoDeDebajo", "teclado-reciente-doble-intro-llama");
                // El hueco entre diálogos (estado-hueco-entre-dialogos, teclado-esc-en-el-hueco).
                directo(Interfaz, "DialogoEnCamino", TeclaAtras, "EnCamino", "el hueco entre diálogos");
                directo(Interfaz, "BotonesCallados", Interfaz, "DialogoEnCamino", "los botones propios en el hueco");
                directo(Interfaz, "Teclado", Interfaz, "DialogoEnCamino", "el teclado del PC en el hueco");
                directo(Interfaz, "Atras", TeclaAtras, "AtrasPermitido", "Esc en el hueco y tras salir de un diálogo");
                directo(Interfaz, "Atras", Interfaz, "DialogoEnCamino", "Esc en el hueco");
                cables++;
                bool callar = false;
                foreach (TypeDefinition t in new[] { modulo.GetType(Interfaz) })
                    foreach (MethodDefinition m in t.Methods)
                        if (m.HasBody && Nombra(m, Interfaz, "BotonesCallados", new[] { Code.Ldftn }) && Nombra(m, Piezas, "Callar", new[] { Code.Stsfld })) callar = true;
                if (!callar) fallos.Add("nadie pone Piezas.Callar = BotonesCallados");
                // El foco de un diálogo (B2, e0db1f7) y el texto que cambia en la misma caja (se-corto-renovado).
                directo(Interfaz, "Dialogos", "EscapistsLAN.Logica.FocoDialogo", "PonerElDelDiseno", "B2: el foco del diseño con el teclado");
                directo(Interfaz, "Dialogos", "EscapistsLAN.Logica.FocoDialogo", "ConRaton", "B2: lo que tocó el ratón");
                directo(Interfaz, "Dialogos", "EscapistsLAN.Logica.PantallasLan", "Comparar", "se-corto-renovado: el mismo diálogo con otro texto");
                directo(Interfaz, "Dialogos", "T17DialogBox", "SetMessage", "se-corto-renovado: el texto se cambia en la caja");
                // Esc/B en un diálogo LAN (decisión del 17-dic).
                directo(Interfaz, "Dialogos", Interfaz, "EscEnDialogo", "Esc en los diálogos LAN");
                directo(Interfaz, "EscEnDialogo", TeclaAtras, "PulsaLaSalida", "solo caja propia, fuera del hueco, con salida");
                directo(Interfaz, "EscEnDialogo", TeclaAtras, "SalioDeUnDialogo", "el segundo Esc no saca de la pantalla");
                directo(Interfaz, "EscEnDialogo", Interfaz, "CancelarSoltado", "UI_Cancel como lo leen los menús del juego");
                directo(Interfaz, "EscEnDialogo", Interfaz, "Despues", "la caja se olvida como al pulsar");
                directo(Interfaz, "EscEnDialogo", Interfaz, "Accion", "pulsa la salida");
                directo(Interfaz, "EscEnDialogo", "T17DialogBox", "Hide", "la caja se cierra, como hacen Confirm, Decline y Cancel del juego (nuevo-p75-no-cubre-hide-de-esc)");
                // Segunda revisión del 17-dic (nuevo-esc-actua-bajo-dialogo-del-juego): solo si la caja LAN es la de arriba.
                directo(Interfaz, "EscEnDialogo", TeclaAtras, "CajaArriba", "un aviso del juego encima se queda el Esc");
                directo(Interfaz, "EscEnDialogo", Interfaz, "OtrasCajasAbiertas", "las otras cajas abiertas del juego");
                directo(Interfaz, "EscEnDialogo", Interfaz, "EsBotonDeCajaLan", "la selección en un botón de la caja LAN");
                directo(Interfaz, "EscEnDialogo", Piezas, "Seleccionado", "la selección del jugador");
                // El segundo Esc no cierra ni abre la pausa de la prisión (parches de PauseMenu.Update y
                // Player.ProcessShowPauseMenu).
                const string Parches = "EscapistsLAN.Juego.Parches";
                foreach (string pre in new[] { "Pre_PausaSinSegundoEsc", "Pre_SinPausaTrasEsc" })
                {
                    cables++;
                    bool puesto = false;
                    foreach (MethodDefinition m in Metodos(modulo, Parches, "Poner"))
                        foreach (Instruction i in m.Body.Instructions)
                            if (i.OpCode.Code == Code.Ldstr && (string)i.Operand == pre) puesto = true;
                    if (!puesto) fallos.Add("Parches.Poner no pone " + pre + " (el segundo Esc en la pausa)");
                    directo(Parches, pre, Parches, "SegundoEsc", "el segundo Esc en la pausa");
                    // Segunda revisión del 17-dic (nuevo-pausa-segundo-esc-sin-lan-activo): la guarda es EscRecienUsado y no
                    // el modo LAN, porque un diálogo LAN puede salir con el modo ya apagado («la partida se apagó»).
                    cables++;
                    foreach (MethodDefinition m in Metodos(modulo, Parches, pre))
                    {
                        if (Nombra(m, "EscapistsLAN.Juego.EstadoLan", "Activo", new[] { Code.Ldsfld }))
                            fallos.Add("Parches." + pre + " mira EstadoLan.Activo: con «la partida se apagó» el segundo Esc volvería a cerrar o abrir la pausa");
                        if (!Nombra(m, "EscapistsLAN.Juego.EstadoLan", "EscRecienUsado", new[] { Code.Ldsfld }))
                            fallos.Add("Parches." + pre + " no se guarda con EstadoLan.EscRecienUsado");
                    }
                }
                // Lo que hace inofensivos esos dos parches con el LAN sin usar: solo un Esc en una caja LAN abre la ventana
                // del segundo Esc (TeclaAtras.SalioDeUnDialogo, únicamente desde InterfazLan.EscEnDialogo).
                cables++;
                foreach (TypeDefinition t in modulo.Types)
                    foreach (MethodDefinition m in t.Methods)
                        if (m.HasBody && Llama(m, TeclaAtras, "SalioDeUnDialogo") && !(t.FullName == Interfaz && m.Name == "EscEnDialogo"))
                            fallos.Add(Corto(t.FullName) + "." + m.Name + " llama a TeclaAtras.SalioDeUnDialogo: la pausa sin el LAN dejaría de responder a Esc");
                cables++;
                foreach (MethodDefinition m in Metodos(modulo, Parches, "SegundoEsc"))
                    if (!Nombra(m, "EscapistsLAN.Juego.EstadoLan", "EscRecienUsado", new[] { Code.Ldsfld }))
                        fallos.Add("Parches.SegundoEsc no mira EstadoLan.EscRecienUsado");
                cables++;
                bool enchufado = false;
                foreach (MethodDefinition m in modulo.GetType("EscapistsLAN.Juego.PluginLan").Methods)
                    if (m.HasBody && Nombra(m, "EscapistsLAN.Juego.EstadoLan", "EscRecienUsado", new[] { Code.Stsfld })) enchufado = true;
                if (!enchufado) fallos.Add("nadie pone EstadoLan.EscRecienUsado (PluginLan)");
                directo(Interfaz, "EscRecienUsado", TeclaAtras, "RecienSalido", "el segundo Esc en la pausa");
                // El primer clic tras el teclado en una caja LAN de la prisión.
                directo("EscapistsLAN.Interfaz.RatonLan", "AntesDeProcesar", "EscapistsLAN.Logica.PrimerClic", "SeAdelanta", "el primer clic tras el teclado");
                directo("EscapistsLAN.Interfaz.RatonLan", "AntesDeProcesar", Interfaz, "EsBotonDeCajaLan", "raton-dialogos-lan-prision-primer-clic");
                directo(Interfaz, "EsBotonDeCajaLan", Interfaz, "EsNuestra", "una caja del juego no cuenta como caja LAN (nuevo-p75-no-cubre-hide-de-esc)");
            }
            Afirmar.Cierto(cables >= 30, "solo " + cables + " cables comprobados: la prueba no comprobaría nada");
            Afirmar.Cierto(fallos.Count == 0, fallos.Count + " fallos:\n  " + string.Join("\n  ", fallos.ToArray()));
        }
    }
}
