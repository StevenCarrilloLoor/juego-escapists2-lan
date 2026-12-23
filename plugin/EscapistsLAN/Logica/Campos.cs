// Lo que el invitado escribe en las pantallas «Unirse» y «Tu nombre», sin Unity (láminas Unirse.dc.html y Nombre.dc.html
// de docs\DISENO-PANEL.md). La interfaz solo traduce teclas y botones a estas órdenes y pinta lo que devuelven.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EscapistsLAN.Logica
{
    /// <summary>
    /// Las cuatro casillas de la dirección (y la del puerto): el punto se pone solo al completar tres números, un grupo
    /// no pasa de 255 y «Borrar» retrocede de casilla (DISENO-PANEL.md, «Campo del invitado»).
    /// </summary>
    public sealed class CampoDireccion
    {
        public const int MaximoPuerto = 5;
        private readonly List<string> grupos = new List<string> { string.Empty };
        private string puerto = string.Empty;

        public bool ConPuerto { get; private set; }
        public bool EnPuerto { get; private set; }
        /// <summary>Pulsó «Unirse» con algo a medias: el mensaje de debajo lo dice en rojo.</summary>
        public bool Intento { get; set; }

        public string[] Octetos
        {
            get
            {
                string[] o = new string[4];
                for (int i = 0; i < 4; i++) o[i] = i < grupos.Count ? grupos[i] : string.Empty;
                return o;
            }
        }

        public string Puerto { get { return puerto; } }
        /// <summary>Casilla activa: 0-3 los números, 4 el puerto.</summary>
        public int Foco { get { return EnPuerto ? 4 : grupos.Count - 1; } }
        public bool Completa { get { return grupos.Count == 4 && grupos[3].Length > 0; } }

        /// <summary>Lo que se manda a ModeloLan.Unirse: «a.b.c.d» o «a.b.c.d:puerto».</summary>
        public string Texto
        {
            get
            {
                string s = string.Join(".", grupos.ToArray());
                return ConPuerto && puerto.Length > 0 ? s + ":" + puerto : s;
            }
        }

        public void Digito(char d)
        {
            if (d < '0' || d > '9') return;
            Intento = false;
            if (EnPuerto)
            {
                if (puerto.Length < MaximoPuerto) puerto += d;
                return;
            }
            int n = grupos.Count - 1;
            string nuevo = grupos[n] + d;
            if (grupos[n].Length >= 3 || int.Parse(nuevo, CultureInfo.InvariantCulture) > 255) return;
            grupos[n] = nuevo;
            if (nuevo.Length == 3)
            {
                if (n < 3) grupos.Add(string.Empty);
                else if (ConPuerto) EnPuerto = true;
            }
        }

        public void Punto()
        {
            Intento = false;
            if (EnPuerto) return;
            int n = grupos.Count - 1;
            if (grupos[n].Length == 0) return;
            if (n < 3) grupos.Add(string.Empty);
            else if (ConPuerto) EnPuerto = true;
        }

        public void Borrar()
        {
            Intento = false;
            if (EnPuerto)
            {
                if (puerto.Length > 0) puerto = puerto.Substring(0, puerto.Length - 1);
                else EnPuerto = false;
                return;
            }
            int n = grupos.Count - 1;
            if (grupos[n].Length == 0 && n > 0)
            {
                grupos.RemoveAt(n);
                n--;
            }
            if (grupos[n].Length > 0) grupos[n] = grupos[n].Substring(0, grupos[n].Length - 1);
        }

        public void AlternarPuerto()
        {
            Intento = false;
            ConPuerto = !ConPuerto;
            puerto = string.Empty;
            EnPuerto = ConPuerto && Completa;
        }

        public void Vaciar()
        {
            grupos.Clear();
            grupos.Add(string.Empty);
            puerto = string.Empty;
            ConPuerto = false;
            EnPuerto = false;
            Intento = false;
        }

        /// <summary>
        /// Pone una dirección entera («100.64.1.2» o «100.64.1.2:5057»: la de un reciente o lo pegado). Se escribe cifra a
        /// cifra con las mismas reglas: lo que no son números, puntos o los dos puntos se ignora.
        /// </summary>
        public void Poner(string texto)
        {
            Vaciar();
            if (string.IsNullOrEmpty(texto)) return;
            string t = texto.Trim();
            int dos = t.IndexOf(':');
            string ip = dos >= 0 ? t.Substring(0, dos) : t;
            string p = dos >= 0 ? t.Substring(dos + 1) : null;
            string[] partes = ip.Split('.');
            for (int i = 0; i < partes.Length && i < 4; i++)
            {
                if (i > 0) Punto();
                foreach (char c in partes[i]) Digito(c);
            }
            if (!string.IsNullOrEmpty(p) && Completa)
            {
                AlternarPuerto();
                foreach (char c in p) Digito(c);
            }
            Intento = false;
        }
    }

    /// <summary>El nombre en la partida LAN escrito con el teclado en pantalla o el de verdad (16 como mucho: Nombres).</summary>
    public sealed class CampoNombre
    {
        private readonly StringBuilder texto = new StringBuilder();

        public bool Mayusculas { get; private set; }
        public string Texto { get { return texto.ToString(); } }
        public bool Vacio { get { return texto.ToString().Trim().Length == 0; } }

        public CampoNombre()
        {
            Mayusculas = true;
        }

        public void Poner(string s)
        {
            texto.Length = 0;
            if (s == null) return;
            foreach (char c in s) Letra(c, false);
        }

        /// <summary>Una tecla: con <paramref name="delTeclado"/> se respeta la tecla tal cual; las del teclado en pantalla siguen MAYÚS.</summary>
        public void Letra(char c, bool delTeclado)
        {
            if (texto.Length >= Nombres.Maximo || char.IsControl(c) || c == ',') return;
            if (!delTeclado && char.IsLetter(c)) c = Mayusculas ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c);
            texto.Append(c);
        }

        public void Espacio()
        {
            if (texto.Length > 0) Letra(' ', true);
        }

        public void Borrar()
        {
            if (texto.Length > 0) texto.Length--;
        }

        public void AlternarMayusculas()
        {
            Mayusculas = !Mayusculas;
        }
    }
}
