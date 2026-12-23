using System;
using System.Collections.Generic;
using System.IO;

namespace EscapistsLAN.Instalador
{
    /// <summary>Única puerta por la que el instalador escribe o borra en la carpeta del juego. Apunta cómo deshacer cada cosa
    /// que hace, para que un fallo a mitad deje la carpeta como estaba. Se niega a tocar steam_api.dll, el ejecutable del juego
    /// y todo TheEscapists2_Data, y cualquier ruta fuera de la carpeta del juego.</summary>
    public sealed class Diario
    {
        private readonly string carpeta;
        private readonly List<Action> deshacer = new List<Action>();

        /// <summary>Carpetas que creó esta ejecución (rutas completas), de fuera adentro.</summary>
        public readonly List<string> DirectoriosCreados = new List<string>();
        public readonly List<string> ErroresAlDeshacer = new List<string>();

        public Diario(string carpetaDelJuego)
        {
            carpeta = Path.GetFullPath(carpetaDelJuego).TrimEnd('\\');
        }

        /// <summary>Escribe un archivo (nuevo o en lugar de otro) de golpe: primero a un temporal y luego lo cambia de sitio.
        /// Si ya existía, guarda sus bytes y su fecha para restaurarlo. Con <paramref name="fechaUtc"/> le pone esa fecha.</summary>
        public void Escribir(string ruta, byte[] bytes, DateTime? fechaUtc)
        {
            string destino = Proteger(ruta);
            AsegurarDirectorio(Path.GetDirectoryName(destino));
            bool existia = File.Exists(destino);
            byte[] antes = null;
            DateTime fechaAntes = DateTime.MinValue;
            if (existia)
            {
                antes = File.ReadAllBytes(destino);
                fechaAntes = File.GetLastWriteTimeUtc(destino);
            }
            EscribirDeGolpe(destino, bytes);
            if (existia)
                deshacer.Add(delegate { EscribirDeGolpe(destino, antes); File.SetLastWriteTimeUtc(destino, fechaAntes); });
            else
                deshacer.Add(delegate { QuitarArchivo(destino); });
            if (fechaUtc.HasValue) File.SetLastWriteTimeUtc(destino, fechaUtc.Value);
        }

        /// <summary>Borra un archivo guardando antes sus bytes y su fecha. Si no existe, no hace nada.</summary>
        public void Borrar(string ruta)
        {
            string destino = Proteger(ruta);
            if (!File.Exists(destino)) return;
            byte[] bytes = File.ReadAllBytes(destino);
            DateTime fecha = File.GetLastWriteTimeUtc(destino);
            File.Delete(destino);
            deshacer.Add(delegate
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destino));
                EscribirDeGolpe(destino, bytes);
                File.SetLastWriteTimeUtc(destino, fecha);
            });
        }

        /// <summary>Borra una carpeta solo si está vacía. Devuelve si la borró.</summary>
        public bool BorrarDirectorioVacio(string ruta)
        {
            string destino = Proteger(ruta);
            if (!Directory.Exists(destino)) return false;
            if (Directory.GetFileSystemEntries(destino).Length > 0) return false;
            Directory.Delete(destino);
            deshacer.Add(delegate { Directory.CreateDirectory(destino); });
            return true;
        }

        /// <summary>Crea la carpeta y las que falten por encima; las que crea las apunta.</summary>
        public void AsegurarDirectorio(string ruta)
        {
            string dir = Proteger(ruta);
            if (Directory.Exists(dir) || string.Equals(dir, carpeta, StringComparison.OrdinalIgnoreCase)) return;
            AsegurarDirectorio(Path.GetDirectoryName(dir));
            Directory.CreateDirectory(dir);
            DirectoriosCreados.Add(dir);
            deshacer.Add(delegate { Directory.Delete(dir); });
        }

        /// <summary>Deshace todo lo hecho, de lo último a lo primero. Lo que no pueda deshacer lo deja en ErroresAlDeshacer.</summary>
        public void Revertir()
        {
            for (int i = deshacer.Count - 1; i >= 0; i--)
            {
                try
                {
                    deshacer[i]();
                }
                catch (Exception ex)
                {
                    ErroresAlDeshacer.Add(ex.Message);
                }
            }
            deshacer.Clear();
        }

        private string Proteger(string ruta)
        {
            string completa = Path.GetFullPath(ruta).TrimEnd('\\');
            if (!string.Equals(completa, carpeta, StringComparison.OrdinalIgnoreCase)
                && !completa.StartsWith(carpeta + "\\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Ruta fuera de la carpeta del juego: " + completa);
            string rel = completa.Substring(carpeta.Length).TrimStart('\\');
            if (string.Equals(rel, Constantes.SteamApi, StringComparison.OrdinalIgnoreCase)
                || string.Equals(rel, Constantes.ExeJuego, StringComparison.OrdinalIgnoreCase)
                || string.Equals(rel, Constantes.CarpetaDatos, StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith(Constantes.CarpetaDatos + "\\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("El instalador no toca esto: " + rel);
            return completa;
        }

        private static void EscribirDeGolpe(string destino, byte[] bytes)
        {
            string temporal = destino + ".escapistslan-nuevo";
            try
            {
                File.WriteAllBytes(temporal, bytes);
                if (File.Exists(destino)) File.Replace(temporal, destino, null);
                else File.Move(temporal, destino);
            }
            catch (Exception)
            {
                try { if (File.Exists(temporal)) File.Delete(temporal); } catch (Exception) { }
                throw;
            }
        }

        private static void QuitarArchivo(string destino)
        {
            if (!File.Exists(destino)) return;
            File.SetAttributes(destino, FileAttributes.Normal);
            File.Delete(destino);
        }
    }
}
