# Mutación del menú del instalador (Guia.cs y sus textos): rompe una cosa cada vez en una copia de %TEMP%, compila las pruebas
# y pasa N85-N97. Un mutante VIVO pide una prueba nueva. No toca el proyecto. Unos 40 s, cuatro a la vez.
# Uso: python -I pruebas\Instalador\mutar-guia.py   → sale con el número de vivos.
import concurrent.futures as cf
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile

RAIZ = pathlib.Path(__file__).resolve().parents[2]
CSC = pathlib.Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework/v4.0.30319/csc.exe"
MUTANTES = [
    ("sin mutar", "Guia.cs", "", ""),
    ("con el juego abierto se ofrece cambiar", "Guia.cs", "if (d.JuegoAbierto)", "if (d.JuegoAbierto && false)"),
    ("solo se ofrece instalar desde cero", "Guia.cs", "d.Accion == Accion.InstalarTodo || d.Accion == Accion.PonerMod", "d.Accion == Accion.InstalarTodo"),
    ("jugar sin estar listo", "Guia.cs", "d.Accion == Accion.NadaQueHacer && entorno.AbrirJuego != null", "entorno.AbrirJuego != null"),
    ("quitar solo si está la DLL", "Guia.cs", "bool puesto = d.ModInstalado || d.Registro != null;", "bool puesto = d.ModInstalado;"),
    ("el permiso se ofrece siempre", "Guia.cs", "&& e.HayQueOfrecer)", ")"),
    ("el permiso que quedó no se ofrece quitar", "Guia.cs", "!puesto && e.Nuestras.Count > 0", "false"),
    ("quitar el permiso lo pone", "Guia.cs", "Consola.OrdenCortafuegos(donde, null, true,", "Consola.OrdenCortafuegos(donde, null, false,"),
    ("quitar sin preguntar", "Guia.cs", "if (!Consola.Preguntar(Textos.GuiaPreguntaQuitar, entrada, salida))", "if (!Consola.Preguntar(Textos.GuiaPreguntaQuitar, entrada, salida) && false)"),
    ("borra los ajustes sin decirlo", "Guia.cs", "Resultado r = motor.Quitar(carpeta, borrarAjustes);", "Resultado r = motor.Quitar(carpeta, true);"),
    ("pregunta por ajustes que no hay", "Guia.cs", "File.Exists(Path.Combine(carpeta, Constantes.RutaAjustes)) && ", ""),
    ("al quitar deja la regla", "Guia.cs", "if (r.Codigo == 0 && cortafuegos.Disponible) Consola", "if (false) Consola"),
    ("enseña cómo se juega aunque falle", "Guia.cs", "if (r.Codigo != 0) return;", ""),
    ("acepta un número de más", "Guia.cs", "n <= opciones.Count)", "n <= opciones.Count + 1)"),
    ("acepta el cero", "Guia.cs", "n >= 1 &&", "n >= 0 &&"),
    # «acepta una carpeta que no es» no está: es equivalente. El bucle del menú la vuelve a mirar (Diagnostico.EsElJuego) y dice lo mismo.
    ("no vale arrastrar el exe", "Guia.cs", "ruta = Path.GetDirectoryName(ruta);", ";"),
    ("otra carpeta no cambia", "Guia.cs", "if (otra != null) carpeta = otra;", ""),
    ("el modo menú se queda puesto", "Guia.cs", "Textos.EnGuia = false;", ""),
    ("el modo menú no se pone", "Guia.cs", "Textos.EnGuia = true;", ""),
    ("con varias copias elige la primera", "Guia.cs", "if (halladas.Count == 1) carpeta", "if (halladas.Count >= 1) carpeta"),
    ("parte palabras", "Guia.cs", "l.LastIndexOf(' ', ancho)", "ancho"),
    ("reparar y actualizar al revés", "Textos.cs", "if (d.ModInstalado) return d.ModAlDia;", "if (d.ModInstalado) return !d.ModAlDia;"),
    ("falta la DLL y dice instalar", "Textos.cs", "return d.Registro != null;\n        }\n\n        public static string GuiaBoton", "return false;\n        }\n\n        public static string GuiaBoton"),
]


def probar(i, tmp):
    nombre, archivo, viejo, nuevo = MUTANTES[i]
    d = tmp / f"m{i:02d}"
    shutil.copytree(RAIZ / "distribucion/Instalador", d / "i")
    if viejo:
        p = d / "i" / archivo
        s = p.read_text(encoding="utf-8")
        if s.count(viejo) != 1:
            return i, nombre, f"NO APLICADO ({s.count(viejo)} veces)"
        p.write_text(s.replace(viejo, nuevo), encoding="utf-8", newline="\n")
    exe = d / "p.exe"
    fuentes = [str(x) for x in list((d / "i").glob("*.cs")) + list((RAIZ / "pruebas/Instalador").glob("*.cs"))]
    c = subprocess.run([str(CSC), "/nologo", "/target:exe", "/main:PruebasInstalador.Programa", "/optimize+", "/langversion:5", "/codepage:65001",
                        "/r:System.dll", "/r:System.Core.dll", "/r:System.Web.Extensions.dll",
                        f"/resource:{RAIZ / 'distribucion/LICENCIAS-BepInEx.txt'},meta/licencias.txt", f"/out:{exe}", *fuentes], capture_output=True, text=True, errors="replace")
    if c.returncode:
        return i, nombre, "NO COMPILA " + c.stdout[-300:]
    fallos, hechas = [], 0
    for filtro in ("N8", "N9"):  # 18 pruebas: N80-N97
        try:
            r = subprocess.run([str(exe), filtro, "--raiz", str(RAIZ), "--exe", str(RAIZ / "distribucion/bin/Escapists-2-LAN-Instalar.exe")],
                               capture_output=True, text=True, errors="replace", timeout=60)
        except subprocess.TimeoutExpired:
            fallos.append("no termina")
            continue
        for l in r.stdout.splitlines():
            if l.startswith("OK "):
                hechas += 1
            elif l.startswith("FALLO"):
                fallos.append(l.split()[1])
        if r.returncode and not fallos:
            fallos.append(f"salida {r.returncode}")
    return i, nombre, (f"MUERTO por {', '.join(fallos)}" if fallos else f"VIVE ({hechas} pasan)")


def main():
    tmp = pathlib.Path(tempfile.mkdtemp(prefix="escapistslan-mutar-"))
    try:
        with cf.ThreadPoolExecutor(4) as ex:
            r = sorted(ex.map(lambda i: probar(i, tmp), range(len(MUTANTES))))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    for i, nombre, que in r:
        print(f"{i:02d} {nombre}: {que}")
    malos = sum(1 for i, _, que in r if i and not que.startswith("MUERTO")) + (0 if r[0][2].startswith("VIVE") else 1)
    print(f"Mutantes: {len(r) - 1}. Sin matar o sin aplicar: {malos}")
    return malos


sys.stdout.reconfigure(encoding="utf-8")
sys.exit(main())
