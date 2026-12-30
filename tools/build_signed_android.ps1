# Builds signed Android Release AAB & APK using the DPAPI-protected upload keystore outside the repo.
$ErrorActionPreference = 'Stop'
$keyDir = "$env:USERPROFILE\.soldisplay-keys"
$jks = "$keyDir\upload.jks"
$dpapi = "$keyDir\upload.password.dpapi"
if (-not (Test-Path $jks) -or -not (Test-Path $dpapi)) {
    throw "Missing Sol Display upload keystore in $keyDir"
}
Add-Type -AssemblyName System.Security
$pwdBytes = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($dpapi), $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
$env:SOL_UPLOAD_STORE_FILE = $jks
$env:SOL_UPLOAD_KEY_ALIAS = 'upload'
$env:SOL_UPLOAD_STORE_PASSWORD = [Text.Encoding]::UTF8.GetString($pwdBytes)
$env:SOL_UPLOAD_KEY_PASSWORD = $env:SOL_UPLOAD_STORE_PASSWORD
[Array]::Clear($pwdBytes, 0, $pwdBytes.Length)

$root = Split-Path $PSScriptRoot
Push-Location "$root\mobile"
try {
    flutter build appbundle --release @args
    if ($LASTEXITCODE -ne 0) { throw "AAB build failed" }
    flutter build apk --release @args
    if ($LASTEXITCODE -ne 0) { throw "APK build failed" }
}
finally {
    Remove-Item Env:SOL_UPLOAD_STORE_PASSWORD, Env:SOL_UPLOAD_KEY_PASSWORD, Env:SOL_UPLOAD_STORE_FILE, Env:SOL_UPLOAD_KEY_ALIAS -ErrorAction SilentlyContinue
    Pop-Location
}
'Signed Android release build OK'
