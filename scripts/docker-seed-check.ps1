<#
  First system admin on a NEW temporary database: latest migrations, then the seed twice (the second creates nobody); exactly one staff account must exist. The password is generated for this run, passed through the environment and never printed.
  Only the temporary database souqsharm_migcheck_<timestamp> inside the compose PostgreSQL is created and dropped.
    powershell -ExecutionPolicy Bypass -File scripts/docker-seed-check.ps1
#>
. (Join-Path $PSScriptRoot 'docker-common.ps1')
$log = Start-Log 'docker-seed-check'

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
    $bytes = New-Object byte[] 24
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $env:SOUQ_SEED_PASSWORD = 'Seed-' + [Convert]::ToBase64String($bytes)
    Invoke-Compose run --rm -e "SOUQ_TEMP_DB=$db" -e SOUQ_SEED_PASSWORD tools seed | Out-Host
    $code = $LASTEXITCODE
    Remove-Item Env:SOUQ_SEED_PASSWORD -ErrorAction SilentlyContinue

    Write-Host "`n=== staff accounts after two seed runs (expected: 1)"
    $count = (Invoke-Compose exec -T postgres psql -U $user -d $db -t -A -c "SELECT count(*) FROM identity.users WHERE account_type = 'Staff';" | Out-String).Trim()
    Write-Host "staff accounts: $count"
    if ($code -eq 0 -and $count -ne '1') { Write-Host 'Expected exactly one staff account.' -ForegroundColor Red; $code = 30 }
}
finally {
    if ($db -like 'souqsharm_migcheck_*') {
        Write-Host "=== Dropping temporary database $db"
        Invoke-Compose exec -T postgres dropdb -U $user $db | Out-Host
    }
}

Write-Host "`nSeed check: $(if ($code -eq 0) { 'OK' } else { "FAILED (exit $code)" })   Log: $log"
Stop-Transcript | Out-Null
exit $code
