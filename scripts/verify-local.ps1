<#
  Full local verification (the only one): migrations -> tests -> format + vulnerable packages, all in Docker.
  The steps themselves live in docker/tools/tools.sh; these scripts only start containers.
    powershell -ExecutionPolicy Bypass -File scripts/verify-local.ps1
#>
. (Join-Path $PSScriptRoot 'docker-common.ps1')
$results = [ordered]@{}

& (Join-Path $PSScriptRoot 'docker-migrations.ps1'); $results['migrations (add, pending, SQL, update x2)'] = $LASTEXITCODE
& (Join-Path $PSScriptRoot 'docker-test.ps1');       $results['tests'] = $LASTEXITCODE

$log = Start-Log 'docker-verify'
Invoke-Compose run --rm tools verify | Out-Host;              $results['format + vulnerable packages'] = $LASTEXITCODE
Stop-Transcript | Out-Null

Write-Host "`n=== VERIFY-LOCAL SUMMARY"
$failed = $false
foreach ($k in $results.Keys) {
    $ok = $results[$k] -eq 0
    if (-not $ok) { $failed = $true }
    Write-Host ("{0,-45} {1}" -f $k, $(if ($ok) { 'OK' } else { "FAILED (exit $($results[$k]))" }))
}
Write-Host 'Logs: .kmg/temp/docker-migrations.log, docker-test.log, docker-verify.log'
if ($failed) { exit 1 } else { exit 0 }
