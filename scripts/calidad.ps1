param(
    [int]$Umbral = 90,
    [switch]$SinMutacion
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$resultados = Join-Path $raiz 'TestResults'

Push-Location $raiz
try {
    dotnet tool restore
    if (Test-Path $resultados) { Remove-Item $resultados -Recurse -Force }

    dotnet test --solution CorteLimpio.slnx -- --coverlet --coverlet-output-format cobertura --results-directory $resultados
    if ($LASTEXITCODE -ne 0) { throw 'Pruebas fallidas.' }

    dotnet reportgenerator "-reports:$resultados/**/coverage.cobertura*.xml" "-targetdir:$resultados/cobertura" '-reporttypes:Html;TextSummary;JsonSummary;SonarQube' "-assemblyfilters:+CorteLimpio.*;-*.Tests;-*.IntegrationTests"
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo generar el reporte de cobertura.' }

    $resumen = (Get-Content (Join-Path $resultados 'cobertura/Summary.json') -Raw | ConvertFrom-Json).summary
    Write-Host "Cobertura: líneas $($resumen.linecoverage) %, ramas $($resumen.branchcoverage) %."
    if ($resumen.linecoverage -lt $Umbral -or $resumen.branchcoverage -lt $Umbral) { throw "Cobertura por debajo de $Umbral %." }

    if (-not $SinMutacion) {
        foreach ($proyecto in 'CorteLimpio.Domain.Tests', 'CorteLimpio.Application.Tests', 'CorteLimpio.Infrastructure.Tests', 'CorteLimpio.Api.IntegrationTests') {
            Push-Location (Join-Path $raiz "tests/$proyecto")
            try {
                dotnet stryker --config-file (Join-Path $raiz 'stryker-config.json') --solution (Join-Path $raiz 'CorteLimpio.slnx') --break-at $Umbral
                if ($LASTEXITCODE -ne 0) { throw "Puntaje de mutación por debajo de $Umbral % en $proyecto." }
            }
            finally { Pop-Location }
        }
    }
}
finally { Pop-Location }
