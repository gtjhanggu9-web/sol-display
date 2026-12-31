# Puts the value of the Buildkite secret SOLDISPLAY_IOS on the clipboard without showing it.
# Usage: copy_ios_secret.ps1 -KeyFile <AuthKey_XXXXXXXXXX.p8> -IssuerId <uuid>
param([Parameter(Mandatory)][string]$KeyFile, [Parameter(Mandatory)][string]$IssuerId, [string]$TeamId = '9NFJ9FW2N8')
$ErrorActionPreference = 'Stop'
if ((Split-Path $KeyFile -Leaf) -notmatch '^AuthKey_([A-Z0-9]{10})\.p8$') { throw 'KeyFile must be named AuthKey_<key id>.p8' }
$plist = Join-Path (Split-Path $PSScriptRoot) 'mobile\ios\Runner\GoogleService-Info.plist'
[ordered]@{
    team_id          = $TeamId
    key_id           = $Matches[1]
    issuer_id        = $IssuerId.Trim().ToLower()
    p8_b64           = [Convert]::ToBase64String([IO.File]::ReadAllBytes($KeyFile))
    google_plist_b64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($plist))
} | ConvertTo-Json -Compress | Set-Clipboard
Write-Host 'Copied. Paste it as the value of the Buildkite secret SOLDISPLAY_IOS, then run: Set-Clipboard $null'