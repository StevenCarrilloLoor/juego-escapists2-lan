// JSON mínimo (sin dependencias: el Mono de Unity 5.5 no trae ninguno) para ApiLan, que lee el laboratorio.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EscapistsLAN.Logica
{
    public static class Json
    {
        public static string Escribir(object o)
        {
            StringBuilder sb = new StringBuilder(512);
            Valor(sb, o, 0);
            return sb.ToString();
        }

        private static void Valor(StringBuilder sb, object o, int prof)
        {
            if (prof > 12) { sb.Append("\"…\""); return; }
            if (o == null) { sb.Append("null"); return; }
            if (o is string) { Cadena(sb, (string)o); return; }
            if (o is bool) { sb.Append((bool)o ? "true" : "false"); return; }
            if (o is Enum) { Cadena(sb, o.ToString()); return; }
            if (o is int || o is long || o is short || o is byte || o is uint || o is ulong)
            {
                sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture));
                return;
            }
            if (o is double || o is float)
            {
                double d = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            IDictionary dic = o as IDictionary;
            if (dic != null)
            {
                sb.Append('{');
                bool primero = true;
                foreach (DictionaryEntry e in dic)
                {
                    if (!primero) sb.Append(',');
                    primero = false;
                    Cadena(sb, Convert.ToString(e.Key, CultureInfo.InvariantCulture));
                    sb.Append(':');
                    Valor(sb, e.Value, prof + 1);
                }
                sb.Append('}');
                return;
            }
            IEnumerable lista = o as IEnumerable;
            if (lista != null)
            {
                sb.Append('[');
                bool primero = true;
                foreach (object x in lista)
                {
                    if (!primero) sb.Append(',');
                    primero = false;
                    Valor(sb, x, prof + 1);
                }
                sb.Append(']');
                return;
            }
            Cadena(sb, o.ToString());
        }

        private static void Cadena(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>La vista entera como diccionarios y listas (lo que pintaría la interfaz).</summary>
        public static Dictionary<string, object> DeVista(VistaLan v)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["version"] = v.Version;
            d["rol"] = v.Rol;
            d["modo_lan"] = v.ModoLanActivo;
            d["version_mod"] = v.VersionMod;
            d["nombre"] = v.Nombre;
            d["nombre_de_steam"] = v.NombreDeSteam;
            d["titulo"] = v.Titulo;
            d["texto"] = v.Texto;
            d["causa"] = v.Causa;
            List<object> acc = new List<object>();
            foreach (AccionVista a in v.Acciones) acc.Add(new Dictionary<string, object> { { "texto", a.Texto }, { "accion", a.Accion } });
            d["acciones"] = acc;
            d["anfitrion"] = v.Anfitrion;
            d["puerto"] = v.Puerto;
            d["puerto_de_siempre"] = v.PuertoEsElDeSiempre;
            d["puerto_que_fallo"] = v.PuertoQueFallo;
            List<object> dirs = new List<object>();
            foreach (DireccionLocal x in v.Direcciones)
                dirs.Add(new Dictionary<string, object> { { "texto", x.Texto }, { "red", x.Red }, { "nombre_red", x.NombreRed }, { "vpn", x.EsVpn }, { "explicacion", x.Explicacion } });
            d["direcciones"] = dirs;
            d["sin_vpn"] = v.SinVpn;
            d["partida_creada"] = v.PartidaCreada;
            d["en_prision"] = v.EnPrision;
            d["pidiendo_confirmar_cierre"] = v.PidiendoConfirmarCierre;
            d["invitados"] = v.InvitadosDentro;
            d["visto"] = v.Visto.ToString();
            d["visto_por"] = v.VistoPor;
            d["rechazado"] = v.Rechazado;
            d["pidiendo_permitir"] = v.PidiendoPermitir;
            d["en_menu"] = v.EnMenu;
            d["paso_titulo"] = v.PasoTitulo;
            d["paso_texto"] = v.PasoTexto;
            d["invitado"] = v.Invitado;
            d["direccion"] = v.Direccion;
            d["direccion_rara"] = v.DireccionRara;
            d["nombre_anfitrion"] = v.NombreAnfitrion;
            d["difiere_juego"] = v.DifiereJuego;
            d["difiere_mod"] = v.DifiereMod;
            d["version_juego_mia"] = v.VersionJuegoMia;
            d["version_juego_anfitrion"] = v.VersionJuegoAnfitrion;
            d["version_mod_anfitrion"] = v.VersionModAnfitrion;
            d["numero_jugador"] = v.NumeroJugador;
            d["jugadores_sala"] = v.JugadoresSala;
            d["maximo_sala"] = v.MaximoSala;
            List<object> salas = new List<object>();
            foreach (SalaVista s in v.SalasParaElegir)
                salas.Add(new Dictionary<string, object> { { "nombre", s.Nombre }, { "prision", s.Prision }, { "anfitrion", s.NombreAnfitrion }, { "jugadores", s.Jugadores }, { "maximo", s.Maximo } });
            d["salas_para_elegir"] = salas;
            d["prision"] = v.Prision;
            List<object> js = new List<object>();
            foreach (JugadorVista j in v.Jugadores)
                js.Add(new Dictionary<string, object> { { "nombre", j.Nombre }, { "estado", j.Estado }, { "tu", j.EsTu }, { "actor", j.Actor } });
            d["jugadores"] = js;
            d["maximo"] = v.Maximo;
            List<object> av = new List<object>();
            foreach (AvisoVista a in v.Avisos) av.Add(new Dictionary<string, object> { { "texto", a.Texto }, { "cuando", Math.Round(a.Cuando, 2) } });
            d["avisos"] = av;
            d["ultima_direccion"] = v.UltimaDireccion;
            List<object> rec = new List<object>();
            foreach (Reciente r in v.Recientes)
                rec.Add(new Dictionary<string, object> { { "direccion", r.Direccion }, { "anfitrion", r.NombreAnfitrion }, { "prision", r.Prision } });
            d["recientes"] = rec;
            d["mensaje"] = v.Mensaje;
            return d;
        }
    }
}
