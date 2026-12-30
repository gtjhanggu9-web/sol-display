# Builds the Windows app and its tests with the compiler included in Windows. No downloads needed.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = "$root\build"
New-Item -ItemType Directory -Force $out | Out-Null
$core = "$PSScriptRoot\src\Engine\*.cs", "$PSScriptRoot\src\Net\*.cs", "$PSScriptRoot\src\Stream\*.cs"
$common = '/nologo', '/unsafe', '/optimize+', '/platform:x64', '/codepage:65001', '/r:System.Web.Extensions.dll', '/r:System.Security.dll'
$wpf = 'PresentationCore', 'PresentationFramework', 'WindowsBase', 'UIAutomationProvider', 'UIAutomationTypes' | ForEach-Object { "/r:$net\WPF\$_.dll" }
$wpf += '/r:System.Xaml.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', "/res:$PSScriptRoot\src\App\MainWindow.xaml,MainWindow.xaml"

function Invoke-Compiler([string[]]$Arguments) {
    & "$net\csc.exe" $Arguments
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
}

Invoke-Compiler ($common + $wpf + '/target:winexe' + "/out:$out\SolDisplay.exe" + $core + "$PSScriptRoot\src\App\Program.cs")
Invoke-Compiler ('/nologo', '/platform:x64', '/codepage:65001', "/out:$out\DriverSetup.exe", "$PSScriptRoot\src\DriverSetup\DriverSetup.cs")
Invoke-Compiler ($common + $wpf + '/main:UiRender' + "/out:$out\UiRender.exe" + $core + "$PSScriptRoot\src\App\Program.cs" + "$PSScriptRoot\tests\UiRender.cs")
foreach ($t in 'EngineBench', 'SecurityTests', 'StreamTest', 'DevHost', 'ExtendTest', 'ExtendStreamTest', 'ListTargets') {
    Invoke-Compiler ($common + '/r:System.Windows.Forms.dll' + '/r:System.Drawing.dll' + "/out:$out\$t.exe" + $core + "$PSScriptRoot\tests\$t.cs")
}
'Build OK'
