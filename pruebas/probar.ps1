# Compila el servidor y el arnés de conformidad y lo ejecuta contra la Photon3Unity3D.dll REAL del juego.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File pruebas\probar.ps1 [-Filtro I04] [-SoloCompilar]
# Sale con 0 si todo pasa; si no, con el número de pruebas que fallan.
param(
    [string]$Filtro = '',
    [switch]$SoloCompilar,
    [string]$Managed = 'D:\SteamLibrary\steamapps\common\The Escapists 2\TheEscapists2_Data\Managed'
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
$servidor = Join-Path (Split-Path -Parent $raiz) 'servidor'

& (Join-Path $servidor 'compilar.ps1') -Managed $Managed
if (-not $?) { throw 'Falló la compilación del servidor' }

# La librería cliente del juego se copia (la carpeta del juego es de solo lectura y no se toca).
$lib = Join-Path $raiz 'lib'
New-Item -ItemType Directory -Force $lib | Out-Null
$photon = Join-Path $lib 'Photon3Unity3D.dll'
$origen = Join-Path $Managed 'Photon3Unity3D.dll'
if (-not (Test-Path $photon) -or ((Get-Item $origen).LastWriteTimeUtc -ne (Get-Item $photon).LastWriteTimeUtc)) {
    Copy-Item $origen $photon -Force
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$bin = Join-Path $raiz 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$fuentes = @(Get-ChildItem (Join-Path $raiz 'Conformidad') -Filter *.cs | ForEach-Object { $_.FullName })
# El arnés corre en el CLR 4 de Windows (con System.Numerics para contrastar la aritmética).
& $csc /nologo /target:exe /optimize+ /debug:pdbonly /warn:4 /langversion:5 /utf8output /codepage:65001 `
    "/out:$(Join-Path $bin 'Conformidad.exe')" `
    "/r:$photon" "/r:$(Join-Path $servidor 'bin\ServidorLan.dll')" /r:System.Numerics.dll `
    @fuentes
if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación del arnés' }
Copy-Item $photon $bin -Force
Copy-Item (Join-Path $servidor 'bin\ServidorLan.dll') $bin -Force
Copy-Item (Join-Path $servidor 'bin\ServidorLan.pdb') $bin -Force
Write-Host "Arnés compilado: $(Join-Path $bin 'Conformidad.exe')"
if ($SoloCompilar) { exit 0 }

if ($Filtro) { & (Join-Path $bin 'Conformidad.exe') $Filtro } else { & (Join-Path $bin 'Conformidad.exe') }
exit $LASTEXITCODE

