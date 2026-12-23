// R7: las últimas direcciones que el servidor vio en un sitio (rechazos del filtro, consultas LAN de otros equipos), para que
// el anfitrión se entere. Acotada a Maximo entradas por dirección remota: un escáner que prueba miles de direcciones solo
// la hace rotar, y anotar cuesta como mucho Maximo comparaciones.
using System;
using System.Collections.Generic;
using System.Net;

namespace ServidorLan.Red
{
    internal sealed class Vistos
    {
        public const int Maximo = 8;

        private sealed class Vista
        {
            public IPAddress Remota;
            public IPAddress Local;
            public string Nombre;
            public long Veces;
            public int Ultima; // Environment.TickCount
        }

        private readonly List<Vista> lista = new List<Vista>(Maximo + 1); // la más reciente primero

        /// <summary>Anota una vez más a 'remota' (nombre = null deja el que tuviera). Seguro entre hilos.</summary>
        public void Anotar(IPAddress remota, IPAddress local, string nombre)
        {
            lock (lista)
            {
                Vista v = null;
                for (int i = 0; i < lista.Count; i++)
                {
                    if (object.Equals(lista[i].Remota, remota))
                    {
                        v = lista[i];
                        lista.RemoveAt(i);
                        break;
                    }
                }
                if (v == null)
                {
                    v = new Vista();
                    v.Remota = remota;
                    if (lista.Count >= Maximo) lista.RemoveAt(lista.Count - 1);
                }
                v.Local = local;
                if (nombre != null) v.Nombre = nombre;
                v.Veces++;
                v.Ultima = Environment.TickCount;
                lista.Insert(0, v);
            }
        }

        public List<DireccionVista> Foto()
        {
            List<DireccionVista> r = new List<DireccionVista>(Maximo);
            int ahora = Environment.TickCount;
            lock (lista)
            {
                for (int i = 0; i < lista.Count; i++)
                {
                    DireccionVista d = new DireccionVista();
                    d.Direccion = lista[i].Remota;
                    d.DireccionLocal = lista[i].Local;
                    d.Nombre = lista[i].Nombre;
                    d.Veces = lista[i].Veces;
                    d.HaceMs = unchecked((uint)(ahora - lista[i].Ultima));
                    r.Add(d);
                }
            }
            return r;
        }
    }
}
