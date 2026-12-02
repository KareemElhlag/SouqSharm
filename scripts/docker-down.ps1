<#
  Stops the souqsharm-devenv containers. -Volumes also deletes its data (compose PostgreSQL data and NuGet cache) -
  only this project's volumes, never your other databases.
    powershell -ExecutionPolicy Bypass -File scripts/docker-down.ps1 [-Volumes]
#>
param([switch]$Volumes)
. (Join-Path $PSScriptRoot 'docker-common.ps1')
Assert-Docker
$null = Initialize-DotEnv

if ($Volumes) { Invoke-Compose down --volumes } else { Invoke-Compose down }
exit $LASTEXITCODE
