<#
  Starts the compose PostgreSQL (waits until healthy) and builds the tools image (.NET SDK from global.json).
    powershell -ExecutionPolicy Bypass -File scripts/docker-up.ps1 [-NoBuild]
#>
param([switch]$NoBuild)
. (Join-Path $PSScriptRoot 'docker-common.ps1')

Assert-Docker
$values = Initialize-DotEnv
$port = if ($values['POSTGRES_HOST_PORT']) { $values['POSTGRES_HOST_PORT'] } else { '5434' }

Write-Host "=== PostgreSQL 18 on 127.0.0.1:$port (project souqsharm-devenv)"
Invoke-Compose up -d postgres
if ($LASTEXITCODE -ne 0) {
    Write-Host "Could not start PostgreSQL. If the port is in use, change POSTGRES_HOST_PORT in .env." -ForegroundColor Red
    exit 11
}

$id = (Invoke-Compose ps -q postgres | Select-Object -First 1)
$status = ''
for ($i = 0; $i -lt 60; $i++) {
    $status = (docker inspect -f '{{.State.Health.Status}}' $id 2> $null)
    if ($status -eq 'healthy') { break }
    Start-Sleep -Seconds 2
}
if ($status -ne 'healthy') {
    Write-Host "PostgreSQL did not become healthy (last status: '$status'). See: docker compose logs postgres" -ForegroundColor Red
    exit 12
}
Write-Host '=== PostgreSQL is healthy'

if (-not $NoBuild) {
    Write-Host "=== Tools image: mcr.microsoft.com/dotnet/sdk:$env:DOTNET_SDK_VERSION (from global.json)"
    Invoke-Compose build tools
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Building the tools image failed. Is mcr.microsoft.com/dotnet/sdk:$env:DOTNET_SDK_VERSION available?" -ForegroundColor Red
        exit 13
    }
}
exit 0
