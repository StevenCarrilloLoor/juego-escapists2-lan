# Compila el instalador (distribucion\compilar.ps1) y sus pruebas (pruebas\Instalador\ + las fuentes de distribucion\Instalador\)
# y las ejecuta. Todo en carpetas falsas bajo %TEMP%: no toca el juego real ni sus guardados.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File pruebas\probar-instalador.ps1 [-Filtro N04] [-SoloCompilar] [-SinExe] [-BepInEx <carpeta>]
#   -BepInEx: la carpeta con BepInEx_win_x86_5.4.23.6.zip descomprimido (como en distribucion\compilar.ps1).
#   -SinExe: no compila el exe (las pruebas N50-N53 que lo usan se saltan si no hay uno ya compilado).
# Sale con 0 si todo pasa; si no, con el número de pruebas que fallan.
param(
    [string]$Filtro = '',
    [switch]$SoloCompilar,
    [switch]$SinExe,
    [string]$BepInEx = ''
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent $raiz
$exe = Join-Path $proyecto 'distribucion\bin\Escapists-2-LAN-Instalar.exe'

if (-not $SinExe) {
    $opciones = @{}
    if ($BepInEx) { $opciones.BepInEx = $BepInEx }
    & (Join-Path $proyecto 'distribucion\compilar.ps1') @opciones
    if (-not $?) { throw 'Falló la compilación del instalador (distribucion\compilar.ps1)' }
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$bin = Join-Path $raiz 'bin\instalador'
New-Item -ItemType Directory -Force $bin | Out-Null
$fuentes = @(Get-ChildItem (Join-Path $proyecto 'distribucion\Instalador') -Filter *.cs | ForEach-Object { $_.FullName })
$fuentes += @(Get-ChildItem (Join-Path $raiz 'Instalador') -Filter *.cs | ForEach-Object { $_.FullName })
# Las dos clases con Main (Consola y Programa): la de las pruebas manda.
& $csc /nologo /target:exe /main:PruebasInstalador.Programa /optimize+ /debug:pdbonly /warn:4 /warnaserror+ /langversion:5 /utf8output /codepage:65001 `
    /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll "/resource:$(Join-Path $proyecto 'distribucion\LICENCIAS-BepInEx.txt'),meta/licencias.txt" "/out:$(Join-Path $bin 'PruebasInstalador.exe')" @fuentes
if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación de las pruebas del instalador' }
Write-Host "Pruebas del instalador compiladas: $(Join-Path $bin 'PruebasInstalador.exe')"
if ($SoloCompilar) { exit 0 }

$argumentos = @('--raiz', $proyecto, '--exe', $exe)
if ($Filtro) { $argumentos += $Filtro }
& (Join-Path $bin 'PruebasInstalador.exe') @argumentos
exit $LASTEXITCODE
