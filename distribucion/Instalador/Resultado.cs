using System.Collections.Generic;

namespace EscapistsLAN.Instalador
{
    /// <summary>Lo que devuelve cada orden: el código de salida (0 hecho, 1 no se hizo nada, 2 falló y se deshizo) y las
    /// líneas que ve el jugador (ya en español, de la clase Textos).</summary>
    public sealed class Resultado
    {
        public int Codigo;
        public readonly List<string> Lineas = new List<string>();

        public void Di(string linea)
        {
            Lineas.Add(linea);
        }

        public string Texto()
        {
            return string.Join("\r\n", Lineas.ToArray());
        }
    }

    /// <summary>Qué BepInEx hay en la carpeta del juego.</summary>
    public enum TipoBepInEx
    {
        Ninguno,
        Nuestro,        // exactamente el que trae este instalador (mismas huellas)
        NuestroIncompleto, // el que puso este instalador, sin algún archivo (un antivirus) y sin nada cambiado: se repone
        Otro5x32,       // otro BepInEx 5.x de 32 bits: se usa el suyo
        De64Bits,       // winhttp.dll de 64 bits: no sirve con este juego
        Version6,       // BepInEx 6.x: este mod es para 5.x
        OtroCargador,   // winhttp.dll sin BepInEx\core (o al revés), o restos: no se sabe qué es
        NoReconocido    // archivos ilegibles o que no son lo que dicen ser
    }

    public sealed class InfoBepInEx
    {
        public TipoBepInEx Tipo;
        public string Version;   // «5.4.23.6», o null si no se pudo leer
        public string Detalle;   // frase corta para el caso OtroCargador / NoReconocido
    }

    /// <summary>Lo que haría «instalar» en esta carpeta.</summary>
    public enum Accion
    {
        InstalarTodo,    // no hay BepInEx: se pone BepInEx, el cfg y el mod
        PonerMod,        // BepInEx ya vale: solo cfg, mod o registro
        NadaQueHacer,    // ya está todo
        NoSePuede        // carpeta que no es el juego, o BepInEx incompatible
    }

    /// <summary>Todo lo que se lee de la carpeta antes de decidir. Se calcula sin escribir nada.</summary>
    public sealed class Diagnostico
    {
        public string Carpeta;
        public bool EsElJuego;
        public bool JuegoAbierto;
        public InfoBepInEx BepInEx = new InfoBepInEx();
        public RegistroInstalacion Registro;      // null si no hay instalacion.json o no se entiende
        public bool ModInstalado;
        public bool ModAlDia;                     // su huella es la del mod que trae este instalador
        public string VersionModInstalada;        // null si no se sabe
        public bool CfgExiste;
        public bool CfgTieneEntrada;              // las tres claves de [Preloader.Entrypoint] con su valor
        public bool HayQueTocarCfg;
        public bool HayQueTocarMod;
        public bool FaltaRegistro;
        public Accion Accion;
        public string MotivoRechazo;              // solo con Accion.NoSePuede
    }
}
