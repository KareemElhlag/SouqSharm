<#
  Stop the merged souqsharm stack only. Data stays unless -RemoveData.
    powershell -ExecutionPolicy Bypass -File down.ps1 [-RemoveData]
  -RemoveData also deletes this project's volumes (database, uploads, Caddy CA).
  The root .env is kept; remove ADMIN_PASSWORD from it manually after first start.
#>
param([switch]$RemoveData)
. (Join-Path $PSScriptRoot 'common.ps1')
if ($RemoveData) {
    Invoke-Compose --profile scale --profile observability down --volumes --remove-orphans
    Write-Host 'Stack and volumes removed (.env kept).'
} else {
    Invoke-Compose --profile scale --profile observability down --remove-orphans
    Write-Host 'Stopped. Data kept. Start again with up.ps1 or: docker compose up -d --build --wait'
}
