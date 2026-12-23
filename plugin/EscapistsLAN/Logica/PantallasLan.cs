// Qué enseña cada pantalla propia de la interfaz dentro del juego, sin Unity: la interfaz (plugin\EscapistsLAN\Interfaz)
// solo coloca lo que sale de aquí. Se calcula desde ModeloLan.Vista y el estado de la propia interfaz (qué pantalla se
// pidió, qué dirección está en grande, si se ven las otras). Lámina de cada una: docs\DISENO-PANEL.md.
using System;
using System.Collections.Generic;

namespace EscapistsLAN.Logica
{
    public enum PantallaLan
    {
        Inicio,
        Anfitrion,
        Unirse,
        Nombre,
    }

    public sealed class BotonLan
    {
        public string Id;
        public string Titulo;
        public string Detalle;
        /// <summary>Lo que va en la cabecera a la derecha («CAMBIAR», «2»); null si nada.</summary>
        public string Lateral;
        public TipoAccion Accion;
        public bool Habilitado = true;
    }

    public sealed class FilaJugadorLan
    {
        public string Nombre;
        public string Estado;
        public bool Libre;
        public bool Entrando;
    }

    public sealed class ContenidoInicio
    {
        public BotonLan Crear, Unirse, Volver, Nombre;
    }

    public sealed class ContenidoAnfitrion
    {
        public string Encabezado;
        /// <summary>«ENCENDIDA» (va a la derecha de la cabecera con su marca verde); null si no.</summary>
        public string Estado;
        /// <summary>Los cuatro números de la dirección en grande; null si no hay ninguna red.</summary>
        public string[] Octetos;
        /// <summary>El puerto, solo si no es el de siempre.</summary>
        public string Puerto;
        public string Explicacion;
        /// <summary>La explicación va en ámbar (sin VPN, o sin red).</summary>
        public bool Aviso;
        /// <summary>Qué hacer ahora (franja clara); null si nada.</summary>
        public string Franja;
        public bool BuscarOtraVez;
        public string Mensaje;
        public string ListaTitulo;
        public string ListaCuenta;
        public List<FilaJugadorLan> Filas = new List<FilaJugadorLan>();
        /// <summary>
        /// «Aún no ha entrado nadie» (o «<NOMBRE> TE ESTÁ ESPERANDO», o «AÚN NO TE VE NADIE») y su explicación, en vez
        /// de las filas libres; null si ya hay alguien.
        /// </summary>
        public string NadieTitulo, NadieTexto;
        /// <summary>Fila «NO SE DEJÓ ENTRAR A …» (al pulsarla, «¿DEJAR ENTRAR…?»); null si no hay nadie rechazado.</summary>
        public BotonLan Rechazado;
        public string RechazadoIp;
        public List<BotonLan> Botones = new List<BotonLan>();
        public BotonLan Otras;
        /// <summary>Las demás direcciones como botones (A sobre una la pone en grande); vacía si no se enseñan.</summary>
        public List<BotonLan> OtrasDirecciones = new List<BotonLan>();
    }

    /// <summary>De qué color va el mensaje bajo el campo de la dirección.</summary>
    public enum TonoMensaje { Ayuda, Error, Aviso, Bien }

    public sealed class ContenidoUnirse
    {
        public string Encabezado;
        public string[] Octetos;
        /// <summary>Casilla activa: 0-3 los números, 4 el puerto.</summary>
        public int Foco;
        public bool ConPuerto;
        public string Puerto;
        public string Mensaje;
        public TonoMensaje Tono;
        /// <summary>Las 12 teclas del teclado numérico, en filas de tres (1 2 3 · 4 5 6 · 7 8 9 · . 0 BORRAR).</summary>
        public List<BotonLan> Teclas = new List<BotonLan>();
        public BotonLan Unirse, BotonPuerto;
        public string Explicacion;
        /// <summary>«RECIENTES» o, con varias partidas en la dirección, «ELIGE LA PARTIDA».</summary>
        public string ListaTitulo;
        /// <summary>Filas de la columna derecha: Titulo = anfitrión, Detalle = dirección, Lateral = prisión (o jugadores).</summary>
        public List<BotonLan> Filas = new List<BotonLan>();
        public string VacioTitulo, VacioTexto;
        public string ListaExplicacion;
    }

    public sealed class ContenidoNombre
    {
        public string Encabezado, Etiqueta, Texto, Mensaje, Cuenta, Explicacion;
        public bool MensajeError;
        public BotonLan Guardar, Steam;
        public string TecladoTitulo;
        /// <summary>Las 40 teclas en filas de diez (números, QWERTY, ASDF con Ñ, ZXCV con . _ -).</summary>
        public List<BotonLan> Teclas = new List<BotonLan>();
        public BotonLan Mayusculas, Espacio, Borrar;
    }

    /// <summary>La ficha «PARTIDA LAN» de la pausa, en el sitio de la lista de amigos de Steam (lámina Pausa.dc.html).</summary>
    public sealed class ContenidoPausa
    {
        public string Titulo;
        /// <summary>«ENCENDIDA» con su marca (solo el anfitrión).</summary>
        public string Estado;
        /// <summary>«Tu dirección, por si entra alguien más» y la dirección; null para el invitado (la ve sin dirección).</summary>
        public string Etiqueta, Direccion, Red;
        public BotonLan Copiar;
        /// <summary>Lo de abajo: «Para cerrarla, cambia el modo a LOCAL.» (anfitrión) o de quién es la partida (invitado).</summary>
        public string Texto;
        /// <summary>Lo que dice el botón MODO bajo su cabecera: «2 de 4 dentro».</summary>
        public string ModoDetalle;
        /// <summary>Quien no se dejó entrar, para dejarle desde la pausa (bloque V); null si nadie.</summary>
        public BotonLan Rechazado;
        public string RechazadoIp;
    }

    public enum SimboloDialogo { Ninguno, Espera, Aviso, Error }

    /// <summary>Un estado del invitado en el diálogo del propio juego (T17DialogBox): título, texto, icono y botones.</summary>
    public sealed class DialogoLan
    {
        /// <summary>
        /// Cambia cuando hay que rehacer el diálogo: estado, título y botones. El texto NO entra: si solo cambia el texto
        /// (el diagnóstico de «SE CORTÓ» que llega tarde, cuántos saldrán al cerrar), se cambia en la caja abierta sin
        /// cerrarla, sin hueco y sin mover el foco (revisión del 17-dic, teclado-se-corto-renovado-pierde-foco).
        /// </summary>
        public string Clave;
        public string Titulo, Texto;
        public SimboloDialogo Simbolo;
        /// <summary>Uno o dos botones, de izquierda a derecha. Con Espera, el único botón va en el sitio de «cancelar».</summary>
        public List<AccionVista> Botones = new List<AccionVista>();
        /// <summary>Qué botón lleva el foco al abrirse (índice en Botones).</summary>
        public int Foco;
        /// <summary>
        /// El botón que pulsan Esc y B (índice en Botones; -1 si ninguno): el que cancela o saca del diálogo
        /// (DISENO-PANEL.md, «Navegación»: «B el de cancelar»). Lo pone PantallasLan (EsSalida).
        /// </summary>
        public int Salida = -1;
    }

    /// <summary>Lo que cambia entre el diálogo puesto y el que pide la vista.</summary>
    public enum CambioDialogo
    {
        /// <summary>El mismo (o ninguno los dos): no se toca nada.</summary>
        Igual,
        /// <summary>El mismo diálogo con otro texto: se cambia el texto de la caja abierta.</summary>
        Texto,
        /// <summary>Otro diálogo (u otro estado, título o botones): se cierra la caja y se abre la nueva tras el respiro.</summary>
        Otro,
    }

    public static class PantallasLan
    {
        public const string TeclasNumeros = "123456789.0";
        public static readonly string[] FilasTeclado = { "1234567890", "QWERTYUIOP", "ASDFGHJKLÑ", "ZXCVBNM._-" };

        /// <summary>
        /// La pantalla que toca. Con la partida del anfitrión encendida manda la del anfitrión; el invitado con algo en
        /// marcha (llamando, esperando, un error…) está en la de unirse, que es donde se pintan sus diálogos; si ya no lo
        /// está y se estaba en la del anfitrión, se vuelve al inicio. Lo demás, lo que se pidió.
        /// </summary>
        public static PantallaLan Elegir(VistaLan v, PantallaLan pedida)
        {
            if (v.Rol == RolLan.Anfitrion && v.Anfitrion == EstadoAnfitrion.Encendida) return PantallaLan.Anfitrion;
            if (v.Rol == RolLan.Invitado && v.Invitado != EstadoInvitado.Inactivo) return PantallaLan.Unirse;
            return pedida == PantallaLan.Anfitrion ? PantallaLan.Inicio : pedida;
        }

        /// <summary>Lo que lleva cada tecla del teclado numérico (Id «LanTecla» + lo que escribe).</summary>
        public static string IdTecla(char c)
        {
            return c == '.' ? "LanTeclaPunto" : "LanTecla" + c;
        }

        public static ContenidoUnirse Unirse(VistaLan v, CampoDireccion campo)
        {
            ContenidoUnirse c = new ContenidoUnirse();
            c.Encabezado = Textos.UnirseEncabezado;
            c.Octetos = campo.Octetos;
            c.Foco = campo.Foco;
            c.ConPuerto = campo.ConPuerto;
            c.Puerto = campo.Puerto;
            foreach (char t in TeclasNumeros) c.Teclas.Add(new BotonLan { Id = IdTecla(t), Titulo = t.ToString() });
            c.Teclas.Add(new BotonLan { Id = "LanTeclaBorrar", Titulo = Textos.TeclaBorrar });
            c.Unirse = new BotonLan { Id = "LanUnirseYa", Titulo = Textos.UnirseBoton };
            c.BotonPuerto = new BotonLan { Id = "LanPuerto", Titulo = campo.ConPuerto ? Textos.UnirsePuertoQuitar : Textos.UnirsePuertoPoner };
            c.Explicacion = Textos.UnirseExplicacion;

            // Debajo del campo, lo más importante que haya (DISENO-PANEL.md: «Unirse» nunca está deshabilitado: si falta
            // algo, lo dice aquí; una dirección rara se avisa sin impedir).
            string m;
            DireccionLan d = campo.Completa ? Direcciones.Leer(campo.Texto, Direcciones.PuertoPorDefecto, out m) : null;
            c.Tono = TonoMensaje.Ayuda;
            c.Mensaje = Textos.UnirseAyudaCampo;
            if (v.Rol == RolLan.Invitado && v.Invitado == EstadoInvitado.DireccionNoValida && !string.IsNullOrEmpty(v.Causa))
            {
                c.Mensaje = v.Causa;
                c.Tono = TonoMensaje.Error;
            }
            else if (campo.Intento && !campo.Completa)
            {
                c.Mensaje = Textos.UnirseFaltan;
                c.Tono = TonoMensaje.Error;
            }
            else if (v.Rol == RolLan.Invitado && (v.Invitado == EstadoInvitado.Entrando || v.Invitado == EstadoInvitado.Saliendo))
            {
                // Sin diálogo propio: con uno abierto el juego no procesa la invitación (GlobalStart.cs:670).
                c.Mensaje = v.Titulo;
                c.Tono = TonoMensaje.Bien;
            }
            else if (!string.IsNullOrEmpty(v.Mensaje))
            {
                c.Mensaje = v.Mensaje;
                c.Tono = TonoMensaje.Aviso;
            }
            else if (d != null && d.Rara)
            {
                c.Mensaje = Textos.DireccionRara;
                c.Tono = TonoMensaje.Aviso;
            }

            if (v.Rol == RolLan.Invitado && v.Invitado == EstadoInvitado.Eligiendo && v.SalasParaElegir.Count > 0)
            {
                c.ListaTitulo = Textos.EligeLaPartida;
                for (int i = 0; i < v.SalasParaElegir.Count; i++)
                {
                    SalaVista s = v.SalasParaElegir[i];
                    c.Filas.Add(new BotonLan
                    {
                        Id = "LanSala" + i,
                        Titulo = string.IsNullOrEmpty(s.NombreAnfitrion) ? Textos.UnJugador : s.NombreAnfitrion,
                        Detalle = s.Prision ?? string.Empty,
                        Lateral = Textos.Cuenta(s.Jugadores, s.Maximo),
                    });
                }
                c.ListaExplicacion = Textos.EligeLaPartidaTexto;
                return c;
            }
            c.ListaTitulo = Textos.Recientes;
            if (v.Recientes == null || v.Recientes.Count == 0)
            {
                c.VacioTitulo = Textos.RecientesVacio;
                c.VacioTexto = Textos.RecientesVacioTexto;
            }
            else
            {
                for (int i = 0; i < v.Recientes.Count && i < 3; i++)
                {
                    Reciente r = v.Recientes[i];
                    c.Filas.Add(new BotonLan { Id = "LanReciente" + i, Titulo = r.NombreAnfitrion ?? string.Empty, Detalle = r.Direccion, Lateral = r.Prision });
                }
                c.ListaExplicacion = Textos.RecientesExplicacion;
            }
            return c;
        }

        public static ContenidoNombre Nombre(VistaLan v, CampoNombre campo)
        {
            ContenidoNombre c = new ContenidoNombre();
            c.Encabezado = Textos.NombreEncabezado;
            c.Etiqueta = Textos.NombreEtiqueta;
            c.Texto = campo.Texto;
            c.MensajeError = campo.Vacio;
            c.Mensaje = campo.Vacio ? Textos.NombreEscribeUna : Textos.NombrePuedesCambiar;
            c.Cuenta = Textos.NombreCuenta(campo.Texto.Length, Nombres.Maximo);
            c.Explicacion = Textos.NombreExplicacion;
            c.Guardar = new BotonLan { Id = "LanGuardarNombre", Titulo = Textos.NombreGuardar, Detalle = Textos.NombreGuardarTexto };
            c.Steam = new BotonLan
            {
                Id = "LanNombreSteam",
                Titulo = Textos.NombreUsarSteam,
                Detalle = string.IsNullOrEmpty(v.NombreSteam) ? Textos.NombreSinSteam : v.NombreSteam,
                Habilitado = !string.IsNullOrEmpty(v.NombreSteam),
            };
            c.TecladoTitulo = Textos.Teclado;
            foreach (string fila in FilasTeclado)
            {
                foreach (char t in fila)
                {
                    string letra = campo.Mayusculas ? t.ToString() : t.ToString().ToLowerInvariant();
                    c.Teclas.Add(new BotonLan { Id = "LanLetra" + (int)t, Titulo = letra });
                }
            }
            c.Mayusculas = new BotonLan { Id = "LanMayusculas", Titulo = campo.Mayusculas ? Textos.TeclaMinusculas : Textos.TeclaMayusculas };
            c.Espacio = new BotonLan { Id = "LanEspacio", Titulo = Textos.TeclaEspacio };
            c.Borrar = new BotonLan { Id = "LanBorrarLetra", Titulo = Textos.TeclaBorrar };
            return c;
        }

        /// <summary>
        /// Los diálogos del anfitrión, por prioridad: no se pudo encender (Usar otro puerto · Cancelar si es el puerto,
        /// Probar otra vez · Cancelar si no; foco en el primero: C3), ¿cerrar con gente dentro? (Cerrar partida a la
        /// izquierda, foco en Seguir jugando) y ¿dejar entrar…?.
        /// </summary>
        public static DialogoLan DialogoAnfitrion(VistaLan v)
        {
            if (v.Rol != RolLan.Anfitrion) return null;
            if (v.Anfitrion == EstadoAnfitrion.NoSePudo)
            {
                DialogoLan d = new DialogoLan();
                d.Titulo = v.Titulo;
                d.Texto = v.Texto;
                d.Simbolo = SimboloDialogo.Error;
                foreach (AccionVista a in v.Acciones) if (d.Botones.Count < 2) d.Botones.Add(a);
                return Terminar(d, "nosepudo|" + d.Titulo);
            }
            if (v.PidiendoConfirmarCierre)
            {
                DialogoLan d = new DialogoLan();
                d.Titulo = v.Titulo;
                d.Texto = v.Texto;
                d.Simbolo = SimboloDialogo.Aviso;
                d.Botones.Add(new AccionVista(Textos.BotonCerrarPartida, TipoAccion.ConfirmarCerrar));
                d.Botones.Add(new AccionVista(Textos.BotonSeguirJugando, TipoAccion.SeguirJugando));
                d.Foco = 1;
                return Terminar(d, "cerrar|" + d.Titulo);
            }
            return DialogoPermitir(v);
        }

        /// <summary>
        /// Lo que pueden hacer Esc y B: cancelar o salir, nunca seguir adelante. No están Probar otra vez, Usar otro
        /// puerto, Volver a entrar, Dejarle entrar ni Cerrar partida: Esc no repite una llamada, no deja entrar a nadie y
        /// no echa a nadie. Las que están solo sacan del diálogo (ModeloLan.Ejecutar). Cancelar apaga lo que no llegó a
        /// encenderse. Seguir jugando y No dejarle cierran la pregunta. Las demás vuelven a la pantalla de antes. Revisado
        /// diálogo a diálogo el 17-dic: todos tienen una salida así.
        /// </summary>
        public static bool EsSalida(TipoAccion a)
        {
            switch (a)
            {
                case TipoAccion.Cancelar:
                case TipoAccion.SeguirJugando:
                case TipoAccion.NoDejarEntrar:
                case TipoAccion.CambiarDireccion:
                case TipoAccion.VolverAlMenu:
                case TipoAccion.DejarDeEsperar:
                case TipoAccion.SalirAlMenu:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// La clave (estado o tipo + título + botones, sin el texto: ver DialogoLan.Clave) y el botón de Esc/B. Ese botón
        /// es el de más a la derecha que sea una salida, que es donde el juego pone «cancelar». En «¿DEJAR ENTRAR?» es «No
        /// dejarle», que va a la izquierda.
        /// </summary>
        private static DialogoLan Terminar(DialogoLan d, string clave)
        {
            d.Clave = clave;
            foreach (AccionVista a in d.Botones) d.Clave += "|" + a.Accion;
            d.Salida = -1;
            for (int i = d.Botones.Count - 1; i >= 0 && d.Salida < 0; i--)
                if (EsSalida(d.Botones[i].Accion)) d.Salida = i;
            return d;
        }

        /// <summary>
        /// Qué hacer con la caja puesta (<paramref name="clavePuesta"/>, <paramref name="textoPuesto"/>) ante el diálogo que
        /// pide la vista (<paramref name="d"/>, null si ninguno).
        /// </summary>
        public static CambioDialogo Comparar(string clavePuesta, string textoPuesto, DialogoLan d)
        {
            string clave = d == null ? null : d.Clave;
            if (clave != clavePuesta) return CambioDialogo.Otro;
            if (d != null && d.Texto != textoPuesto) return CambioDialogo.Texto;
            return CambioDialogo.Igual;
        }

        /// <summary>
        /// La ficha «PARTIDA LAN» de la pausa, o null si no hay partida LAN en marcha (el anfitrión con su sala, o el
        /// invitado dentro). El invitado la ve sin dirección (DISENO-PANEL.md, «Pausa»).
        /// </summary>
        public static ContenidoPausa Pausa(VistaLan v)
        {
            ContenidoPausa c = new ContenidoPausa();
            c.Titulo = Textos.PausaTitulo;
            int jugadores = Math.Max(1, v.Jugadores == null ? 0 : v.Jugadores.Count);
            c.ModoDetalle = Textos.PausaDentro(jugadores, v.Maximo);
            if (v.Rol == RolLan.Anfitrion && v.Anfitrion == EstadoAnfitrion.Encendida && v.PartidaCreada)
            {
                c.Estado = Textos.Encendida;
                c.Etiqueta = Textos.PausaEtiqueta;
                if (v.Direcciones != null && v.Direcciones.Count > 0)
                {
                    c.Direccion = v.Direcciones[0].Texto;
                    c.Red = Corta(v.Direcciones[0]);
                    c.Copiar = new BotonLan { Id = "LanPausaCopiar", Titulo = Textos.PausaCopiar, Accion = TipoAccion.CopiarDireccion };
                }
                c.Texto = Textos.PausaCerrar;
                if (!string.IsNullOrEmpty(v.Rechazado))
                {
                    c.RechazadoIp = v.Rechazado;
                    c.Rechazado = new BotonLan { Id = "LanPausaRechazado", Titulo = Textos.RechazadoTitulo(v.Rechazado), Detalle = Textos.RechazadoTexto };
                }
                return c;
            }
            if (v.Rol == RolLan.Invitado && v.Invitado == EstadoInvitado.Dentro)
            {
                c.Texto = Textos.DentroTexto(v.NombreAnfitrion, v.Prision);
                return c;
            }
            return null;
        }

        /// <summary>«¿DEJAR ENTRAR A …?» del anfitrión; el foco en «No dejarle» (el primero). null si no se está preguntando.</summary>
        public static DialogoLan DialogoPermitir(VistaLan v)
        {
            if (v.Rol != RolLan.Anfitrion || string.IsNullOrEmpty(v.PidiendoPermitir)) return null;
            DialogoLan d = new DialogoLan();
            d.Titulo = Textos.DejarEntrarTitulo(v.PidiendoPermitir);
            d.Texto = Textos.DejarEntrarTexto;
            d.Simbolo = SimboloDialogo.Aviso;
            d.Botones.Add(new AccionVista(Textos.BotonNoDejarle, TipoAccion.NoDejarEntrar));
            d.Botones.Add(new AccionVista(Textos.BotonDejarleEntrar, TipoAccion.DejarEntrar));
            return Terminar(d, "permitir|" + v.PidiendoPermitir);
        }

        /// <summary>
        /// El diálogo del juego que toca para el estado del invitado, o null si ninguno. Solo en el menú del juego (en la
        /// prisión o cargando, el juego ya enseña los suyos). Nunca en «Entrando»: con un diálogo abierto el juego no
        /// procesa la invitación (GlobalStart.cs:670, trampa de PLUGIN.md); ni en «Saliendo», que no tiene botones.
        /// </summary>
        public static DialogoLan DialogoInvitado(VistaLan v)
        {
            if (v.Rol != RolLan.Invitado || !v.EnMenu) return null;
            DialogoLan d = new DialogoLan();
            switch (v.Invitado)
            {
                case EstadoInvitado.Conectando:
                case EstadoInvitado.Esperando:
                    d.Simbolo = SimboloDialogo.Espera;
                    break;
                case EstadoInvitado.Llena:
                    d.Simbolo = SimboloDialogo.Aviso;
                    break;
                case EstadoInvitado.NoResponde:
                case EstadoInvitado.NoLeDejan:
                case EstadoInvitado.NoEsPartidaLan:
                case EstadoInvitado.OtraVersion:
                case EstadoInvitado.SeCorto:
                    d.Simbolo = SimboloDialogo.Error;
                    break;
                default:
                    return null;
            }
            d.Titulo = v.Titulo;
            d.Texto = v.Texto;
            // «SE CORTÓ LA CONEXIÓN» con la causa que ya se sabe (echado, no entró, tardó, la partida sigue o ya no contesta)
            // en vez del texto genérico, que siempre culpaba al anfitrión o a la VPN (auditoría estado-se-corto-sin-causa).
            if (v.Invitado == EstadoInvitado.SeCorto && !string.IsNullOrEmpty(v.Causa)) d.Texto = v.Causa;
            foreach (AccionVista a in v.Acciones)
            {
                if (d.Botones.Count < 2) d.Botones.Add(a);
            }
            return Terminar(d, v.Invitado + "|" + d.Titulo);
        }

        /// <summary>Las cuatro fichas del inicio. Sin <paramref name="invitadoListo"/>, las del invitado salen deshabilitadas (fase 1).</summary>
        public static ContenidoInicio Inicio(VistaLan v, bool invitadoListo)
        {
            ContenidoInicio c = new ContenidoInicio();
            c.Crear = new BotonLan { Id = "LanCrear", Titulo = Textos.InicioCrearTitulo, Detalle = Textos.InicioCrearTexto, Accion = TipoAccion.Crear };
            c.Unirse = new BotonLan { Id = "LanUnirse", Titulo = Textos.InicioUnirseTitulo, Detalle = Textos.InicioUnirseTexto, Habilitado = invitadoListo };
            Reciente r = v.Recientes != null && v.Recientes.Count > 0 ? v.Recientes[0] : null;
            c.Volver = new BotonLan
            {
                Id = "LanVolver",
                Titulo = Textos.InicioVolverTitulo,
                Detalle = r == null ? Textos.RecientesVacio : Textos.VolverDetalle(r.NombreAnfitrion, r.Direccion, r.Prision),
                Accion = TipoAccion.VolverAEntrar,
                Habilitado = invitadoListo && r != null,
            };
            c.Nombre = new BotonLan
            {
                Id = "LanNombre",
                Titulo = Textos.InicioNombreTitulo,
                Lateral = Textos.InicioNombreCambiar,
                Detalle = v.Nombre,
                Habilitado = invitadoListo,
            };
            return c;
        }

        private static void Partir(string s, out string primera, out string resto)
        {
            primera = s;
            resto = null;
            if (string.IsNullOrEmpty(s)) return;
            int i = s.IndexOf(". ", StringComparison.Ordinal);
            if (i < 0) return;
            primera = s.Substring(0, i);
            resto = s.Substring(i + 2);
        }

        /// <summary>
        /// La red en corto para los botones pequeños de «otras direcciones» (lámina AnfitrionDenso): las VPN sin «· sirve
        /// desde cualquier casa» («Por tu VPN (ZeroTier)»); las demás enteras, porque su segunda parte es el aviso.
        /// </summary>
        public static string Corta(DireccionLocal d)
        {
            string e = d.Explicacion ?? string.Empty;
            int i = e.IndexOf(" · ", StringComparison.Ordinal);
            return d.EsVpn && i > 0 ? e.Substring(0, i) : e;
        }

        private static string DetalleDe(TipoAccion a)
        {
            switch (a)
            {
                case TipoAccion.ElegirPrision: return Textos.BotonElegirPrisionTexto;
                case TipoAccion.CopiarDireccion: return Textos.BotonCopiarTexto;
                case TipoAccion.CerrarPartida: return Textos.BotonCerrarTexto;
                case TipoAccion.BuscarOtraVez: return Textos.BotonBuscarTexto;
                default: return null;
            }
        }

        /// <summary>
        /// El panel del anfitrión. <paramref name="enGrande"/>: índice de la dirección que se dicta (0 = la de la VPN);
        /// <paramref name="verOtras"/>: si se enseñan las demás debajo.
        /// </summary>
        public static ContenidoAnfitrion Anfitrion(VistaLan v, int enGrande, bool verOtras)
        {
            ContenidoAnfitrion c = new ContenidoAnfitrion();
            string titulo = v.Titulo ?? string.Empty;
            int sep = titulo.LastIndexOf(" · ", StringComparison.Ordinal);
            c.Encabezado = sep < 0 ? titulo : titulo.Substring(0, sep);
            c.Estado = sep < 0 ? null : titulo.Substring(sep + 3);

            int n = v.Direcciones == null ? 0 : v.Direcciones.Count;
            int grande = n == 0 ? -1 : Math.Max(0, Math.Min(enGrande, n - 1));
            string primera, resto;
            Partir(v.Texto, out primera, out resto);
            c.Aviso = v.SinVpn || n == 0;
            if (grande >= 0)
            {
                DireccionLocal d = v.Direcciones[grande];
                c.Octetos = (d.Ip ?? string.Empty).Split('.');
                c.Puerto = v.PuertoEsElDeSiempre ? null : v.Puerto.ToString(System.Globalization.CultureInfo.InvariantCulture);
                // La de la VPN (o el aviso de Wi-Fi) sale del texto del estado; otra puesta en grande, de su red.
                c.Explicacion = grande == 0 ? primera : d.Explicacion;
                c.Aviso = grande == 0 ? c.Aviso : !d.EsVpn;
                if (c.Puerto != null)
                {
                    // Con otro puerto, se dicta también (EstadosAnfitrion.dc.html, 92 y 110).
                    if (c.Estado != null) c.Encabezado = Textos.DictaConPuerto;
                    c.Explicacion = Textos.ConPuerto(c.Explicacion, v.Puerto);
                }
            }
            else
            {
                c.Explicacion = primera;
            }
            c.Franja = resto;
            c.Mensaje = v.Mensaje;

            foreach (AccionVista a in v.Acciones)
            {
                if (a.Accion == TipoAccion.BuscarOtraVez)
                {
                    c.BuscarOtraVez = true;
                    continue;
                }
                c.Botones.Add(new BotonLan { Id = "Lan" + a.Accion, Titulo = a.Texto.ToUpperInvariant(), Detalle = DetalleDe(a.Accion), Accion = a.Accion });
            }

            // Lista de la derecha: «EN LA PARTIDA · n DE 4» con las filas como la lista de amigos del juego.
            int jugadores = Math.Max(1, v.Jugadores == null ? 0 : v.Jugadores.Count);
            bool enLaPartida = v.PasoTitulo != null && v.PasoTitulo.StartsWith(Textos.EnLaPartida, StringComparison.Ordinal);
            c.ListaTitulo = enLaPartida || v.PasoTitulo == null ? Textos.EnLaPartida : v.PasoTitulo;
            c.ListaCuenta = enLaPartida || v.PasoTitulo == null ? Textos.Cuenta(jugadores, v.Maximo) : null;
            if (v.Jugadores == null || v.Jugadores.Count == 0)
            {
                c.Filas.Add(new FilaJugadorLan { Nombre = v.Nombre, Estado = Textos.AnfitrionTu });
            }
            else
            {
                foreach (JugadorVista j in v.Jugadores)
                {
                    c.Filas.Add(new FilaJugadorLan
                    {
                        Nombre = j.Nombre,
                        Estado = j.EsTu ? Textos.AnfitrionTu : j.EstadoTexto,
                        Entrando = j.Estado == EstadoJugador.Entrando,
                    });
                }
            }
            if (v.PasoTexto == Textos.NadieAunTexto)
            {
                if (v.Visto == QuienLeVe.YaLeVen)
                {
                    c.NadieTitulo = Textos.YaLeVenTitulo(v.VistoPor);
                    c.NadieTexto = Textos.YaLeVenTexto;
                }
                else if (v.Visto == QuienLeVe.NadieLeVe)
                {
                    c.NadieTitulo = Textos.NadieLeVeTitulo;
                    c.NadieTexto = Textos.NadieLeVeTexto;
                }
                else
                {
                    Partir(v.PasoTexto, out c.NadieTitulo, out c.NadieTexto);
                    // En mayúsculas, como «AÚN NO TE VE NADIE» y «<NOMBRE> TE ESTÁ ESPERANDO» (revisión f2-3, V7).
                    if (c.NadieTitulo != null) c.NadieTitulo = c.NadieTitulo.ToUpperInvariant(); // invariante: el Mono del juego puede no traer la cultura es-ES
                }
            }
            else
            {
                while (c.Filas.Count < v.Maximo) c.Filas.Add(new FilaJugadorLan { Nombre = Textos.Libre, Libre = true });
            }
            if (!string.IsNullOrEmpty(v.Rechazado))
            {
                c.RechazadoIp = v.Rechazado;
                c.Rechazado = new BotonLan { Id = "LanRechazado", Titulo = Textos.RechazadoTitulo(v.Rechazado), Detalle = Textos.RechazadoTexto };
            }

            int otras = Math.Max(0, n - 1);
            c.Otras = new BotonLan
            {
                Id = "LanOtras",
                Titulo = Textos.OtrasDireccionesTitulo,
                Lateral = otras.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Detalle = verOtras && otras > 0 ? Textos.OtrasDireccionesVisibles : Textos.OtrasDireccionesTexto,
                Habilitado = otras > 0,
            };
            if (verOtras)
            {
                for (int i = 0; i < n; i++)
                {
                    if (i == grande) continue;
                    DireccionLocal d = v.Direcciones[i];
                    c.OtrasDirecciones.Add(new BotonLan { Id = "LanDir" + i, Titulo = d.Texto, Detalle = Corta(d) });
                }
            }
            return c;
        }
    }
}
