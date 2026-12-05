<#
  Full test suite inside the tools container. Tests use Testcontainers: they start their own PostgreSQL containers
  through the mounted Docker socket and reach them via host.docker.internal (docker-compose.yml, service tools).
    powershell -ExecutionPolicy Bypass -File scripts/docker-test.ps1
  Results (.trx): .kmg/temp/test-results/
#>
. (Join-Path $PSScriptRoot 'docker-common.ps1')
$log = Start-Log 'docker-test'

& (Join-Path $PSScriptRoot 'docker-up.ps1')
if ($LASTEXITCODE -ne 0) { Stop-Transcript | Out-Null; exit $LASTEXITCODE }

Invoke-Compose run --rm tools test | Out-Host
$code = $LASTEXITCODE
Write-Host "`nTests: $(if ($code -eq 0) { 'OK' } else { "FAILED (exit $code)" })   Log: $log"
Stop-Transcript | Out-Null
exit $code
