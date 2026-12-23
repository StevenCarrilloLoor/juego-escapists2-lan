// Lector del formato GpBinaryV16 que solo delimita valores (no los convierte en objetos .NET).
// El algoritmo de salto sigue las funciones Deserialize* del cliente (Protocol16.cs:773-1126),
// con una excepción documentada en SERVIDOR.md: un arreglo de arreglos con cuenta 0 no lleva
// subarreglos (así lo escribe el serializador del cliente; su deserializador leería uno de más).
using System.Collections.Generic;

namespace ServidorLan.Gp
{
    /// <summary>Una petición de operación ya descifrada: código + parámetros como bytes opacos.</summary>
    internal sealed class PeticionGp
    {
        public byte Codigo;
        public Dictionary<byte, ValorGp> Parametros;

        public bool Tiene(byte clave)
        {
            ValorGp v;
            return Parametros.TryGetValue(clave, out v) && v.Existe;
        }

        public ValorGp Valor(byte clave)
        {
            ValorGp v;
            Parametros.TryGetValue(clave, out v);
            return v;
        }

        /// <summary>Cadena o null si el parámetro no viene, es nulo o es de otro tipo.</summary>
        public string Cadena(byte clave)
        {
            ValorGp v = Valor(clave);
            if (!v.EsTipo(TipoGp.String)) return null;
            return v.ComoString();
        }

        public byte Byte(byte clave, byte porDefecto)
        {
            ValorGp v = Valor(clave);
            if (!v.EsTipo(TipoGp.Byte)) return porDefecto;
            return v.ComoByte();
        }

        public bool Bool(byte clave, bool porDefecto)
        {
            ValorGp v = Valor(clave);
            if (!v.EsTipo(TipoGp.Bool)) return porDefecto;
            return v.ComoBool();
        }

        public int Int(byte clave, int porDefecto)
        {
            ValorGp v = Valor(clave);
            if (!v.EsTipo(TipoGp.Int)) return porDefecto;
            return v.ComoInt();
        }

        public int[] Ints(byte clave)
        {
            ValorGp v = Valor(clave);
            if (!v.Existe || v.EsNulo) return null;
            return v.ComoInts();
        }

        public string[] Cadenas(byte clave)
        {
            ValorGp v = Valor(clave);
            if (!v.Existe || v.EsNulo) return null;
            return v.ComoStrings();
        }

        public byte[] Bytes(byte clave)
        {
            ValorGp v = Valor(clave);
            if (!v.EsTipo(TipoGp.Bytes)) return null;
            return v.ComoBytes();
        }

        public List<EntradaGp> Hashtable(byte clave)
        {
            ValorGp v = Valor(clave);
            if (!v.EsTipo(TipoGp.Hashtable)) return null;
            return v.ComoHashtable();
        }
    }

    internal static class LectorGp
    {
        /// <summary>Anidamiento máximo de valores: evita desbordar la pila con datos hostiles. El juego no pasa de ~10.</summary>
        public const int ProfundidadMaxima = 128;

        public static int LeerShort(byte[] b, int pos)
        {
            return (short)((b[pos] << 8) | b[pos + 1]);
        }

        public static int LeerInt(byte[] b, int pos)
        {
            return (b[pos] << 24) | (b[pos + 1] << 16) | (b[pos + 2] << 8) | b[pos + 3];
        }

        private static void Necesita(int pos, long n, int fin)
        {
            if (n < 0 || pos + n > fin) throw new FormatoGpException("datos truncados (faltan " + (pos + n - fin) + " bytes)");
        }

        private static int Cuenta16(byte[] b, ref int pos, int fin)
        {
            Necesita(pos, 2, fin);
            int n = LeerShort(b, pos);
            pos += 2;
            if (n < 0) throw new FormatoGpException("cuenta negativa: " + n);
            return n;
        }

        private static int Cuenta32(byte[] b, ref int pos, int fin)
        {
            Necesita(pos, 4, fin);
            int n = LeerInt(b, pos);
            pos += 4;
            if (n < 0) throw new FormatoGpException("longitud negativa: " + n);
            return n;
        }

        /// <summary>Tamaño fijo del cuerpo de un tipo, o -1 si es variable.</summary>
        private static int TamanoFijo(byte tipo)
        {
            switch (tipo)
            {
                case TipoGp.Nulo:
                case TipoGp.Desconocido:
                    return 0;
                case TipoGp.Byte:
                case TipoGp.Bool:
                    return 1;
                case TipoGp.Short:
                    return 2;
                case TipoGp.Int:
                case TipoGp.Float:
                    return 4;
                case TipoGp.Long:
                case TipoGp.Double:
                    return 8;
                default:
                    return -1;
            }
        }

        /// <summary>Salta un valor que empieza por su byte de tipo. Devuelve la posición siguiente.</summary>
        public static int SaltarConTipo(byte[] b, int pos, int fin, int prof)
        {
            Necesita(pos, 1, fin);
            byte tipo = b[pos];
            return SaltarSinTipo(b, pos + 1, fin, tipo, prof);
        }

        /// <summary>Salta el cuerpo de un valor del tipo dado (sin byte de tipo delante).</summary>
        public static int SaltarSinTipo(byte[] b, int pos, int fin, byte tipo, int prof)
        {
            if (prof > ProfundidadMaxima) throw new FormatoGpException("anidamiento excesivo");
            int fijo = TamanoFijo(tipo);
            if (fijo >= 0)
            {
                Necesita(pos, fijo, fin);
                return pos + fijo;
            }
            int n;
            switch (tipo)
            {
                case TipoGp.String:
                    n = Cuenta16(b, ref pos, fin);
                    Necesita(pos, n, fin);
                    return pos + n;
                case TipoGp.Bytes:
                    n = Cuenta32(b, ref pos, fin);
                    Necesita(pos, n, fin);
                    return pos + n;
                case TipoGp.Ints:
                    n = Cuenta32(b, ref pos, fin);
                    Necesita(pos, 4L * n, fin);
                    return pos + 4 * n;
                case TipoGp.Strings:
                    n = Cuenta16(b, ref pos, fin);
                    for (int i = 0; i < n; i++) pos = SaltarSinTipo(b, pos, fin, TipoGp.String, prof + 1);
                    return pos;
                case TipoGp.Objetos:
                    n = Cuenta16(b, ref pos, fin);
                    for (int i = 0; i < n; i++) pos = SaltarConTipo(b, pos, fin, prof + 1);
                    return pos;
                case TipoGp.Hashtable:
                    n = Cuenta16(b, ref pos, fin);
                    for (int i = 0; i < n; i++)
                    {
                        pos = SaltarConTipo(b, pos, fin, prof + 1);
                        pos = SaltarConTipo(b, pos, fin, prof + 1);
                    }
                    return pos;
                case TipoGp.Diccionario:
                    return SaltarDiccionario(b, pos, fin, prof);
                case TipoGp.Propio:
                    Necesita(pos, 1, fin);
                    pos += 1; // código del tipo propio
                    n = Cuenta16(b, ref pos, fin);
                    Necesita(pos, n, fin);
                    return pos + n;
                case TipoGp.Arreglo:
                    return SaltarArreglo(b, pos, fin, prof);
                case TipoGp.EventData:
                case TipoGp.Peticion:
                    Necesita(pos, 1, fin);
                    return SaltarTabla(b, pos + 1, fin, prof + 1);
                case TipoGp.Respuesta:
                    Necesita(pos, 3, fin);
                    pos += 3; // código + short de retorno
                    pos = SaltarConTipo(b, pos, fin, prof + 1); // mensaje de depuración
                    return SaltarTabla(b, pos, fin, prof + 1);
                default:
                    throw new FormatoGpException("tipo desconocido 0x" + tipo.ToString("X2") + " en la posición " + (pos - 1));
            }
        }

        /// <summary>
        /// Cuenta de un diccionario: el cliente la usa en un for sin validarla, así que una negativa
        /// equivale a cero entradas (Protocol16.cs:1060, 1087). Se imita para delimitar igual que él.
        /// </summary>
        private static int CuentaDiccionario(byte[] b, ref int pos, int fin)
        {
            Necesita(pos, 2, fin);
            int n = LeerShort(b, pos);
            pos += 2;
            return n < 0 ? 0 : n;
        }

        private static int SaltarDiccionario(byte[] b, int pos, int fin, int prof)
        {
            Necesita(pos, 2, fin);
            byte tk = b[pos];
            byte tv = b[pos + 1];
            pos += 2;
            int n = CuentaDiccionario(b, ref pos, fin);
            bool claveConTipo = tk == TipoGp.Desconocido || tk == TipoGp.Nulo;
            bool valorConTipo = tv == TipoGp.Desconocido || tv == TipoGp.Nulo;
            for (int i = 0; i < n; i++)
            {
                pos = claveConTipo ? SaltarConTipo(b, pos, fin, prof + 1) : SaltarSinTipo(b, pos, fin, tk, prof + 1);
                pos = valorConTipo ? SaltarConTipo(b, pos, fin, prof + 1) : SaltarSinTipo(b, pos, fin, tv, prof + 1);
            }
            return pos;
        }

        private static int SaltarArreglo(byte[] b, int pos, int fin, int prof)
        {
            if (prof > ProfundidadMaxima) throw new FormatoGpException("anidamiento excesivo");
            int n = Cuenta16(b, ref pos, fin);
            Necesita(pos, 1, fin);
            byte te = b[pos];
            pos += 1;
            int fijo = TamanoFijo(te);
            if (fijo >= 0)
            {
                Necesita(pos, (long)fijo * n, fin);
                return pos + fijo * n;
            }
            switch (te)
            {
                case TipoGp.Arreglo:
                    for (int i = 0; i < n; i++) pos = SaltarArreglo(b, pos, fin, prof + 1);
                    return pos;
                case TipoGp.Bytes:
                    for (int i = 0; i < n; i++)
                    {
                        int m = Cuenta32(b, ref pos, fin);
                        Necesita(pos, m, fin);
                        pos += m;
                    }
                    return pos;
                case TipoGp.Propio:
                    Necesita(pos, 1, fin);
                    pos += 1; // código del tipo propio, uno para todo el arreglo
                    for (int i = 0; i < n; i++)
                    {
                        int m = Cuenta16(b, ref pos, fin);
                        Necesita(pos, m, fin);
                        pos += m;
                    }
                    return pos;
                case TipoGp.Diccionario:
                    {
                        // DeserializeDictionaryArray: tipos de clave y valor una vez; aquí solo 0 lleva tipo por entrada.
                        Necesita(pos, 2, fin);
                        byte tk = b[pos];
                        byte tv = b[pos + 1];
                        pos += 2;
                        // Clave y valor de tamaño fijo (p. ej. 2A/2A, que miden 0): se calcula sin recorrer, o
                        // 32767 × 32767 entradas vacías serían 10^9 vueltas con 64 KB de datos.
                        int fk = tk == TipoGp.Desconocido ? -1 : TamanoFijo(tk);
                        int fv = tv == TipoGp.Desconocido ? -1 : TamanoFijo(tv);
                        for (int i = 0; i < n; i++)
                        {
                            int m = CuentaDiccionario(b, ref pos, fin);
                            if (fk >= 0 && fv >= 0)
                            {
                                Necesita(pos, (long)m * (fk + fv), fin);
                                pos += m * (fk + fv);
                                continue;
                            }
                            for (int j = 0; j < m; j++)
                            {
                                pos = tk == TipoGp.Desconocido ? SaltarConTipo(b, pos, fin, prof + 1) : SaltarSinTipo(b, pos, fin, tk, prof + 1);
                                pos = tv == TipoGp.Desconocido ? SaltarConTipo(b, pos, fin, prof + 1) : SaltarSinTipo(b, pos, fin, tv, prof + 1);
                            }
                        }
                        return pos;
                    }
                default:
                    for (int i = 0; i < n; i++) pos = SaltarSinTipo(b, pos, fin, te, prof + 1);
                    return pos;
            }
        }

        private static int SaltarTabla(byte[] b, int pos, int fin, int prof)
        {
            int n = Cuenta16(b, ref pos, fin);
            for (int i = 0; i < n; i++)
            {
                Necesita(pos, 1, fin);
                pos = SaltarConTipo(b, pos + 1, fin, prof);
            }
            return pos;
        }

        /// <summary>Tabla de parámetros: short n + n × (clave byte + valor con tipo). Una clave repetida: gana la última, como en el cliente.</summary>
        public static Dictionary<byte, ValorGp> LeerTablaParametros(byte[] b, ref int pos, int fin)
        {
            int n = Cuenta16(b, ref pos, fin);
            Dictionary<byte, ValorGp> r = new Dictionary<byte, ValorGp>(n);
            for (int i = 0; i < n; i++)
            {
                Necesita(pos, 1, fin);
                byte clave = b[pos];
                int ini = pos + 1;
                pos = SaltarConTipo(b, ini, fin, 1);
                r[clave] = new ValorGp(b, ini, pos - ini);
            }
            return r;
        }

        /// <summary>Petición: código de operación + tabla. Los bytes sobrantes al final se ignoran, como hace el cliente.</summary>
        public static PeticionGp LeerPeticion(byte[] b, int inicio, int fin)
        {
            Necesita(inicio, 1, fin);
            PeticionGp p = new PeticionGp();
            p.Codigo = b[inicio];
            int pos = inicio + 1;
            p.Parametros = LeerTablaParametros(b, ref pos, fin);
            return p;
        }

        /// <summary>Valor completo con tipo que ocupa todo el búfer, comprobando que no sobra ni falta nada.</summary>
        public static ValorGp LeerValorCompleto(byte[] b)
        {
            int fin = SaltarConTipo(b, 0, b.Length, 1);
            if (fin != b.Length) throw new FormatoGpException("sobran " + (b.Length - fin) + " bytes tras el valor");
            return ValorGp.De(b);
        }
    }
}
