// Pruebas unitarias: aritmética del intercambio de claves y lector/escritor del formato, contrastadas con
// System.Numerics y con las clases REALES del cliente (Protocol16 público; BigInteger y Diffie-Hellman internos, por reflexión).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using ExitGames.Client.Photon;
using ServidorLan.Cripto;
using ServidorLan.Gp;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using BigNum = System.Numerics.BigInteger;

namespace Conformidad
{
    internal static class PruebasUnitarias
    {
        public static void Registrar()
        {
            Programa.Registrar("U01 entero grande: vectores conocidos y Fermat en el primo Oakley", VectoresConocidos);
            Programa.Registrar("U02 entero grande: 400 ModPow frente a System.Numerics", FrenteASystemNumerics);
            Programa.Registrar("U03 entero grande: 150 ModPow frente al BigInteger del cliente", FrenteAlBigIntegerDelCliente);
            Programa.Registrar("U04 Diffie-Hellman frente a DiffieHellmanCryptoProvider del cliente", DhFrenteAlCliente);
            Programa.Registrar("U05 Diffie-Hellman: claves públicas no válidas se rechazan", DhRechazaClaves);
            Programa.Registrar("U06 lector: muestras del serializador real, longitud exacta y truncados", LectorMuestras);
            Programa.Registrar("U07 lector: diferencial con el deserializador real (mutaciones)", LectorDiferencial);
            Programa.Registrar("U08 lector: basura y entradas hostiles no lo tumban ni lo atascan", LectorBasura);
            Programa.Registrar("U09 escritor: el cliente real lee lo que escribe el servidor", EscritorLoLeeElCliente);
            Programa.Registrar("U10 peticiones del cliente real: LeerPeticion separa los parámetros", PeticionesDelCliente);
            Programa.Registrar("U11 propiedades en bruto: fusión, borrado con null y CAS", PropiedadesEnBruto);
        }

        // ------------------------------------------------------------------ aritmética

        private static EnteroGrande E(string hex)
        {
            if (hex.Length % 2 == 1) hex = "0" + hex;
            byte[] b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(hex.Substring(2 * i, 2), 16);
            return EnteroGrande.DesdeBytesBE(b);
        }

        private static EnteroGrande E(ulong v)
        {
            return E(v.ToString("X"));
        }

        private static void VectoresConocidos()
        {
            Afirmar.Igual("01BD", EnteroGrande.ModPow(E(4), E(13), E(497)).ToString(), "4^13 mod 497 = 445");
            Afirmar.Igual("17", EnteroGrande.ModPow(E(2), E(10), E(1001)).ToString(), "2^10 mod 1001 = 23");
            Afirmar.Igual("01", EnteroGrande.ModPow(E(12345), E(0), E(1001)).ToString(), "x^0 = 1");
            Afirmar.Igual("00", EnteroGrande.ModPow(E(0), E(5), E(1001)).ToString(), "0^5 = 0");
            Afirmar.Igual("00", EnteroGrande.ModPow(E(7), E(5), E(1)).ToString(), "mod 1 = 0");
            // 2^64 + 13 es primo; Fermat: a^(p-1) = 1 mod p.
            EnteroGrande p64 = E("1000000000000000D");
            Afirmar.Igual("01", EnteroGrande.ModPow(E(3), p64.Restar(EnteroGrande.Uno), p64).ToString(), "Fermat con 2^64+13");
            // El primo Oakley de 768 bits: g^(p-1) = 1 para g = 2, 22 y otro cualquiera.
            EnteroGrande p = CifradoCarga.Primo;
            Afirmar.Igual(768, p.Bits, "bits del primo Oakley");
            EnteroGrande pm1 = p.Restar(EnteroGrande.Uno);
            foreach (uint g in new uint[] { 2, 22, 123456789 })
            {
                Afirmar.Igual("01", EnteroGrande.ModPow(EnteroGrande.DesdeInt(g), pm1, p).ToString(), "Fermat con g=" + g + " en el primo Oakley");
            }
            // Bytes: sin ceros a la izquierda, y el cero es {0} (como BigInteger.GetBytes del cliente).
            Afirmar.BytesIguales(new byte[] { 1, 2 }, EnteroGrande.DesdeBytesBE(new byte[] { 0, 0, 0, 1, 2 }).ABytesBE(), "quita ceros a la izquierda");
            Afirmar.BytesIguales(new byte[] { 0 }, EnteroGrande.DesdeBytesBE(new byte[] { 0, 0 }).ABytesBE(), "el cero");
            Afirmar.BytesIguales(new byte[] { 0x80, 0, 0, 0, 0 }, EnteroGrande.DesdeBytesBE(new byte[] { 0x80, 0, 0, 0, 0 }).ABytesBE(), "alto con bit 7");
            Afirmar.Lanza<ArgumentException>(delegate { EnteroGrande.ModPow(E(2), E(3), E(1000)); }, "módulo par");
        }

        private static BigNum ANumerics(byte[] be)
        {
            byte[] le = new byte[be.Length + 1];
            for (int i = 0; i < be.Length; i++) le[i] = be[be.Length - 1 - i];
            return new BigNum(le);
        }

        private static byte[] DeNumerics(BigNum v)
        {
            if (v.IsZero) return new byte[] { 0 };
            byte[] le = v.ToByteArray();
            int n = le.Length;
            while (n > 1 && le[n - 1] == 0) n--;
            byte[] be = new byte[n];
            for (int i = 0; i < n; i++) be[i] = le[n - 1 - i];
            return be;
        }

        private static byte[] Aleatorios(Random r, int bits)
        {
            byte[] b = new byte[Math.Max(1, (bits + 7) / 8)];
            r.NextBytes(b);
            int sobra = b.Length * 8 - bits;
            if (sobra > 0 && sobra < 8) b[0] &= (byte)(0xFF >> sobra);
            return b;
        }

        private static void FrenteASystemNumerics()
        {
            Random r = new Random(20261127);
            int[] tamanos = { 3, 8, 31, 32, 33, 63, 64, 65, 127, 160, 255, 256, 511, 767, 768, 769, 1024, 1100 };
            for (int k = 0; k < 400; k++)
            {
                int bm = tamanos[k % tamanos.Length];
                byte[] m = Aleatorios(r, bm);
                m[m.Length - 1] |= 1; // impar
                if (bm > 8) m[0] |= (byte)(1 << ((bm - 1) % 8)); // bits justos
                BigNum nm = ANumerics(m);
                if (nm <= 1) continue;
                BigNum nb = ANumerics(Aleatorios(r, bm + 3)) % nm;
                BigNum ne = ANumerics(Aleatorios(r, r.Next(0, 800)));
                byte[] esperado = DeNumerics(BigNum.ModPow(nb, ne, nm));
                byte[] real = EnteroGrande.ModPow(EnteroGrande.DesdeBytesBE(DeNumerics(nb)), EnteroGrande.DesdeBytesBE(DeNumerics(ne)), EnteroGrande.DesdeBytesBE(m)).ABytesBE();
                Afirmar.BytesIguales(esperado, real, "caso " + k + " (" + bm + " bits)");
            }
        }

        private static readonly Assembly Cliente = typeof(PhotonPeer).Assembly;

        private static void FrenteAlBigIntegerDelCliente()
        {
            Type t = Cliente.GetType("Photon.SocketServer.Numeric.BigInteger", true);
            ConstructorInfo ctor = t.GetConstructor(BindingFlags.Public | BindingFlags.Instance, null, new Type[] { typeof(byte[]) }, null);
            MethodInfo modPow = t.GetMethod("ModPow", BindingFlags.Public | BindingFlags.Instance);
            MethodInfo bytes = t.GetMethod("GetBytes", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            Afirmar.Cierto(ctor != null && modPow != null && bytes != null, "no encuentro BigInteger(byte[]), ModPow o GetBytes en el cliente");
            byte[] primo = CifradoCarga.Primo.ABytesBE();
            object p = ctor.Invoke(new object[] { primo });
            Random r = new Random(77);
            for (int k = 0; k < 150; k++)
            {
                byte[] b = Aleatorios(r, 760);
                byte[] e = Aleatorios(r, k % 2 == 0 ? 160 : 767);
                object cb = ctor.Invoke(new object[] { b });
                object ce = ctor.Invoke(new object[] { e });
                byte[] esperado = (byte[])bytes.Invoke(modPow.Invoke(cb, new object[] { ce, p }), null);
                byte[] real = EnteroGrande.ModPow(EnteroGrande.DesdeBytesBE(b), EnteroGrande.DesdeBytesBE(e), CifradoCarga.Primo).ABytesBE();
                Afirmar.BytesIguales(esperado, real, "caso " + k);
            }
        }

        private static void DhFrenteAlCliente()
        {
            Type t = Cliente.GetType("Photon.SocketServer.Security.DiffieHellmanCryptoProvider", true);
            PropertyInfo pub = t.GetProperty("PublicKey");
            MethodInfo derivar = t.GetMethod("DeriveSharedKey");
            MethodInfo cifrar = t.GetMethod("Encrypt", new Type[] { typeof(byte[]) });
            MethodInfo descifrar = t.GetMethod("Decrypt", new Type[] { typeof(byte[]) });
            Random r = new Random(5);
            for (int k = 0; k < 25; k++)
            {
                object cliente = Activator.CreateInstance(t, true);
                byte[] pubCliente = (byte[])pub.GetValue(cliente, null);
                CifradoCarga.ParDh par = CifradoCarga.NuevoPar();
                CifradoCarga servidor = CifradoCarga.Derivar(par, pubCliente);
                Afirmar.Cierto(servidor != null, "el servidor rechazó una clave pública real del cliente");
                Afirmar.Cierto(par.ClavePublica.Length <= 96 && par.ClavePublica[0] != 0, "la clave pública del servidor debe ser big-endian mínima");
                derivar.Invoke(cliente, new object[] { par.ClavePublica });
                byte[] msg = new byte[r.Next(0, 3000)];
                r.NextBytes(msg);
                byte[] c1 = (byte[])cifrar.Invoke(cliente, new object[] { msg });
                Afirmar.BytesIguales(msg, servidor.Descifrar(c1, 0, c1.Length), "cliente cifra, servidor descifra (" + k + ")");
                byte[] c2 = servidor.Cifrar(msg, 0, msg.Length);
                Afirmar.BytesIguales(msg, (byte[])descifrar.Invoke(cliente, new object[] { c2 }), "servidor cifra, cliente descifra (" + k + ")");
                Afirmar.BytesIguales(c1, c2, "mismo texto cifrado en los dos lados (IV cero, misma clave)");
            }
        }

        private static void DhRechazaClaves()
        {
            CifradoCarga.ParDh par = CifradoCarga.NuevoPar();
            byte[] p = CifradoCarga.Primo.ABytesBE();
            byte[] pm1 = CifradoCarga.Primo.Restar(EnteroGrande.Uno).ABytesBE();
            Afirmar.Cierto(CifradoCarga.Derivar(par, null) == null, "null");
            Afirmar.Cierto(CifradoCarga.Derivar(par, new byte[0]) == null, "vacía");
            Afirmar.Cierto(CifradoCarga.Derivar(par, new byte[] { 0 }) == null, "0");
            Afirmar.Cierto(CifradoCarga.Derivar(par, new byte[] { 1 }) == null, "1");
            Afirmar.Cierto(CifradoCarga.Derivar(par, pm1) == null, "p-1");
            Afirmar.Cierto(CifradoCarga.Derivar(par, p) == null, "p");
            Afirmar.Cierto(CifradoCarga.Derivar(par, new byte[200]) == null, "demasiado larga");
            Afirmar.Cierto(CifradoCarga.Derivar(par, new byte[] { 2 }) != null, "2 sí vale");
        }

        // ------------------------------------------------------------------ lector

        /// <summary>Valores de todos los tipos que emite el cliente, incluidos los del juego.</summary>
        public static List<object> Muestras()
        {
            List<object> m = new List<object>();
            m.Add(null);
            m.Add((byte)7);
            m.Add(true);
            m.Add((short)-12345);
            m.Add(int.MinValue);
            m.Add(long.MaxValue);
            m.Add(3.5f);
            m.Add(-2.25);
            m.Add(string.Empty);
            m.Add("texto con ñ, tildes áé y 日本");
            m.Add(new string('x', 32767));
            m.Add(new byte[0]);
            m.Add(new byte[70000]);
            m.Add(new int[] { 1, -2, int.MaxValue });
            m.Add(new int[0]);
            m.Add(new string[] { "uno", "", "tres" });
            m.Add(new bool[] { true, false, true });
            m.Add(new float[] { 1f, 2f });
            m.Add(new double[] { 1.0 });
            m.Add(new long[] { 1L, 2L });
            m.Add(new short[] { 1, 2, 3 });
            m.Add(new byte[][] { new byte[] { 1 }, new byte[0], new byte[] { 2, 3 } });
            m.Add(new int[][] { new int[] { 1, 2 }, new int[] { 3 } });
            m.Add(new string[][] { new string[] { "a" }, new string[] { "b", "c" } });
            m.Add(new object[] { 1, "dos", null, new object[] { 3, (byte)4 }, new int[] { 5 } });
            m.Add(new object[0]);
            Hashtable h = new Hashtable();
            h[(byte)0] = 1001;
            h["clave"] = "valor";
            h[3] = new Hashtable { { (byte)1, new object[] { 1, 2 } } };
            h[(byte)250] = new string[] { "C0", "C1" };
            m.Add(h);
            m.Add(new Hashtable());
            m.Add(new Dictionary<string, object> { { "a", 1 }, { "b", null }, { "c", new int[] { 1 } } });
            m.Add(new Dictionary<byte, int> { { 1, 10 }, { 2, 20 } });
            m.Add(new Dictionary<object, object> { { 1, "x" }, { "y", 2.0 } });
            m.Add(new Dictionary<string, string[]> { { "k", new string[] { "v" } } });
            m.Add(new Hashtable[] { new Hashtable { { (byte)1, 2 } }, new Hashtable() });
            m.Add(new Vector3Falso(1, 2, 3));
            m.Add(new JugadorFalso(3));
            m.Add((ulong)ulong.MaxValue);
            m.Add(new Vector3Falso[] { new Vector3Falso(1, 2, 3) });
            m.Add(new Vector3Falso[0]);
            m.Add(TiposPropios.CargaRpc(3001, 1));
            m.Add(TiposPropios.CargaRpc(6002, 2));
            DatosGuardado d = new DatosGuardado();
            d.Bloque = new byte[30000];
            new Random(3).NextBytes(d.Bloque);
            m.Add(d);
            EventData ev = new EventData();
            ev.Code = 9;
            ev.Parameters = new Dictionary<byte, object> { { 245, "x" }, { 254, 2 } };
            m.Add(ev);
            OperationResponse resp = new OperationResponse();
            resp.OperationCode = 1;
            resp.Parameters = new Dictionary<byte, object> { { 1, 2 } };
            m.Add(resp);
            return m;
        }

        private static void LectorMuestras()
        {
            Protocol16 p16 = new Protocol16();
            int casos = 0;
            foreach (object o in Muestras())
            {
                byte[] b = p16.Serialize(o);
                int fin = LectorGp.SaltarConTipo(b, 0, b.Length, 1);
                Afirmar.Igual(b.Length, fin, "longitud de " + (o == null ? "null" : o.GetType().Name));
                // Cualquier prefijo propio es incompleto: debe dar FormatoGpException, nunca otra excepción.
                int paso = b.Length > 2000 ? b.Length / 500 : 1;
                for (int corte = 0; corte < b.Length; corte += paso)
                {
                    byte[] t = new byte[corte];
                    Buffer.BlockCopy(b, 0, t, 0, corte);
                    try
                    {
                        LectorGp.SaltarConTipo(t, 0, t.Length, 1);
                        throw new FalloPrueba("un prefijo de " + corte + "/" + b.Length + " bytes de " + o.GetType().Name + " se aceptó como completo");
                    }
                    catch (FormatoGpException)
                    {
                    }
                    casos++;
                }
            }
            Afirmar.Cierto(casos > 1000, "pocos truncados probados: " + casos);
        }

        private static void LectorDiferencial()
        {
            Protocol16 p16 = new Protocol16();
            Random r = new Random(42);
            byte[] codigosTipo = { 0x2A, 0x00, 0x44, 0x79, 0x6F, 0x62, 0x78, 0x7A, 0x6B, 0x66, 0x64, 0x68, 0x69, 0x6E, 0x6C, 0x73, 0x61, 0x63, 0x65, 0x71, 0x70, 0x01, 0xFF };
            int ambosBien = 0, soloPropio = 0, truncadas = 0, conocidos = 0, total = 0;
            foreach (object o in Muestras())
            {
                byte[] original = p16.Serialize(o);
                if (original.Length > 5000) continue;
                for (int k = 0; k < 300; k++)
                {
                    byte[] b = (byte[])original.Clone();
                    int veces = 1 + r.Next(3);
                    for (int v = 0; v < veces && b.Length > 0; v++)
                    {
                        int i = r.Next(b.Length);
                        switch (r.Next(4))
                        {
                            case 0: b[i] = (byte)r.Next(256); break;
                            case 1: b[i] = codigosTipo[r.Next(codigosTipo.Length)]; break;
                            case 2: b[i] ^= (byte)(1 << r.Next(8)); break;
                            default: b[i] = (byte)(r.Next(3)); break;
                        }
                    }
                    total++;
                    int posPropio = -1;
                    try
                    {
                        posPropio = LectorGp.SaltarConTipo(b, 0, b.Length, 1);
                    }
                    catch (FormatoGpException ex)
                    {
                        // Truncado: el cliente no falla, sigue leyendo «de más» con StreamBuffer.Read devolviendo 0 bytes y
                        // los búferes de su instancia con el último valor; con cuentas de 32767 eso reserva gigas (medido:
                        // 45 GB). No se compara: el lector propio rechaza, que es lo correcto para un servidor.
                        if (ex.Message.StartsWith("datos truncados"))
                        {
                            truncadas++;
                            continue;
                        }
                    }
                    int posCliente = -1;
                    try
                    {
                        StreamBuffer sb = new StreamBuffer(b);
                        Protocol16 limpio = new Protocol16(); // sin restos de memShort/memInteger de la vuelta anterior
                        limpio.Deserialize(sb, (byte)sb.ReadByte());
                        posCliente = (int)sb.Position;
                    }
                    catch (Exception)
                    {
                    }
                    if (posPropio >= 0 && posCliente >= 0)
                    {
                        if (posPropio != posCliente)
                        {
                            // Diferencia conocida: arreglo de arreglos con cuenta 0 (el deserializador del cliente lee uno de más).
                            if (ContieneArregloDeArreglosVacio(b, posPropio)) { conocidos++; continue; }
                            throw new FalloPrueba("los dos aceptan pero delimitan distinto: propio " + posPropio + ", cliente " + posCliente + " en " + BitConverter.ToString(b, 0, Math.Min(b.Length, 64)));
                        }
                        ambosBien++;
                    }
                    else if (posPropio >= 0)
                    {
                        soloPropio++; // el cliente falla al construir el objeto (tipo propio roto, clave repetida…): reenviar no cambia nada
                    }
                    else if (posCliente >= 0)
                    {
                        // El propio rechazó por algo que no es truncado (tipo desconocido, cuenta negativa) y el cliente lo leyó.
                        if (ContieneArregloDeArreglosVacio(b, b.Length)) { conocidos++; continue; }
                        throw new FalloPrueba("el lector propio rechaza algo que el cliente lee (" + posCliente + "/" + b.Length + "): " + BitConverter.ToString(b, 0, Math.Min(b.Length, 64)));
                    }
                }
            }
            Console.WriteLine("     U07: " + total + " mutaciones; ambos aceptan con la misma longitud " + ambosBien + "; solo el propio (el cliente no sabe construir el objeto) " + soloPropio + "; truncadas (no se comparan) " + truncadas + "; diferencia conocida 79-0-79 " + conocidos);
            Afirmar.Cierto(ambosBien > 1000, "pocas mutaciones aceptadas por los dos: " + ambosBien);
        }

        private static bool ContieneArregloDeArreglosVacio(byte[] b, int hasta)
        {
            for (int i = 0; i + 3 < Math.Min(b.Length, hasta + 4); i++)
            {
                if (b[i] == 0x79 && b[i + 1] == 0 && b[i + 2] == 0 && b[i + 3] == 0x79) return true;
            }
            return false;
        }

        private static void LectorBasura()
        {
            Random r = new Random(9);
            Stopwatch sw = Stopwatch.StartNew();
            for (int k = 0; k < 50000; k++)
            {
                byte[] b = new byte[r.Next(0, 80)];
                r.NextBytes(b);
                try
                {
                    LectorGp.SaltarConTipo(b, 0, b.Length, 1);
                    int pos = 0;
                    LectorGp.LeerTablaParametros(b, ref pos, b.Length);
                }
                catch (FormatoGpException)
                {
                }
            }
            sw.Stop();
            Afirmar.Cierto(sw.ElapsedMilliseconds < 5000, "50000 basuras tardaron " + sw.ElapsedMilliseconds + " ms");

            // Anidamiento hostil: 500 object[] de un elemento, uno dentro de otro.
            EscritorGp e = new EscritorGp(2000);
            for (int i = 0; i < 500; i++)
            {
                e.Byte(TipoGp.Objetos);
                e.Short(1);
            }
            e.ValorNulo();
            byte[] hondo = e.ToArray();
            Afirmar.Lanza<FormatoGpException>(delegate { LectorGp.SaltarConTipo(hondo, 0, hondo.Length, 1); }, "anidamiento de 500");

            // Arreglo de 32767 arreglos de 32767 nulos: no puede costar 10^9 vueltas.
            EscritorGp a = new EscritorGp(120000);
            a.Byte(TipoGp.Arreglo);
            a.Short(32767);
            a.Byte(TipoGp.Arreglo);
            for (int i = 0; i < 32767; i++)
            {
                a.Short(32767);
                a.Byte(TipoGp.Nulo);
            }
            byte[] ancho = a.ToArray();
            Stopwatch s2 = Stopwatch.StartNew();
            Afirmar.Igual(ancho.Length, LectorGp.SaltarConTipo(ancho, 0, ancho.Length, 1), "arreglo ancho de nulos");
            Afirmar.Cierto(s2.ElapsedMilliseconds < 500, "el arreglo ancho tardó " + s2.ElapsedMilliseconds + " ms");

            // Arreglo de 32767 diccionarios 2A→2A de 32767 entradas (miden 0): 64 KB que costaban 10^9 vueltas (revisión, 27-nov-2026).
            EscritorGp dd = new EscritorGp(70000);
            dd.Byte(TipoGp.Arreglo);
            dd.Short(32767);
            dd.Byte(TipoGp.Diccionario);
            dd.Byte(TipoGp.Nulo);
            dd.Byte(TipoGp.Nulo);
            for (int i = 0; i < 32767; i++) dd.Short(32767);
            byte[] dicc = dd.ToArray();
            Stopwatch s3 = Stopwatch.StartNew();
            Afirmar.Igual(dicc.Length, LectorGp.SaltarConTipo(dicc, 0, dicc.Length, 1), "arreglo de diccionarios vacíos");
            Afirmar.Cierto(s3.ElapsedMilliseconds < 500, "el arreglo de diccionarios tardó " + s3.ElapsedMilliseconds + " ms");

            // Cuentas negativas y longitudes absurdas.
            Afirmar.Lanza<FormatoGpException>(delegate { LectorGp.SaltarConTipo(new byte[] { 0x78, 0x7F, 0xFF, 0xFF, 0xFF, 1 }, 0, 6, 1); }, "byte[] de 2 GB");
            Afirmar.Lanza<FormatoGpException>(delegate { LectorGp.SaltarConTipo(new byte[] { 0x6E, 0x40, 0, 0, 0 }, 0, 5, 1); }, "int[] gigante");
            Afirmar.Lanza<FormatoGpException>(delegate { LectorGp.SaltarConTipo(new byte[] { 0x68, 0x80, 0x00 }, 0, 3, 1); }, "Hashtable con cuenta negativa");
            Afirmar.Lanza<FormatoGpException>(delegate { LectorGp.SaltarConTipo(new byte[] { 0x73, 0xFF, 0xFF }, 0, 3, 1); }, "cadena con longitud negativa");
            Afirmar.Lanza<FormatoGpException>(delegate { LectorGp.SaltarConTipo(new byte[] { 0x01 }, 0, 1, 1); }, "tipo desconocido");
        }

        // ------------------------------------------------------------------ escritor

        private static void EscritorLoLeeElCliente()
        {
            Protocol16 p16 = new Protocol16();
            object ints = p16.Deserialize(ValorGp.DeInts(new int[] { 1, 2, 3 }).Copiar());
            Afirmar.Cierto(ints is int[], "int[] debe llegar como int[] (cast de NetworkingPeer.cs:754)");
            Afirmar.IntsIguales(new int[] { 1, 2, 3 }, (int[])ints, "int[]");
            Afirmar.Cierto(p16.Deserialize(ValorGp.DeInts(new int[0]).Copiar()) is int[], "int[] vacío");
            object strs = p16.Deserialize(ValorGp.DeStrings(new string[] { "a", "ñ", "" }).Copiar());
            Afirmar.Cierto(strs is string[] && ((string[])strs)[1] == "ñ", "string[]");
            object bools = p16.Deserialize(ValorGp.DeBools(new bool[] { true, false }).Copiar());
            Afirmar.Cierto(bools is bool[] && ((bool[])bools)[0] && !((bool[])bools)[1], "bool[] (FindFriends: operationResponse[1] as bool[])");
            Afirmar.Igual("ñandú", (string)p16.Deserialize(ValorGp.DeString("ñandú").Copiar()), "string");
            Afirmar.Igual((byte)200, (byte)p16.Deserialize(ValorGp.DeByte(200).Copiar()), "byte");
            Afirmar.Igual(-5, (int)p16.Deserialize(ValorGp.DeInt(-5).Copiar()), "int");

            // Respuesta con mensaje de depuración (con su byte de tipo) y parámetros.
            EscritorGp props = new EscritorGp(32);
            props.CabeceraHashtable(1);
            props.ValorInt(2);
            props.CabeceraHashtable(1);
            props.ValorByte(255);
            props.ValorString("");
            ParametrosGp p = new ParametrosGp()
                .Poner(254, ValorGp.DeInt(2))
                .Poner(252, ValorGp.DeInts(new int[] { 1, 2 }))
                .Poner(249, ValorGp.De(props.ToArray()));
            byte[] cuerpo = MensajesGp.Respuesta(226, 32765, "la sala está llena", p);
            OperationResponse r = p16.DeserializeOperationResponse(new StreamBuffer(cuerpo));
            Afirmar.Igual((byte)226, r.OperationCode, "código");
            Afirmar.Igual((short)32765, r.ReturnCode, "retorno");
            Afirmar.Igual("la sala está llena", r.DebugMessage, "DebugMessage");
            Afirmar.Igual(2, (int)r[254], "254");
            Afirmar.IntsIguales(new int[] { 1, 2 }, (int[])r[252], "252");
            Hashtable actores = (Hashtable)r[249];
            Hashtable a2 = (Hashtable)actores[2];
            Afirmar.Igual("", (string)a2[(byte)255], "props del actor 2 con clave int");
            OperationResponse r0 = p16.DeserializeOperationResponse(new StreamBuffer(MensajesGp.Respuesta(230, 0, null, null)));
            Afirmar.Cierto(r0.DebugMessage == null && r0.Parameters.Count == 0, "respuesta vacía");

            byte[] ev = MensajesGp.Evento(255, new ParametrosGp().Poner(254, ValorGp.DeInt(1)).Poner(252, ValorGp.DeInts(new int[] { 1 })));
            EventData e = p16.DeserializeEventData(new StreamBuffer(ev));
            Afirmar.Igual((byte)255, e.Code, "código de evento");
            Afirmar.Igual(1, (int)e[254], "254 del evento");
        }

        private static void PeticionesDelCliente()
        {
            Protocol16 p16 = new Protocol16();
            Dictionary<byte, object> d = new Dictionary<byte, object>();
            d[244] = (byte)200;
            d[245] = TiposPropios.CargaRpc(1001, 7);
            d[247] = (byte)4;
            d[246] = (byte)1;
            d[240] = (byte)5;
            d[252] = new int[] { 2, 3 };
            StreamBuffer sb = new StreamBuffer(0);
            p16.SerializeOperationRequest(sb, 253, d, false);
            byte[] b = sb.ToArray();
            PeticionGp p = LectorGp.LeerPeticion(b, 0, b.Length);
            Afirmar.Igual((byte)253, p.Codigo, "código de operación");
            Afirmar.Igual(d.Count, p.Parametros.Count, "número de parámetros");
            foreach (KeyValuePair<byte, object> kv in d)
            {
                Afirmar.BytesIguales(p16.Serialize(kv.Value), p.Valor(kv.Key).Copiar(), "parámetro " + kv.Key);
            }
            Afirmar.Igual((byte)200, p.Byte(244, 0), "244");
            Afirmar.IntsIguales(new int[] { 2, 3 }, p.Ints(252), "252");
            Afirmar.Cierto(p.Valor(245).EsTipo(TipoGp.Hashtable), "245 es Hashtable");
        }

        private static void PropiedadesEnBruto()
        {
            Protocol16 p16 = new Protocol16();
            PropiedadesGp pr = new PropiedadesGp();
            Hashtable h = new Hashtable();
            h[(byte)253] = true;
            h["C0"] = 1;
            h["grande"] = new byte[1000];
            pr.Fusionar(ValorGp.De(p16.Serialize(h)).ComoHashtable());
            Afirmar.Igual(3, pr.Cuenta, "tres claves");
            Hashtable cambio = new Hashtable();
            cambio["C0"] = 2;
            cambio["grande"] = null;
            pr.Fusionar(ValorGp.De(p16.Serialize(cambio)).ComoHashtable());
            Afirmar.Igual(2, pr.Cuenta, "null borra");
            Hashtable leida = (Hashtable)p16.Deserialize(pr.ComoValor(null).Copiar());
            Afirmar.Igual(2, (int)leida["C0"], "C0 cambiado");
            Afirmar.Igual(true, (bool)leida[(byte)253], "253 intacto");
            Afirmar.Cierto(pr.CoincidenEsperadas(ValorGp.De(p16.Serialize(new Hashtable { { "C0", 2 } })).ComoHashtable()), "CAS que casa");
            Afirmar.Cierto(!pr.CoincidenEsperadas(ValorGp.De(p16.Serialize(new Hashtable { { "C0", 3 } })).ComoHashtable()), "CAS que no casa");
            Afirmar.Cierto(!pr.CoincidenEsperadas(ValorGp.De(p16.Serialize(new Hashtable { { "C0", (byte)2 } })).ComoHashtable()), "CAS con otro tipo no casa");
            Afirmar.Cierto(pr.CoincidenEsperadas(ValorGp.De(p16.Serialize(new Hashtable { { "nada", null } })).ComoHashtable()), "esperada null casa con «no existe»");
        }
    }
}
