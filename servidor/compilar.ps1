# Compila ServidorLan.dll y ServidorLan.Consola.exe contra los ensamblados del propio juego
# (perfil .NET 3.5 del Mono de Unity 5.5): si el código usa una API que allí no existe, el compilador lo para.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File servidor\compilar.ps1 [-Managed <carpeta Managed del juego>]
param(
    [string]$Managed = 'D:\SteamLibrary\steamapps\common\The Escapists 2\TheEscapists2_Data\Managed'
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "No encuentro el compilador de .NET Framework: $csc" }
foreach ($dll in 'mscorlib.dll', 'System.dll', 'System.Core.dll') {
    if (-not (Test-Path (Join-Path $Managed $dll))) { throw "No encuentro $dll del juego en '$Managed'. Pasa -Managed con la carpeta TheEscapists2_Data\Managed." }
}
$bin = Join-Path $raiz 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null

# Solo los ensamblados del juego (/nostdlib + /noconfig): nada del .NET 4 de Windows se cuela.
$refs = @(
    "/r:$(Join-Path $Managed 'mscorlib.dll')",
    "/r:$(Join-Path $Managed 'System.dll')",
    "/r:$(Join-Path $Managed 'System.Core.dll')"
)
$comunes = @('/nologo', '/noconfig', '/nostdlib+', '/optimize+', '/debug:pdbonly', '/warn:4', '/warnaserror+', '/langversion:5', '/utf8output', '/codepage:65001')

$fuentes = @(Get-ChildItem (Join-Path $raiz 'ServidorLan') -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
& $csc @comunes /target:library "/out:$(Join-Path $bin 'ServidorLan.dll')" @refs @fuentes
if ($LASTEXITCODE -ne 0) { throw "Falló la compilación de ServidorLan.dll" }

$consola = @(Get-ChildItem (Join-Path $raiz 'ServidorLan.Consola') -Filter *.cs | ForEach-Object { $_.FullName })
& $csc @comunes /target:exe "/out:$(Join-Path $bin 'ServidorLan.Consola.exe')" @refs "/r:$(Join-Path $bin 'ServidorLan.dll')" @consola
if ($LASTEXITCODE -ne 0) { throw "Falló la compilación de ServidorLan.Consola.exe" }
Copy-Item (Join-Path $raiz 'ServidorLan.Consola\ServidorLan.Consola.exe.config') $bin -Force

Write-Host "Compilado: $(Join-Path $bin 'ServidorLan.dll') y ServidorLan.Consola.exe"

