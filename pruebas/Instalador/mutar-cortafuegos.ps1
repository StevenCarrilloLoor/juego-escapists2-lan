# Mutación dirigida de la opción del cortafuegos: cada mutante cambia UNA cosa en una COPIA de distribucion\Instalador\*.cs,
# compila las pruebas contra esa copia y las corre sin el exe (las N50-N53 y N70-N71 se saltan). Las fuentes reales no se tocan.
# Ningún mutante puede lanzar el paso elevado de verdad: en el proceso de pruebas solo hay dobles (el 21 solo construye, no usa).
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File pruebas\Instalador\mutar-cortafuegos.ps1 [-Solo 07]
#   → una línea por mutante: MUERTO (y qué pruebas lo cazan) o VIVE. El 00 es el control: debe vivir con «Pruebas: 84, fallos: 0».
#   Trabaja en %TEMP%\escapistslan-mutantes-*; ≈1 min.
param([string]$Solo = '')
$ErrorActionPreference = 'Stop'
$proyecto = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path))
$base = Join-Path ([IO.Path]::GetTempPath()) ('escapistslan-mutantes-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory $base | Out-Null
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$M = 'MotorCortafuegos.cs'; $C = 'Cortafuegos.cs'; $K = 'Consola.cs'; $R = 'RegistroInstalacion.cs'; $T = 'Textos.cs'
$mutantes = @(
  @{ n='00 control: copia sin cambiar (debe vivir con 0 fallos y las 84 corridas)'; f=$M; a='public const int Hecho = 0;'; b='public const int Hecho = 0;' },
  @{ n='01 sin comprobar que la ruta esté escrita entera'; f=$M; a='if (!string.Equals(completa, exe, StringComparison.OrdinalIgnoreCase)) return false;'; b='' },
  @{ n='02 sin comprobar que la carpeta sea el juego'; f=$M; a='return BuscadorJuego.EsCarpetaDelJuego(Path.GetDirectoryName(completa));'; b='return true;' },
  @{ n='03 sin comprobar que el archivo sea TheEscapists2.exe'; f=$M; a='if (!string.Equals(Path.GetFileName(completa), Constantes.ExeJuego, StringComparison.OrdinalIgnoreCase)) return false;'; b='' },
  @{ n='04 sin mirar si es administrador'; f=$M; a='if (!entorno.Elevador.EsAdministrador()) return SinAdministrador;'; b='' },
  @{ n='05 la orden elevada no valida la ruta'; f=$M; a='if (!RutaDeExeValida(exe)) return RutaNoValida;'; b='' },
  @{ n='06 sin exigir «X:\» (red, dispositivo, relativa a la unidad)'; f=$M; a="if (exe.Length < 4 || !char.IsLetter(exe[0]) || exe[1] != ':' || exe[2] != '\\' || exe.IndexOf(':', 2) >= 0) return false;"; b='' },
  @{ n='07 bloqueos desactivados cuentan'; f=$C; a='bool tocaAlJuego = r.Direccion == Fw.Entrada && r.Activa && (r.Protocolo == Fw.Tcp || r.Protocolo == Fw.Cualquiera);'; b='bool tocaAlJuego = r.Direccion == Fw.Entrada && (r.Protocolo == Fw.Tcp || r.Protocolo == Fw.Cualquiera);' },
  @{ n='08 bloqueos de cualquier protocolo cuentan'; f=$C; a='bool tocaAlJuego = r.Direccion == Fw.Entrada && r.Activa && (r.Protocolo == Fw.Tcp || r.Protocolo == Fw.Cualquiera);'; b='bool tocaAlJuego = r.Direccion == Fw.Entrada && r.Activa;' },
  @{ n='09 bloqueos de salida cuentan'; f=$C; a='bool tocaAlJuego = r.Direccion == Fw.Entrada && r.Activa && (r.Protocolo == Fw.Tcp || r.Protocolo == Fw.Cualquiera);'; b='bool tocaAlJuego = r.Activa && (r.Protocolo == Fw.Tcp || r.Protocolo == Fw.Cualquiera);' },
  @{ n='10 reglas de otro exe cuentan'; f=$C; a='if (!deEsteExe) continue;'; b='' },
  @{ n='11 basta la red privada'; f=$C; a='(r.Perfiles & Fw.LasTres) != Fw.LasTres) p.Add(ProblemaRegla.NoTodasLasRedes);'; b='(r.Perfiles & Fw.Privada) == 0) p.Add(ProblemaRegla.NoTodasLasRedes);' },
  @{ n='12 desactivada vale'; f=$C; a='if (!r.Activa) p.Add(ProblemaRegla.Desactivada);'; b='' },
  @{ n='13 sin expandir variables de entorno'; f=$C; a='return Path.GetFullPath(expandir ? Environment.ExpandEnvironmentVariables(r) : r);'; b='return Path.GetFullPath(r);' },
  @{ n='14 rutas comparadas con mayúsculas'; f=$C; a='return na != null && nb != null && string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);'; b='return na != null && nb != null && string.Equals(na, nb, StringComparison.Ordinal);' },
  @{ n='15 la pregunta por defecto es sí'; f=$K; a='return respuesta != null && respuesta.Trim().ToLowerInvariant() == "s";'; b='return respuesta == null || respuesta.Trim().ToLowerInvariant() != "n";' },
  @{ n='16 --cortafuegos también quita los bloqueos sin preguntar'; f=$K; a="Preguntar(Textos.PreguntaQuitarBloqueos(e.Bloqueos.Count), entrada, salida);`n            if (!ponerRegla"; b="(siSinPreguntar || Preguntar(Textos.PreguntaQuitarBloqueos(e.Bloqueos.Count), entrada, salida));`n            if (!ponerRegla" },
  @{ n='17 quitar borra la regla aunque no la apuntara esta instalación'; f=$K; a='bool eraNuestra = antes != null && antes.CortafuegosRegla;'; b='bool eraNuestra = true;' },
  @{ n='18 comillas sin escapar en la línea de órdenes'; f=$C; a="sb.Append('\\', barras * 2 + 1);"; b="sb.Append('\\', barras);" },
  @{ n='19 barras finales sin doblar en la línea de órdenes'; f=$C; a="sb.Append('\\', barras * 2);"; b="sb.Append('\\', barras);" },
  @{ n='20 se cree el código del paso elevado sin volver a mirar'; f=$M; a='&& (!ponerRegla || despues.NuestraBien != null) && (!quitarBloqueos || despues.Bloqueos.Count == 0);'; b=';' },
  @{ n='21 se construye el cortafuegos de verdad si falta el doble'; f=$M; a='            this.entorno = entorno;'; b='            this.entorno = entorno; if (entorno.Cortafuegos == null) new CortafuegosWindows();' },
  @{ n='22 instalacion.json siempre con claves del cortafuegos'; f=$R; a='if (CortafuegosRegla || BloqueosQuitados.Count > 0)'; b='if (true)' },
  @{ n='23 no se apunta la regla puesta'; f=$M; a='if (reglaPuesta) reg.CortafuegosRegla = true;'; b='' },
  @{ n='24 abrir no quita nuestras reglas mal'; f=$M; a='if (r.Accion == Fw.Permitir && EstadoCortafuegos.Problemas(r).Count > 0) fw.Quitar(r);'; b='{ }' },
  @{ n='25 cerrar quita también las nuestras de otra carpeta'; f=$M; a='foreach (ReglaCortafuegos r in e.Nuestras) fw.Quitar(r);'; b='foreach (ReglaCortafuegos r in e.Nuestras) fw.Quitar(r); foreach (ReglaCortafuegos r in e.NuestrasDeOtroPrograma) fw.Quitar(r);' },
  @{ n='26 desbloquear quita más de lo detectado'; f=$M; a='foreach (ReglaCortafuegos r in e.Bloqueos)'; b='foreach (ReglaCortafuegos r in fw.ReglasDe(exe))' },
  @{ n='27 se ofrece aunque la instalación falle'; f=$K; a='if (r.Codigo == 0 && cortafuegos.Disponible)'; b='if (cortafuegos.Disponible)' },
  @{ n='28 --sin-cortafuegos no se respeta'; f=$K; a='else if (orden == "instalar" && !sinCortafuegos)'; b='else if (orden == "instalar")' },
  @{ n='29 la orden elevada acepta argumentos de más'; f=$M; a='if (args == null || args.Length != 3 || args[0] != Orden) return MalosArgumentos;'; b='if (args == null || args.Length < 3 || args[0] != Orden) return MalosArgumentos;' },
  @{ n='30 sin exigir el mod instalado para abrir'; f=$K; a='if (RegistroInstalacion.Cargar(carpeta) == null)'; b='if (false)' },
  @{ n='31 abrir quita una nuestra que bloquea sin el sí aparte'; f=$M; a='if (r.Accion == Fw.Permitir && EstadoCortafuegos.Problemas(r).Count > 0) fw.Quitar(r);'; b='if (EstadoCortafuegos.Problemas(r).Count > 0 && !e.Bloqueos.Contains(r)) fw.Quitar(r);' },
  @{ n='32 se dice «abierto» con bloqueos'; f=$M; a='r.Di(despues.Bloqueos.Count == 0 ? Textos.CortafuegosAbierto : Textos.ReglaPuestaPeroBloqueada);'; b='r.Di(Textos.CortafuegosAbierto);' },
  @{ n='33 quitar da por buena la regla quitada aunque el paso diera error'; f=$M; a='if (yaNoEsta && codigo.Value == OrdenElevada.Hecho)'; b='if (yaNoEsta)' },
  @{ n='34 «abierto por otras» aunque haya bloqueos'; f=$C; a='if (Error != null || Bloqueos.Count > 0) return false;'; b='if (Error != null) return false;' },
  @{ n='35 «abierto por otras» con solo la red privada'; f=$C; a='return (redes & (Fw.Privada | Fw.Publica)) == (Fw.Privada | Fw.Publica);'; b='return (redes & Fw.Privada) != 0;' },
  @{ n='36 se ofrece aunque otra regla ya deje pasar'; f=$C; a='get { return Error == null && (Bloqueos.Count > 0 || (NuestraBien == null && !AbiertoPorOtras)); }'; b='get { return Error == null && (Bloqueos.Count > 0 || NuestraBien == null); }' },
  @{ n='37 --cortafuegos no crea la nuestra si otra ya deja pasar'; f=$K; a='if (!e.HayQueOfrecer && !(siSinPreguntar && e.HaceFaltaRegla))'; b='if (!e.HayQueOfrecer)' },
  @{ n='38 «abierto por otras» exige también la red de dominio'; f=$C; a='return (redes & (Fw.Privada | Fw.Publica)) == (Fw.Privada | Fw.Publica);'; b='return (redes & Fw.LasTres) == Fw.LasTres;' },
  @{ n='39 S1: se acepta «%» en la ruta'; f=$M; a="'/', '%' }) >= 0) return false;"; b="'/' }) >= 0) return false;" },
  @{ n='40 S1: se expande también el exe validado'; f=$C; a='nb = Normalizar(exe, false);'; b='nb = Normalizar(exe, true);' },
  @{ n='41 S2: abrir quita reglas nuestras que bloquean'; f=$M; a='if (r.Accion == Fw.Permitir && EstadoCortafuegos.Problemas(r).Count > 0) fw.Quitar(r);'; b='if (EstadoCortafuegos.Problemas(r).Count > 0) fw.Quitar(r);' },
  @{ n='42 S3: «ya deja pasar» sin mirar puertos remotos'; f=$C; a='&& Todos(r.PuertosRemotos) && Todos(r.DireccionesLocales)'; b='&& Todos(r.DireccionesLocales)' },
  @{ n='43 S3: nuestra regla bien con puertos remotos acotados'; f=$C; a='if (!Todos(r.PuertosRemotos)) p.Add(ProblemaRegla.SoloAlgunosPuertosRemotos);'; b='' },
  @{ n='44 S3: sin mirar la lista de interfaces'; f=$C; a="&& string.IsNullOrEmpty(r.Interfaces);"; b=";" },
  @{ n='45 S3: sin mirar «solo si es segura» en «ya deja pasar»'; f=$C; a='&& Todos(r.Servicio) && r.MarcaSegura == 0 && string.IsNullOrEmpty(r.PaqueteApp);'; b='&& Todos(r.Servicio) && string.IsNullOrEmpty(r.PaqueteApp);' },
  @{ n='46 redes ilegibles (-1) cuentan como todas'; f=$C; a='&& !nuestra && sinAcotar && r.Perfiles >= 0)'; b='&& !nuestra && sinAcotar)' },
  @{ n='47 L2: «ya dejan entrar» con bloqueos al ofrecer'; f=$K; a='if (ponerRegla && e.OtrasQuePermiten.Count > 0 && !e.AbiertoPorOtras && e.Bloqueos.Count == 0)'; b='if (ponerRegla && e.OtrasQuePermiten.Count > 0 && !e.AbiertoPorOtras)' },
  @{ n='48 L2: decir no a abrir ya no ofrece quitar bloqueos'; f=$K; a='if (e.Bloqueos.Count == 0)'; b='if (true)' },
  @{ n='49 L2: comprobar sin «Windows está bloqueando el juego»'; f=$T; a='else if (e.Bloqueos.Count > 0)'; b='else if (false)' },
  @{ n='50 L3: se apunta como suya una regla nuestra que ya estaba'; f=$M; a='bool reglaPuesta = antes.NuestraBien == null && despues.NuestraBien != null;'; b='bool reglaPuesta = despues.NuestraBien != null;' },
  @{ n='51 L4: nuestras reglas mal cuentan como «otras»'; f=$C; a='&& !nuestra && sinAcotar && r.Perfiles >= 0)'; b='&& sinAcotar && r.Perfiles >= 0)' },
  @{ n='52 L5: con relectura fallida no se apunta la regla'; f=$M; a='if (ponerRegla && codigo.Value == OrdenElevada.Hecho)'; b='if (false)' },
  @{ n='53 L5: con el plazo agotado no se apunta la regla'; f=$M; a='if (ponerRegla) Apuntar(carpeta, r, carpetaDada, delegate(RegistroInstalacion reg) { reg.CortafuegosRegla = true; });'; b='' },
  @{ n='54 L5: «No he podido cambiar» aunque algo se hizo'; f=$M; a='if (codigo.Value != OrdenElevada.Hecho && !algoHecho) r.Di(Textos.FalloCortafuegos(codigo.Value));'; b='if (codigo.Value != OrdenElevada.Hecho) r.Di(Textos.FalloCortafuegos(codigo.Value));' },
  @{ n='55 L5: quitar con relectura fallida dice «sigue puesta»'; f=$M; a="ni «quitada» ni «sigue puesta» (L5).`n                r.Codigo = 2;`n                if (codigo.Value != OrdenElevada.Hecho) r.Di(Textos.FalloCortafuegos(codigo.Value));`n                r.Di(Textos.SinComprobarComoQuedo(despues.Error, carpetaDada));"; b="ni «quitada» ni «sigue puesta» (L5).`n                r.Codigo = 2;`n                if (codigo.Value != OrdenElevada.Hecho) r.Di(Textos.FalloCortafuegos(codigo.Value));`n                r.Di(Textos.ReglaSigue(false, carpetaDada));" },
  @{ n='56 L6: los bloqueos acotados cuentan como los del aviso'; f=$C; a='if (sinAcotar) e.Bloqueos.Add(r);'; b='if (true) e.Bloqueos.Add(r);' },
  @{ n='57 L6: comprobar no menciona los bloqueos acotados'; f=$T; a='if (e.BloqueosAcotados.Count > 0) l.Add("  " + BloqueosAcotados(e));'; b='' },
  @{ n='58 L7: se afirma que no la puso esta instalación'; f=$T; a='Queda una regla del cortafuegos de Windows con el nombre de este instalador («'; b='La regla del cortafuegos de Windows sigue puesta (no la puso esta instalación) («' },
  @{ n='59 S1: se pide el permiso con una ruta que el paso elevado rechazará'; f=$M; a="return r;`n            }`n            string accion"; b="}`n            {`n            }`n            string accion" },
  @{ n='60 S1: se anuncia el aviso de Windows aunque no vaya a salir'; f=$K; a='if (OrdenElevada.RutaDeExeValida(MotorCortafuegos.ExeDe(carpeta))) salida.WriteLine(Textos.AvisoPermiso);'; b='salida.WriteLine(Textos.AvisoPermiso);' }
)
$resumen = @()
foreach ($m in $mutantes) {
    if ($Solo -and -not $m.n.StartsWith($Solo)) { continue }
    $dir = Join-Path $base ('m' + $m.n.Substring(0, 2))
    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
    New-Item -ItemType Directory "$dir\src" | Out-Null
    Copy-Item (Join-Path $proyecto 'distribucion\Instalador\*.cs') "$dir\src"
    $ruta = Join-Path "$dir\src" $m.f
    $texto = [IO.File]::ReadAllText($ruta)
    $veces = ([regex]::Matches($texto, [regex]::Escape($m.a))).Count
    if ($veces -ne 1) { $resumen += "NO APLICADO ($veces veces)  $($m.n)"; continue }
    [IO.File]::WriteAllText($ruta, $texto.Replace($m.a, $m.b), (New-Object Text.UTF8Encoding $true))
    $fuentes = @(Get-ChildItem "$dir\src" -Filter *.cs | ForEach-Object { $_.FullName })
    $fuentes += @(Get-ChildItem (Join-Path $proyecto 'pruebas\Instalador') -Filter *.cs | ForEach-Object { $_.FullName })
    $exe = Join-Path $dir 'PruebasMutante.exe'
    $comp = & $csc /nologo /target:exe /main:PruebasInstalador.Programa /optimize+ /warn:4 /langversion:5 /utf8output /codepage:65001 `
        /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll "/out:$exe" @fuentes 2>&1
    if ($LASTEXITCODE -ne 0) { $resumen += "NO COMPILA  $($m.n): $($comp | Select-Object -First 2)"; continue }
    # Un exe que no existe: las pruebas del exe de verdad se saltan (no corren contra un exe sin mutar).
    $salida = & $exe --raiz $proyecto --exe (Join-Path $dir 'no-existe.exe') 2>&1
    $fallos = @($salida | Where-Object { $_ -match '^FALLO ' } | ForEach-Object { ($_ -split '\s+')[1] })
    $total = ($salida | Where-Object { $_ -match '^Pruebas: ' }) -join ''
    $estado = if ($fallos.Count -gt 0) { 'MUERTO' } else { 'VIVE  ' }
    $resumen += "$estado  $($m.n)  ->  $($fallos -join ' ')   [$total]"
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
}
Remove-Item $base -Recurse -Force -ErrorAction SilentlyContinue
$resumen
