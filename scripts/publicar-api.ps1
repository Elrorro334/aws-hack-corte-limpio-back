$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$salida = Join-Path $raiz 'src/CorteLimpio.Api/bin/Release/net10.0/linux-arm64/publish'

if (Test-Path $salida) { Remove-Item $salida -Recurse -Force }

dotnet publish (Join-Path $raiz 'src/CorteLimpio.Api/CorteLimpio.Api.csproj') -c Release -r linux-arm64 --self-contained false -o $salida
if ($LASTEXITCODE -ne 0) { throw 'No se pudo publicar la API.' }

Write-Host "API publicada en $salida para Lambda arm64."
