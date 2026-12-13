param(
    [Parameter(Mandatory)]
    [string]$Tabla,
    [string]$Region = 'us-east-2'
)

$ErrorActionPreference = 'Stop'
$items = Get-Content (Join-Path $PSScriptRoot 'semilla-catalogo.json') -Raw -Encoding utf8 | ConvertFrom-Json

for ($i = 0; $i -lt $items.Count; $i += 25) {
    $lote = $items[$i..([Math]::Min($i + 24, $items.Count - 1))]
    $archivo = New-TemporaryFile
    try {
        $json = @{ $Tabla = @($lote) } | ConvertTo-Json -Depth 10
        [System.IO.File]::WriteAllText($archivo.FullName, $json, [System.Text.UTF8Encoding]::new($false))
        aws dynamodb batch-write-item --region $Region --request-items "file://$archivo"
        if ($LASTEXITCODE -ne 0) { throw 'No se pudo escribir la semilla del catálogo.' }
    }
    finally { Remove-Item $archivo -Force }
}

Write-Host "Semilla cargada: $($items.Count) materiales de ejemplo en $Tabla."
