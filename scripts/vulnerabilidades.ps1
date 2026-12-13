$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot

$json = dotnet list (Join-Path $raiz 'CorteLimpio.slnx') package --vulnerable --include-transitive --format json
if ($LASTEXITCODE -ne 0) { throw 'No se pudo revisar las dependencias.' }

$reporte = ($json -join "`n") | ConvertFrom-Json
$hallazgos = foreach ($proyecto in $reporte.projects) {
    foreach ($marco in @($proyecto.frameworks)) {
        foreach ($paquete in @($marco.topLevelPackages) + @($marco.transitivePackages)) {
            foreach ($vulnerabilidad in @($paquete.vulnerabilities)) {
                if ($vulnerabilidad) {
                    '{0}: {1} {2} ({3}) {4}' -f (Split-Path -Leaf $proyecto.path), $paquete.id, $paquete.resolvedVersion, $vulnerabilidad.severity, $vulnerabilidad.advisoryurl
                }
            }
        }
    }
}

if ($hallazgos) {
    $hallazgos | Sort-Object -Unique | ForEach-Object { Write-Host $_ }
    throw 'Hay dependencias con vulnerabilidades conocidas.'
}

Write-Host 'Sin dependencias vulnerables conocidas.'
