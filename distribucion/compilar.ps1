# Compila el instalador de Escapists 2 LAN en UN solo exe de consola: distribucion\bin\Escapists-2-LAN-Instalar.exe.
# Lleva dentro (recursos) BepInEx 5.4 de 32 bits y la DLL del mod, así que el jugador solo necesita este archivo.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File distribucion\compilar.ps1 [-Icono <ruta.ico>] [-BepInEx <carpeta>] [-ModDll <ruta>]
# Falla con un mensaje claro si falta la DLL del mod (se compila con plugin\compilar.ps1) o la descarga de BepInEx.
param(
    [string]$Icono = '',
    [string]$BepInEx = 'D:\EscapistsLaboratorio\descargas\bepinex',
    [string]$ModDll = ''
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent $raiz
if (-not $ModDll) { $ModDll = Join-Path $proyecto 'plugin\bin\EscapistsLAN.dll' }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "No encuentro el compilador de .NET Framework: $csc" }

# 1. La DLL del mod: no se compila aquí, se usa la que haya.
if (-not (Test-Path $ModDll)) {
    throw "Falta la DLL del mod: $ModDll`nCompílala antes con: powershell -NoProfile -ExecutionPolicy Bypass -File plugin\compilar.ps1"
}
$versionMod = [regex]::Match((Get-Content (Join-Path $proyecto 'plugin\EscapistsLAN\Logica\VersionMod.cs') -Raw -Encoding UTF8), 'Texto\s*=\s*"([^"]+)"').Groups[1].Value
if (-not $versionMod) { throw 'No encuentro la versión del mod en plugin\EscapistsLAN\Logica\VersionMod.cs (const string Texto = "...").' }
$bytesMod = [IO.File]::ReadAllBytes($ModDll)
if ([Text.Encoding]::ASCII.GetString($bytesMod).IndexOf($versionMod, [StringComparison]::Ordinal) -lt 0) {
    throw "La DLL del mod ($ModDll) no lleva la versión $versionMod de VersionMod.cs: es vieja. Recompílala con plugin\compilar.ps1."
}

# 2. BepInEx 5.4 x86 ya descargado y verificado.
$sueltos = 'winhttp.dll', 'doorstop_config.ini', '.doorstop_version'
foreach ($f in $sueltos) {
    if (-not (Test-Path (Join-Path $BepInEx $f))) { throw "Falta $f en la descarga de BepInEx: $BepInEx" }
}
$core = Join-Path $BepInEx 'BepInEx\core'
$dllsCore = @(Get-ChildItem $core -Filter *.dll -File -ErrorAction SilentlyContinue)
if ($dllsCore.Count -eq 0 -or -not (Test-Path (Join-Path $core 'BepInEx.dll'))) { throw "Falta BepInEx\core\BepInEx.dll en la descarga de BepInEx: $BepInEx" }
$pe = [IO.File]::ReadAllBytes((Join-Path $BepInEx 'winhttp.dll'))
$maquina = [BitConverter]::ToUInt16($pe, [BitConverter]::ToInt32($pe, 0x3C) + 4)
if ($maquina -ne 0x14C) { throw ("winhttp.dll de la descarga no es de 32 bits (maquina 0x{0:X}); el juego es de 32 bits." -f $maquina) }
$versionBepInEx = (Get-Item (Join-Path $core 'BepInEx.dll')).VersionInfo.FileVersion
if (-not $versionBepInEx -or -not $versionBepInEx.StartsWith('5.')) { throw "BepInEx de la descarga no es de la serie 5 (FileVersion: $versionBepInEx)." }

# 3. Recursos: nombres que lee PaqueteIncrustado (bepinex/<ruta con barras>, mod/EscapistsLAN.dll, meta/version-*.txt).
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('escapistslan-compilar-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $tmp | Out-Null
try {
    $sinBom = New-Object Text.UTF8Encoding $false
    [IO.File]::WriteAllText((Join-Path $tmp 'version-mod.txt'), $versionMod, $sinBom)
    [IO.File]::WriteAllText((Join-Path $tmp 'version-bepinex.txt'), $versionBepInEx, $sinBom)
    $recursos = @()
    foreach ($f in $sueltos) { $recursos += "/resource:$(Join-Path $BepInEx $f),bepinex/$f" }
    foreach ($d in $dllsCore) { $recursos += "/resource:$($d.FullName),bepinex/BepInEx/core/$($d.Name)" }
    $recursos += "/resource:$ModDll,mod/EscapistsLAN.dll"
    $recursos += "/resource:$(Join-Path $tmp 'version-mod.txt'),meta/version-mod.txt"
    $recursos += "/resource:$(Join-Path $tmp 'version-bepinex.txt'),meta/version-bepinex.txt"
    $recursos += "/resource:$(Join-Path $raiz 'LICENCIAS-BepInEx.txt'),meta/licencias.txt"

    $extra = @()
    if ($Icono) {
        if (-not (Test-Path $Icono)) { throw "No encuentro el icono: $Icono" }
        $extra += "/win32icon:$Icono"
    }
    $bin = Join-Path $raiz 'bin'
    New-Item -ItemType Directory -Force $bin | Out-Null
    $fuentes = @(Get-ChildItem (Join-Path $raiz 'Instalador') -Filter *.cs | ForEach-Object { $_.FullName })
    $salida = Join-Path $bin 'Escapists-2-LAN-Instalar.exe'
    # /debug-: con PDB el exe guardaría la ruta de este PC (con el nombre de usuario). AnyCPU: en Windows de 64 bits corre como 64 y puede leer la ruta del proceso del juego (de 32 bits).
    & $csc /nologo /target:exe /platform:anycpu /optimize+ /debug- /warn:4 /warnaserror+ /langversion:5 /utf8output /codepage:65001 `
        /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll "/win32manifest:$(Join-Path $raiz 'Instalador\app.manifest')" `
        @extra "/out:$salida" @recursos @fuentes
    if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación de Escapists-2-LAN-Instalar.exe' }
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
$h = (Get-FileHash $salida -Algorithm SHA256).Hash.Substring(0, 16).ToLowerInvariant()
Write-Host "Compilado: $salida ($((Get-Item $salida).Length) bytes, sha256 $h...) con BepInEx $versionBepInEx y mod $versionMod"
