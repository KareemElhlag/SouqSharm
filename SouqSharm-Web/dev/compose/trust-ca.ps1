<#
  OPTIONAL and only after you approve it. Installs Caddy's local root CA for THIS project in the Windows
  "Current User > Trusted Root" store so https://localhost:8443 shows no warning. It never turns checks off.
    powershell -ExecutionPolicy Bypass -File trust-ca.ps1            # asks for confirmation
    powershell -ExecutionPolicy Bypass -File trust-ca.ps1 -Remove    # removes it again
  Windows shows its own confirmation dialog for the store change.
#>
param([switch]$Remove)
. (Join-Path $PSScriptRoot 'common.ps1')
$out = Join-Path $ComposeDir 'out'
New-Item -ItemType Directory -Force $out | Out-Null
$cert = Join-Path $out 'souqsharm-web-local-root.crt'

if ($Remove) {
    Get-ChildItem Cert:\CurrentUser\Root | Where-Object { $_.Subject -like '*Caddy Local Authority*' -and $_.FriendlyName -eq 'souqsharm-web-local' } | Remove-Item
    Write-Host 'Removed.'; exit 0
}
Invoke-Compose cp gateway:/data/caddy/pki/authorities/local/root.crt $cert
$x = New-Object Security.Cryptography.X509Certificates.X509Certificate2 $cert
Write-Host "Subject    : $($x.Subject)"
Write-Host "Thumbprint : $($x.Thumbprint)"
Write-Host "Valid until: $($x.NotAfter)"
$answer = Read-Host 'Trust this certificate for your Windows user? Type YES to continue'
if ($answer -ne 'YES') { Write-Host 'Not trusted. Nothing changed.'; exit 0 }
Import-Certificate -FilePath $cert -CertStoreLocation Cert:\CurrentUser\Root | ForEach-Object { $_.FriendlyName = 'souqsharm-web-local' }
Write-Host 'Trusted. Restart the browser. Undo with: trust-ca.ps1 -Remove'
