param(
    [Parameter(Mandatory=$true)] [string] $ExePath,
    [Parameter(Mandatory=$true)] [ValidatePattern('^[0-9A-Fa-f]{40}$')] [string] $CertificateThumbprint
)
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $ExePath).Path
if ([IO.Path]::GetFileName($exe) -ne 'axl_validator.exe') { throw 'Expected an AXL Validator executable.' }
# The authorized code-signing certificate must already exist in the current user's store.
# This script intentionally does not accept or transmit PFX passwords.
signtool sign /fd SHA256 /tr https://timestamp.digicert.com /td SHA256 /sha1 $CertificateThumbprint $exe
if ($LASTEXITCODE -ne 0) { throw 'Signing failed.' }
signtool verify /pa /v $exe
if ($LASTEXITCODE -ne 0) { throw 'Signature verification failed.' }
