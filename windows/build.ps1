# Builds the Windows app and its tests with the compiler included in Windows. No downloads needed.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = "$root\build"
New-Item -ItemType Directory -Force $out | Out-Null
$core = "$PSScriptRoot\src\Engine\*.cs", "$PSScriptRoot\src\Net\*.cs", "$PSScriptRoot\src\Stream\*.cs"
$appSrc = "$PSScriptRoot\src\App\*.cs"
$common = '/nologo', '/unsafe', '/optimize+', '/platform:x64', '/codepage:65001', '/r:System.Web.Extensions.dll', '/r:System.Security.dll'
$wpf = 'PresentationCore', 'PresentationFramework', 'WindowsBase', 'UIAutomationProvider', 'UIAutomationTypes' | ForEach-Object { "/r:$net\WPF\$_.dll" }
$wpf += '/r:System.Xaml.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', "/res:$PSScriptRoot\src\App\MainWindow.xaml,MainWindow.xaml", "/res:$PSScriptRoot\..\brand\two-screens.png,two-screens.png", "/res:$PSScriptRoot\..\brand\windows\64.png,mark.png"

# Windows icon container holding the ready-made PNG sizes.
$sizes = 16, 20, 24, 32, 48, 64, 256
$images = @($sizes | ForEach-Object { , [IO.File]::ReadAllBytes("$PSScriptRoot\..\brand\windows\$_.png") })
$ico = New-Object IO.BinaryWriter ([IO.File]::Create("$out\SolDisplay.ico"))
$ico.Write([uint16]0); $ico.Write([uint16]1); $ico.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $ico.Write([byte]($sizes[$i] % 256)); $ico.Write([byte]($sizes[$i] % 256)); $ico.Write([uint16]0)
    $ico.Write([uint16]1); $ico.Write([uint16]32); $ico.Write([uint32]$images[$i].Length); $ico.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $ico.Write([byte[]]$image) }
$ico.Close()

function Invoke-Compiler([string[]]$Arguments) {
    & "$net\csc.exe" $Arguments
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
}

Invoke-Compiler ($common + $wpf + '/target:winexe' + "/win32icon:$out\SolDisplay.ico" + "/out:$out\SolDisplay.exe" + $core + $appSrc)
Invoke-Compiler ('/nologo', '/platform:x64', '/codepage:65001', "/out:$out\DriverSetup.exe", "$PSScriptRoot\src\DriverSetup\DriverSetup.cs")
Invoke-Compiler ($common + $wpf + '/main:UiRender' + "/out:$out\UiRender.exe" + $core + $appSrc + "$PSScriptRoot\tests\UiRender.cs")
foreach ($t in 'EngineBench', 'SecurityTests', 'StreamTest', 'DevHost', 'ExtendTest', 'ExtendStreamTest', 'ListTargets', 'DiscoveryTest', 'Note9LiveHost') {
    Invoke-Compiler ($common + '/r:System.Windows.Forms.dll' + '/r:System.Drawing.dll' + "/out:$out\$t.exe" + $core + "$PSScriptRoot\tests\$t.cs")
}
if (Test-Path "$PSScriptRoot\driver\x64") {
    New-Item -ItemType Directory -Force "$out\driver\x64" | Out-Null
    Copy-Item -Force "$PSScriptRoot\driver\x64\*" "$out\driver\x64\"
    if (Test-Path "$PSScriptRoot\driver\LICENSE-VirtualDisplayDriver.txt") {
        Copy-Item -Force "$PSScriptRoot\driver\LICENSE-VirtualDisplayDriver.txt" "$out\driver\"
    }
}

# Build branded standalone Windows installer (SolDisplaySetup.exe) with embedded payload ZIP.
$stage = "$out\installer-stage"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force "$stage\driver\x64" | Out-Null
Copy-Item -Force "$out\SolDisplay.exe", "$out\DriverSetup.exe" $stage
if (Test-Path "$out\driver\x64") { Copy-Item -Force "$out\driver\x64\*" "$stage\driver\x64\" }
if (Test-Path "$out\driver\LICENSE-VirtualDisplayDriver.txt") { Copy-Item -Force "$out\driver\LICENSE-VirtualDisplayDriver.txt" "$stage\driver\" }
$payloadZip = "$out\payload.zip"
if (Test-Path $payloadZip) { Remove-Item -Force $payloadZip }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Remove-Item -Recurse -Force $stage

$instRefs = @('/nologo', '/optimize+', '/platform:x64', '/codepage:65001', '/target:winexe', "/win32icon:$out\SolDisplay.ico",
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll', '/r:System.Xaml.dll',
    "/res:$payloadZip,payload.zip", "/res:$PSScriptRoot\..\brand\windows\64.png,mark.png")
$instRefs += ('PresentationCore', 'PresentationFramework', 'WindowsBase' | ForEach-Object { "/r:$net\WPF\$_.dll" })
Invoke-Compiler ($instRefs + "/out:$out\SolDisplaySetup.exe" + "$PSScriptRoot\src\Installer\Installer.cs")
$hash = (Get-FileHash "$out\SolDisplaySetup.exe" -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$out\SolDisplaySetup.exe.sha256" -Value "$hash  SolDisplaySetup.exe" -Encoding Ascii
"Build OK (Installer SHA-256: $hash)"
