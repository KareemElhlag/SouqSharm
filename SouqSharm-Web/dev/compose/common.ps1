# Shared helpers for the local runtime scripts. Dot-source it: . "$PSScriptRoot\common.ps1"
# The stack is the repository-root compose project `souqsharm` (merged backend + web + data).
$ErrorActionPreference = 'Stop'
$script:ComposeDir = $PSScriptRoot
$script:WebRoot    = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$script:RepoRoot   = (Resolve-Path (Join-Path $WebRoot '..')).Path
$script:EnvFile    = Join-Path $RepoRoot '.env'
$script:ProjectName = 'souqsharm'
$script:Origin     = 'https://localhost:8443'

function Invoke-Compose {
    & docker compose -p $ProjectName --env-file $EnvFile -f (Join-Path $RepoRoot 'docker-compose.yml') @args
    if ($LASTEXITCODE -ne 0) { throw "docker compose $($args -join ' ') failed (exit $LASTEXITCODE)" }
}

function Read-EnvFile {
    $values = @{}
    if (Test-Path $EnvFile) {
        foreach ($line in Get-Content $EnvFile) {
            if ($line -match '^\s*([A-Z0-9_]+)=(.*)$') { $values[$Matches[1]] = $Matches[2] }
        }
    }
    return $values
}

function Read-SecretText([string]$Prompt) {
    $secure = Read-Host -Prompt $Prompt -AsSecureString
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}
