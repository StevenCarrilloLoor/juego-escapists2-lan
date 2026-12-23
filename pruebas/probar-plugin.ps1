# Compila la lógica del plugin (plugin\EscapistsLAN\Logica\) con sus pruebas sin juego (pruebas\Plugin\) y las ejecuta.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File pruebas\probar-plugin.ps1 [-Filtro P12] [-SoloCompilar]
# Sale con 0 si todo pasa; si no, con el número de pruebas que fallan. Sin red, sin reloj real, sin Unity (~3 s).
# Compila antes el servidor y el plugin entero: P32 lee plugin\bin\EscapistsLAN.dll con Mono.Cecil (el de BepInEx).
param(
    [string]$Filtro = '',
    [switch]$SoloCompilar,
    [string]$Managed = 'D:\SteamLibrary\steamapps\common\The Escapists 2\TheEscapists2_Data\Managed',
    [string]$BepInEx = 'D:\EscapistsLaboratorio\descargas\bepinex\BepInEx\core'
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent $raiz
$servidor = Join-Path $proyecto 'servidor'

& (Join-Path $servidor 'compilar.ps1') -Managed $Managed
if (-not $?) { throw 'Falló la compilación del servidor' }
& (Join-Path $proyecto 'plugin\compilar.ps1') -Managed $Managed -BepInEx $BepInEx
if (-not $?) { throw 'Falló la compilación del plugin' }

$cecil = Join-Path $BepInEx 'Mono.Cecil.dll'
if (-not (Test-Path $cecil)) { throw "No encuentro Mono.Cecil.dll de BepInEx en '$BepInEx'." }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$bin = Join-Path $raiz 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$fuentes = @(Get-ChildItem (Join-Path $proyecto 'plugin\EscapistsLAN\Logica') -Filter *.cs | ForEach-Object { $_.FullName })
$fuentes += @(Get-ChildItem (Join-Path $raiz 'Plugin') -Filter *.cs | ForEach-Object { $_.FullName })
& $csc /nologo /target:exe /optimize+ /debug:pdbonly /warn:4 /warnaserror+ /langversion:5 /utf8output /codepage:65001 `
    "/out:$(Join-Path $bin 'PruebasPlugin.exe')" "/r:$(Join-Path $servidor 'bin\ServidorLan.dll')" "/r:$cecil" @fuentes
if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación de las pruebas del plugin' }
Copy-Item (Join-Path $servidor 'bin\ServidorLan.dll') $bin -Force
Copy-Item $cecil $bin -Force
Write-Host "Pruebas del plugin compiladas: $(Join-Path $bin 'PruebasPlugin.exe')"
if ($SoloCompilar) { exit 0 }
if ($Filtro) { & (Join-Path $bin 'PruebasPlugin.exe') $Filtro } else { & (Join-Path $bin 'PruebasPlugin.exe') }
exit $LASTEXITCODE
