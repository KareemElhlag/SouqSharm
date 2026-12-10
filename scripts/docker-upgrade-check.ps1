<#
  Upgrade path on a NEW temporary database: the previous release (every DbContext at InitialCreate, no platform schema) -> latest migrations -> a second update changes nothing. Then the stores.address_published default and the platform tables are read back.
  Only the temporary database souqsharm_migcheck_<timestamp> inside the compose PostgreSQL is created and dropped.
    powershell -ExecutionPolicy Bypass -File scripts/docker-upgrade-check.ps1
#>
. (Join-Path $PSScriptRoot 'docker-common.ps1')
$log = Start-Log 'docker-upgrade-check'

& (Join-Path $PSScriptRoot 'docker-up.ps1')
if ($LASTEXITCODE -ne 0) { Stop-Transcript | Out-Null; exit $LASTEXITCODE }
$values = Initialize-DotEnv
$user = $values['POSTGRES_USER']

$db = 'souqsharm_migcheck_' + (Get-Date -Format 'yyyyMMddHHmmss')
Write-Host "=== Temporary database $db"
Invoke-Compose exec -T postgres createdb -U $user $db
if ($LASTEXITCODE -ne 0) { Write-Host 'Could not create the temporary database.' -ForegroundColor Red; Stop-Transcript | Out-Null; exit 20 }

$code = 1
try {
    Invoke-Compose run --rm -e "SOUQ_TEMP_DB=$db" tools upgrade-check | Out-Host
    $code = $LASTEXITCODE

    Write-Host "`n=== stores.address_published after the upgrade (expected: boolean, not null, default false)"
    Invoke-Compose exec -T postgres psql -U $user -d $db -c "SELECT data_type, is_nullable, column_default FROM information_schema.columns WHERE table_schema = 'stores' AND table_name = 'stores' AND column_name = 'address_published';" | Out-Host
    Write-Host "=== platform tables (expected: settings, integration_inbox, integration_outbox, __EFMigrationsHistory)"
    Invoke-Compose exec -T postgres psql -U $user -d $db -c "SELECT table_name FROM information_schema.tables WHERE table_schema = 'platform' ORDER BY 1;" | Out-Host
}
finally {
    if ($db -like 'souqsharm_migcheck_*') {
        Write-Host "=== Dropping temporary database $db"
        Invoke-Compose exec -T postgres dropdb -U $user $db | Out-Host
    }
}

Write-Host "`nUpgrade check: $(if ($code -eq 0) { 'OK' } else { "FAILED (exit $code)" })   Log: $log"
Stop-Transcript | Out-Null
exit $code
