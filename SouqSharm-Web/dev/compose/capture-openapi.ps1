<#
  Capture the OpenAPI document from the RUNNING backend and record where it came from.
    powershell -ExecutionPolicy Bypass -File capture-openapi.ps1
  Writes ..\..\api-contract\openapi-v1.json and SNAPSHOT.md (backend SHA, date, SHA-256). Prints the hash.
  The API is reached inside the compose network, so no certificate check is involved.
#>
. (Join-Path $PSScriptRoot 'common.ps1')
$envv = Read-EnvFile
$backend = $envv['BACKEND_DIR'] -replace '/', '\'
$sha = (git -C $backend rev-parse HEAD).Trim()
$dirty = (git -C $backend status --porcelain).Count
$dest = Join-Path $WebRoot 'api-contract'
New-Item -ItemType Directory -Force $dest | Out-Null
$file = Join-Path $dest 'openapi-v1.json'
$json = docker compose -p $ProjectName --env-file $EnvFile -f (Join-Path $WebRoot 'docker-compose.yml') exec -T gateway wget -qO- http://api:8080/openapi/v1.json
if ($LASTEXITCODE -ne 0 -or -not $json) { throw 'Could not read /openapi/v1.json. Is the API up (up.ps1)?' }
[IO.File]::WriteAllText($file, ($json -join "`n"), (New-Object Text.UTF8Encoding($false)))
$hash = (Get-FileHash $file -Algorithm SHA256).Hash.ToLower()
$webSha = (git -C $WebRoot rev-parse HEAD 2>$null)
@"
# OpenAPI snapshot

- Source: running backend container of project ``$ProjectName``, GET /openapi/v1.json (Development only)
- Backend SHA: ``$sha`` ($(if ($dirty) { "$dirty changed files in the checkout" } else { 'clean checkout' }))
- Frontend repo HEAD when captured: ``$webSha``
- Captured: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')
- SHA-256 of openapi-v1.json: ``$hash``
- Status: preliminary. The backend SHA is not verified by verify-local; do not call this snapshot final.
"@ | Set-Content (Join-Path $dest 'SNAPSHOT.md') -Encoding utf8
Write-Host "OpenAPI saved: $file"
Write-Host "SHA-256: $hash"
Write-Host 'Next: node dev/compose/check-contract.mjs'
