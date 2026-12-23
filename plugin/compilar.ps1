# Compila el plugin EscapistsLAN en UNA sola DLL (plugin + lógica + las fuentes de servidor\ServidorLan dentro, así
# BepInEx no tiene que resolver otra DLL), contra los ensamblados del propio juego (Mono de Unity 5.5, .NET 3.5) y BepInEx.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File plugin\compilar.ps1 [-Managed <carpeta Managed>] [-BepInEx <core>]
# Deja plugin\bin\EscapistsLAN.dll, lista para `lab.py abrir -i a --mod <esa ruta>`.
param(
    [string]$Managed = 'D:\SteamLibrary\steamapps\common\The Escapists 2\TheEscapists2_Data\Managed',
    [string]$BepInEx = 'D:\EscapistsLaboratorio\descargas\bepinex\BepInEx\core'
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
$proyecto = Split-Path -Parent $raiz
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "No encuentro el compilador de .NET Framework: $csc" }
$juego = 'mscorlib.dll', 'System.dll', 'System.Core.dll', 'UnityEngine.dll', 'UnityEngine.UI.dll', 'Assembly-CSharp.dll', 'Assembly-CSharp-firstpass.dll',
    'Photon3Unity3D.dll', 'Rewired_Core.dll'
$refs = @()
foreach ($dll in $juego) {
    $f = Join-Path $Managed $dll
    if (-not (Test-Path $f)) { throw "No encuentro $dll del juego en '$Managed'. Pasa -Managed con la carpeta TheEscapists2_Data\Managed." }
    $refs += "/r:$f"
}
foreach ($dll in 'BepInEx.dll', '0Harmony.dll') {
    $f = Join-Path $BepInEx $dll
    if (-not (Test-Path $f)) { throw "No encuentro $dll de BepInEx en '$BepInEx'." }
    $refs += "/r:$f"
}
$bin = Join-Path $raiz 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$fuentes = @(Get-ChildItem (Join-Path $raiz 'EscapistsLAN') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
$fuentes += @(Get-ChildItem (Join-Path $proyecto 'servidor\ServidorLan') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
$salida = Join-Path $bin 'EscapistsLAN.dll'
# Las ilustraciones propias (recursos\*.png) van DENTRO de la DLL: la entrega sigue siendo un solo fichero.
$recursos = @(Get-ChildItem (Join-Path $proyecto 'recursos') -Filter *.png | ForEach-Object { "/resource:$($_.FullName),EscapistsLAN.$($_.Name)" })
# /debug-: con PDB la DLL guardaría la ruta de este PC (con el nombre de usuario), y se reparte. CS1701/CS1702: las referencias de BepInEx piden otra versión de mscorlib que la del juego (es lo esperado).
& $csc /nologo /noconfig /nostdlib+ /target:library /optimize+ /debug- /warn:4 /warnaserror+ /nowarn:1701,1702 `
    /langversion:5 /utf8output /codepage:65001 "/out:$salida" @refs @recursos @fuentes
if ($LASTEXITCODE -ne 0) { throw "Falló la compilación de EscapistsLAN.dll" }
$h = (Get-FileHash $salida -Algorithm SHA256).Hash.Substring(0, 16).ToLowerInvariant()
Write-Host "Compilado: $salida ($((Get-Item $salida).Length) bytes, sha256 $h…)"
