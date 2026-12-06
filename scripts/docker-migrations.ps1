<#
  EF Core migrations for every DbContext (Accounts, NotificationCenter, Audit, Storage, Stores, Listings, Reviews,
  Commerce, Bookables; the list lives in docker/tools/tools.sh):
  add InitialCreate (if missing) -> no pending model changes -> SQL to .kmg/temp/migrations-sql/ ->
  database update on a NEW temporary database -> second update must be a no-op -> schemas and tables -> drop it.
  Only the temporary database souqsharm_migcheck_<timestamp> inside the compose PostgreSQL is created and dropped.
    powershell -ExecutionPolicy Bypass -File scripts/docker-migrations.ps1
#>
. (Join-Path $PSScriptRoot 'docker-common.ps1')
$log = Start-Log 'docker-migrations'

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
    Invoke-Compose run --rm -e "SOUQ_TEMP_DB=$db" tools migrations | Out-Host
    $code = $LASTEXITCODE

    Write-Host "`n=== Schemas in $db"
    Invoke-Compose exec -T postgres psql -U $user -d $db -c "SELECT schema_name FROM information_schema.schemata WHERE schema_name NOT LIKE 'pg_%' AND schema_name <> 'information_schema' ORDER BY 1;" | Out-Host
    Write-Host "=== Tables in $db (each schema also has its own __EFMigrationsHistory)"
    Invoke-Compose exec -T postgres psql -U $user -d $db -c "SELECT table_schema, table_name FROM information_schema.tables WHERE table_schema NOT IN ('pg_catalog','information_schema') ORDER BY 1,2;" | Out-Host
}
finally {
    if ($db -like 'souqsharm_migcheck_*') {
        Write-Host "=== Dropping temporary database $db"
        Invoke-Compose exec -T postgres dropdb -U $user $db | Out-Host
    }
}

Write-Host "`nMigrations: $(if ($code -eq 0) { 'OK' } else { "FAILED (exit $code)" })   SQL: .kmg/temp/migrations-sql/   Log: $log"
Stop-Transcript | Out-Null
exit $code
