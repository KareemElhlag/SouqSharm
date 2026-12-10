<#
  Adds a named EF Core migration to every DbContext whose model changed (and InitialCreate where none exists yet).
  The generated files land in the Migrations folders: review them before committing (protected path).
    powershell -ExecutionPolicy Bypass -File scripts/docker-migrations-add.ps1 -Name AddStoreAddressPublished
#>
param([Parameter(Mandatory = $true)][ValidatePattern('^[A-Z][A-Za-z0-9]{2,80}$')][string]$Name)
. (Join-Path $PSScriptRoot 'docker-common.ps1')
$log = Start-Log 'docker-migrations-add'

& (Join-Path $PSScriptRoot 'docker-up.ps1')
if ($LASTEXITCODE -ne 0) { Stop-Transcript | Out-Null; exit $LASTEXITCODE }

Invoke-Compose run --rm tools migrations-add $Name | Out-Host
$code = $LASTEXITCODE
Write-Host "`nMigrations add ${Name}: $(if ($code -eq 0) { 'OK' } else { "FAILED (exit $code)" })   Log: $log"
Stop-Transcript | Out-Null
exit $code
