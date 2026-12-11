<#
  Build and start the whole merged stack (database, migrations, API, Next, React apps, HTTPS gateway).
    powershell -ExecutionPolicy Bypass -File up.ps1
  Equivalent one command from the repository root: docker compose up -d --build --wait
  Asks for the first local admin only when ADMIN_EMAIL is empty in the root .env.
  Expected end: "READY  https://localhost:8443". Never trusts a certificate.
#>
. (Join-Path $PSScriptRoot 'common.ps1')

Write-Host "=== 1. local settings (root .env, git-ignored)"
if (-not (Test-Path $EnvFile)) {
    Copy-Item (Join-Path $RepoRoot '.env.example') $EnvFile
    Write-Host '.env created from .env.example (local-only values).'
}
$values = Read-EnvFile
if (-not $values['ADMIN_EMAIL']) {
    $adminEmail = Read-Host 'Local admin email (disposable, e.g. p1-admin@example.test)'
    $adminPhone = Read-Host 'Local admin phone, international (fake is fine, e.g. +201000000001)'
    $adminPassword = Read-SecretText 'Local admin password (at least 12 characters, hidden)'
    if ($adminPassword.Length -lt 12) { throw 'Password too short.' }
    $lines = Get-Content $EnvFile | Where-Object { $_ -notmatch '^(ADMIN_EMAIL|ADMIN_PHONE|ADMIN_PASSWORD)=' }
    $lines += "ADMIN_EMAIL=$adminEmail", "ADMIN_PHONE=$adminPhone", "ADMIN_PASSWORD=$adminPassword"
    Set-Content -Path $EnvFile -Value $lines -Encoding ascii
    Write-Host 'Admin values written to .env (not shown). Remove ADMIN_PASSWORD after first start.'
}

Write-Host "`n=== 2. build and start everything (migrations run before the API)"
Invoke-Compose up -d --build --wait
Write-Host "`nREADY  $Origin"
Write-Host 'Next: trust-ca.ps1 (asks first), then open the URL.'
