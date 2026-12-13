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

    dotnet reportgenerator "-reports:$resultados/**/*.cobertura.xml" "-targetdir:$resultados/cobertura" '-reporttypes:Html;TextSummary' "-assemblyfilters:+CorteLimpio.*;-*.Tests;-*.IntegrationTests" "-minimumCoverageThresholds:lineCoverage=$Umbral;branchCoverage=$Umbral"
    if ($LASTEXITCODE -ne 0) { throw "Cobertura por debajo de $Umbral %." }

    if (-not $SinMutacion) {
        foreach ($proyecto in 'CorteLimpio.Domain.Tests', 'CorteLimpio.Application.Tests', 'CorteLimpio.Infrastructure.Tests', 'CorteLimpio.Api.IntegrationTests') {
            Push-Location (Join-Path $raiz "tests/$proyecto")
            try {
                dotnet stryker --config-file (Join-Path $raiz 'stryker-config.json') --break-at $Umbral
                if ($LASTEXITCODE -ne 0) { throw "Puntaje de mutación por debajo de $Umbral % en $proyecto." }
            }
            finally { Pop-Location }
        }
    }
}
finally { Pop-Location }
