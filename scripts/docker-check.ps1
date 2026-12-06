<#
  Read-only check of the running backend container: health, Swagger page, OpenAPI document (paths per module).
    powershell -ExecutionPolicy Bypass -File scripts/docker-check.ps1      (log: .kmg/temp/api-check.log)
#>
. (Join-Path $PSScriptRoot 'docker-common.ps1')
$values = Initialize-DotEnv
$port = if ($values['API_HOST_PORT']) { $values['API_HOST_PORT'] } else { '5080' }
$base = "http://127.0.0.1:$port"
$log = Start-Log 'api-check'
foreach ($path in '/health/live', '/health/ready', '/swagger', '/openapi/v1.json', '/api/activities', '/api/products') {
    try {
        $r = Invoke-WebRequest -UseBasicParsing -TimeoutSec 10 "$base$path"
        Write-Host ("{0,-20} {1}  {2} bytes" -f $path, $r.StatusCode, $r.RawContentLength)
    } catch {
        $code = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { $_.Exception.Message }
        Write-Host ("{0,-20} {1}" -f $path, $code)
    }
}
try {
    $doc = Invoke-RestMethod -TimeoutSec 10 "$base/openapi/v1.json"
    $paths = @($doc.paths.PSObject.Properties.Name)
    Write-Host "OpenAPI title: $($doc.info.title)   paths: $($paths.Count)"
    $paths | Sort-Object | ForEach-Object { Write-Host "  $_" }
} catch { Write-Host "OpenAPI read failed: $($_.Exception.Message)" }
docker compose --profile app ps | Out-Host
Stop-Transcript | Out-Null
