<#
  Read-only pre-flight. Changes nothing.
    powershell -ExecutionPolicy Bypass -File check-ports.ps1 [-BackendDir <path>]
  Expected: every line OK, last line "PRE-FLIGHT OK".
#>
param([string]$BackendDir = '')
. (Join-Path $PSScriptRoot 'common.ps1')
$failed = $false
function Report($name, $ok, $detail) {
    if (-not $ok) { $script:failed = $true }
    $mark = if ($ok) { 'OK  ' } else { 'FAIL' }
    '{0} {1,-34} {2}' -f $mark, $name, $detail
}

$v = docker version --format '{{.Server.Version}}' 2>$null
Report 'docker engine' ($LASTEXITCODE -eq 0 -and $v) "$v"
$c = docker compose version --short 2>$null
Report 'docker compose' ($LASTEXITCODE -eq 0 -and $c) "$c"

$listen = Get-NetTCPConnection -LocalPort 8443 -State Listen -ErrorAction SilentlyContinue
Report 'port 8443 free' (-not $listen) $(if ($listen) { 'already in use' } else { 'free' })

$clash = @(docker network ls --format '{{.ID}}' 2>$null | ForEach-Object {
    docker network inspect $_ --format '{{.Name}} {{range .IPAM.Config}}{{.Subnet}} {{end}}' 2>$null
} | Where-Object { $_ -match '172\.30\.77\.' -and $_ -notmatch "^$ProjectName" })
Report 'subnet 172.30.77.0/24 free' ($clash.Count -eq 0) $(if ($clash.Count) { $clash -join '; ' } else { 'free' })

$mine = @(docker ps -a --filter "label=com.docker.compose.project=$ProjectName" --format '{{.Names}}')
Report 'project containers' $true $(if ($mine.Count) { "$($mine.Count) existing (this project only)" } else { 'none yet' })

if ($BackendDir) {
    $exists = Test-Path (Join-Path $BackendDir 'docker\tools\tools.sh')
    Report 'backend checkout' $exists $BackendDir
    if ($exists) {
        $sha = (git -C $BackendDir rev-parse HEAD).Trim()
        $dirty = (git -C $BackendDir status --porcelain).Count
        Report 'backend SHA' $true $sha
        Report 'backend checkout clean' ($dirty -eq 0) $(if ($dirty) { "$dirty changed file(s)" } else { 'clean' })
        $dev = Join-Path $RepoRoot '.kmg\temp\candidate'
        Report 'not the verify checkout' ((Resolve-Path $BackendDir).Path -ne (Resolve-Path $dev -ErrorAction SilentlyContinue).Path) ''
    }
}
if ($failed) { 'PRE-FLIGHT FAILED'; exit 1 } else { 'PRE-FLIGHT OK' }
