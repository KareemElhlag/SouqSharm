# Shared helpers for the docker-*.ps1 scripts (dot-sourced). Windows PowerShell 5.1 and PowerShell 7.
$ErrorActionPreference = 'Continue'   # native commands report through $LASTEXITCODE; we check it ourselves
$RepoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $RepoRoot
$TempDir = Join-Path $RepoRoot '.kmg/temp'
New-Item -ItemType Directory -Force $TempDir | Out-Null

function Assert-Docker {
    docker info --format '{{.ServerVersion}}' > $null 2> $null
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'Docker is not running. Start Docker Desktop and wait for "Engine running", then try again.' -ForegroundColor Red
        exit 10
    }
}

function Initialize-DotEnv {
    $envFile = Join-Path $RepoRoot '.env'
    if (-not (Test-Path $envFile)) {
        Copy-Item (Join-Path $RepoRoot '.env.example') $envFile
        Write-Host 'Created .env from .env.example (local-only values; .env is git-ignored).' -ForegroundColor Yellow
    }

    $values = @{}
    foreach ($line in Get-Content $envFile) {
        if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)\s*$') { $values[$Matches[1]] = $Matches[2] }
    }
    return $values
}

# The SDK image always follows global.json (single source of truth for the .NET version).
$globalJson = Get-Content (Join-Path $RepoRoot 'SouqSharm-BackEnd/SouqSharm/global.json') -Raw | ConvertFrom-Json
$env:DOTNET_SDK_VERSION = $globalJson.sdk.version

function Invoke-Compose {
    docker compose --profile tools @args
}

function Start-Log([string]$Name) {
    $path = Join-Path $TempDir "$Name.log"
    Start-Transcript -Path $path -Force | Out-Null
    return $path
}
