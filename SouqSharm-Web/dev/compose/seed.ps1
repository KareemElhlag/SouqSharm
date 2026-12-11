<#
  Create disposable fixtures through the real API: store categories, 25 stores (some Closed, some waiting for
  review), a staff member WITHOUT stores.manage, and a merchant account. Passwords are typed here (hidden),
  passed to the container through the process environment, and never printed or written to a file.
    powershell -ExecutionPolicy Bypass -File seed.ps1
  Expected end: "n/n steps OK" (a FAIL line names the refused step and the API code).
#>
. (Join-Path $PSScriptRoot 'common.ps1')
$values = Read-EnvFile
if (-not $values['ADMIN_EMAIL']) { throw 'Run up.ps1 first.' }
$env:SEED_ADMIN_EMAIL = $values['ADMIN_EMAIL']
$env:SEED_ADMIN_PASSWORD = $values['ADMIN_PASSWORD']
$env:SEED_LIMITED_EMAIL = Read-Host 'Staff without stores.manage: email (e.g. p1-nostores@example.test)'
$env:SEED_LIMITED_PHONE = Read-Host 'Staff without stores.manage: phone (e.g. +201000000002)'
$env:SEED_LIMITED_PASSWORD = Read-SecretText 'Staff without stores.manage: password (hidden)'
$env:SEED_MERCHANT_EMAIL = Read-Host 'Merchant: email (e.g. p1-merchant@example.test)'
$env:SEED_MERCHANT_PHONE = Read-Host 'Merchant: phone (e.g. +201000000003)'
$env:SEED_MERCHANT_PASSWORD = Read-SecretText 'Merchant: password (hidden)'
try {
    Invoke-Compose exec -T -e SEED_ADMIN_EMAIL -e SEED_ADMIN_PASSWORD -e SEED_LIMITED_EMAIL -e SEED_LIMITED_PHONE -e SEED_LIMITED_PASSWORD -e SEED_MERCHANT_EMAIL -e SEED_MERCHANT_PHONE -e SEED_MERCHANT_PASSWORD onboarding node /w/dev/compose/seed.mjs
} finally {
    Get-ChildItem Env:SEED_* | Remove-Item
}
