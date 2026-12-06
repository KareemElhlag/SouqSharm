<#
  Everything to run SouqSharm locally in Docker, in order:
    1. PostgreSQL (data container) + tools image            (docker-up.ps1)
    2. migrations: add InitialCreate where missing, pending check, SQL, update x2 on a temporary database
                                                            (docker-migrations.ps1)
    3. apply the migrations to the main database ($POSTGRES_DB)  (tools update-db)
    4. build and start the backend container (api) and wait for /health/ready
    powershell -ExecutionPolicy Bypass -File scripts/docker-app.ps1
  API: http://127.0.0.1:5080 (API_HOST_PORT in .env).  Stop: docker compose --profile app down   (data stays in the volume)
#>
. (Join-Path $PSScriptRoot 'docker-common.ps1')
$results = [ordered]@{}

& (Join-Path $PSScriptRoot 'docker-migrations.ps1'); $results['1-2. postgres + migrations (add, pending, SQL, temp update x2)'] = $LASTEXITCODE

$log = Start-Log 'docker-app'
if ($results['1-2. postgres + migrations (add, pending, SQL, temp update x2)'] -eq 0) {
    Write-Host "`n=== 3. Apply the migrations to the main database"
    Invoke-Compose run --rm tools update-db | Out-Host
    $results['3. database update (main database)'] = $LASTEXITCODE
} else {
    $results['3. database update (main database)'] = 'skipped'
}

if ($results['3. database update (main database)'] -eq 0) {
    $values = Initialize-DotEnv
    $port = if ($values['API_HOST_PORT']) { $values['API_HOST_PORT'] } else { '5080' }
    Write-Host "`n=== 4. Backend container (api) on http://127.0.0.1:$port"
    docker compose --profile app up -d --build api | Out-Host
    $code = $LASTEXITCODE
    if ($code -eq 0) {
        $code = 30
        for ($i = 0; $i -lt 60; $i++) {
            try {
                $r = Invoke-WebRequest -UseBasicParsing -TimeoutSec 3 "http://127.0.0.1:$port/health/ready"
                if ($r.StatusCode -eq 200) { $code = 0; break }
            } catch { }
            Start-Sleep -Seconds 2
        }
        if ($code -ne 0) { docker compose --profile app logs --tail 80 api | Out-Host }
    }
    $results['4. api container + /health/ready'] = $code
} else {
    $results['4. api container + /health/ready'] = 'skipped'
}

Write-Host "`n=== DOCKER-APP SUMMARY"
$failed = $false
foreach ($k in $results.Keys) {
    $ok = $results[$k] -eq 0
    if (-not $ok) { $failed = $true }
    Write-Host ("{0,-62} {1}" -f $k, $(if ($ok) { 'OK' } elseif ($results[$k] -eq 'skipped') { 'SKIPPED' } else { "FAILED (exit $($results[$k]))" }))
}
Write-Host 'Logs: .kmg/temp/docker-migrations.log, docker-app.log, tools-migrations.log, tools-update-db.log'
Stop-Transcript | Out-Null
if ($failed) { exit 1 } else { exit 0 }
