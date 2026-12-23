# Arma Escapists-2-LAN-a-mano.zip: lo mismo que pone el instalador, para quien no pueda abrir el .exe.
# Usa la DLL del mod que ya está compilada (plugin\bin) y el BepInEx oficial descargado, los mismos que distribucion\compilar.ps1.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File distribucion\empaquetar.ps1 [-BepInEx <carpeta>]
param(
    [string]$BepInEx = 'D:\EscapistsLaboratorio\descargas\bepinex',
    [string]$ModDll = ''
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $ModDll) { $ModDll = Join-Path (Split-Path -Parent $raiz) 'plugin\bin\EscapistsLAN.dll' }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$dentro = 'Copiar en la carpeta del juego/'
$archivos = New-Object System.Collections.Specialized.OrderedDictionary
$archivos['LEEME.txt'] = Join-Path $raiz 'LEEME-a-mano.txt'
$archivos['LICENCIAS-BepInEx.txt'] = Join-Path $raiz 'LICENCIAS-BepInEx.txt'
foreach ($f in 'winhttp.dll', 'doorstop_config.ini', '.doorstop_version') { $archivos[$dentro + $f] = Join-Path $BepInEx $f }
$core = @(Get-ChildItem (Join-Path $BepInEx 'BepInEx\core') -Filter *.dll -File)
if ($core.Count -eq 0) { throw "No encuentro BepInEx\core en $BepInEx" }
foreach ($d in $core) { $archivos[$dentro + 'BepInEx/core/' + $d.Name] = $d.FullName }
$archivos[$dentro + 'BepInEx/plugins/EscapistsLAN/EscapistsLAN.dll'] = $ModDll

$bin = Join-Path $raiz 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$zip = Join-Path $bin 'Escapists-2-LAN-a-mano.zip'
$salida = [IO.File]::Open($zip, [IO.FileMode]::Create)
try {
    $z = New-Object IO.Compression.ZipArchive $salida, ([IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($nombre in $archivos.Keys) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $archivos[$nombre], $nombre, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    }
    finally { $z.Dispose() }
}
finally { $salida.Dispose() }
$h = (Get-FileHash $zip -Algorithm SHA256).Hash.Substring(0, 16).ToLowerInvariant()
Write-Host "Empaquetado: $zip ($($archivos.Count) archivos, $((Get-Item $zip).Length) bytes, sha256 $h...)"
