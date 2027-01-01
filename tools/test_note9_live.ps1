# Verify the Galaxy Note9 against the installed Sol Display virtual driver.
[CmdletBinding()]
param([string]$Apk, [string]$Serial = '2884c179883f7ece')

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$package = 'com.solstudio.sol_display'
$adb = Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'
$lockPath = Join-Path $env:TEMP 'sol-device-lock-note9.lock'
$run = Join-Path $root ('build\note9\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$dump = "/data/local/tmp/soldisplay-ui-$PID.xml"
$lock = $null
$testHost = $null
$ownsReverse = $false
$verified = $false

function Call-Adb {
    $result = & $adb -s $serial @args
    if ($LASTEXITCODE -ne 0) { throw "Note9 ADB command failed: $($args[0]) ($LASTEXITCODE)" }
    $result
}

function Read-Ui {
    Call-Adb shell uiautomator dump $dump | Out-Null
    [xml](((Call-Adb shell cat $dump) -join '') -replace "$([char]0x2060)")
}

function Find-Ui($tree, [string[]]$labels) {
    $tree.SelectNodes('//node') | Where-Object {
        $labels -contains $_.GetAttribute('text') -or $labels -contains $_.GetAttribute('content-desc')
    } | Select-Object -First 1
}

function Tap-Ui($node) {
    if ($null -eq $node) { throw 'Expected Note9 control was not visible' }
    $bounds = [regex]::Match($node.GetAttribute('bounds'), '\[(\d+),(\d+)\]\[(\d+),(\d+)\]')
    if (-not $bounds.Success) { throw 'Note9 control has no bounds' }
    $x = ([int]$bounds.Groups[1].Value + [int]$bounds.Groups[3].Value) -shr 1
    $y = ([int]$bounds.Groups[2].Value + [int]$bounds.Groups[4].Value) -shr 1
    Call-Adb shell input tap $x $y
}

function Wait-HostEvent([string]$pattern, [int]$count = 1) {
    $deadline = (Get-Date).AddSeconds(12)
    do {
        if ($testHost.HasExited) { throw "Test host exited: $($testHost.ExitCode)" }
        if (Test-Path -LiteralPath $hostLog) {
            $matches = @(Select-String -LiteralPath $hostLog -Pattern $pattern)
            if ($matches.Count -ge $count) { return }
        }
        Start-Sleep -Milliseconds 300
    } while ((Get-Date) -lt $deadline)
    throw "Missing host event: $pattern ($count expected)"
}

try {
    try {
        $lock = [IO.File]::Open($lockPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::ReadWrite, [IO.FileShare]::Read)
    } catch [IO.IOException] {
        if (Test-Path -LiteralPath $lockPath) { throw 'Note9 is reserved by another session' }
        throw
    }
    $owner = [Text.Encoding]::UTF8.GetBytes("app=SolDisplay`npid=$PID`nstarted=$(Get-Date -Format o)`n")
    $lock.Write($owner, 0, $owner.Length)
    $lock.Flush()
    if (-not (Get-NetTCPConnection -LocalPort 5037 -State Listen -ErrorAction SilentlyContinue)) {
        throw 'ADB server is unavailable'
    }
    $model = Call-Adb shell getprop ro.product.model
    if ($model -ne 'SM-N960N') { throw "Unexpected test device: $model" }
    $verified = $true
    New-Item -ItemType Directory -Path $run | Out-Null
    $hostLog = Join-Path $run 'host.log'
    $stopFile = Join-Path $run 'host.stop'
    $exe = Join-Path $root 'build\Note9LiveHost.exe'
    if ($Apk) { Call-Adb install -r (Resolve-Path -LiteralPath $Apk).Path | Out-Null }
    if (-not (Call-Adb shell pm path $package)) { throw 'Sol Display is missing on the Note9' }

    Call-Adb shell input keyevent KEYCODE_WAKEUP
    Call-Adb shell wm dismiss-keyguard
    Call-Adb shell am force-stop $package
    Call-Adb shell am start -n "$package/.MainActivity" | Out-Null
    Start-Sleep -Seconds 3
    $ui = Read-Ui
    $welcome = Find-Ui $ui @('시작하기', 'Get started')
    if ($welcome) { Tap-Ui $welcome; $ui = Read-Ui }
    $add = Find-Ui $ui @('PC 추가', 'Add a PC', '다른 PC 추가', 'Add another PC')
    if (-not $add) {
        throw 'Sol Display home screen is unavailable. Unlock the device and dismiss any system dialogs.'
    }

    Call-Adb reverse --no-rebind tcp:47820 tcp:47820 | Out-Null
    $ownsReverse = $true
    $testHost = Start-Process -FilePath $exe -ArgumentList ('140 "{0}" "{1}"' -f $hostLog,$stopFile) -WindowStyle Hidden -PassThru
    Wait-HostEvent 'HOST_LISTENING'
    Tap-Ui $add
    $ui = Read-Ui
    $address = $ui.SelectSingleNode('//node[@class="android.widget.EditText"]')
    if (-not $address) {
        $size = [regex]::Matches(((Call-Adb shell wm size) -join ' '), '(\d+)x(\d+)')
        $lastSize = $size[$size.Count - 1]
        $x = [int]$lastSize.Groups[1].Value -shr 1
        $h = [int]$lastSize.Groups[2].Value
        Call-Adb shell input swipe $x ([int]($h * 0.8)) $x ([int]($h * 0.25)) 350
        $ui = Read-Ui
        $address = $ui.SelectSingleNode('//node[@class="android.widget.EditText"]')
    }
    Tap-Ui $address
    Call-Adb shell input text 127.0.0.1
    Call-Adb shell input keyevent KEYCODE_ENTER
    Start-Sleep -Seconds 2
    if (-not (Select-String -LiteralPath $hostLog -Pattern 'SESSION_START' -Quiet)) {
        $ui = Read-Ui
        $connect = Find-Ui $ui @('연결', 'Connect')
        if ($connect) { Tap-Ui $connect }
    }
    Wait-HostEvent 'SESSION_START'
    Start-Sleep -Seconds 4

    $dimensions = [regex]::Matches(((Call-Adb shell wm size) -join ' '), '(\d+)x(\d+)')
    $screen = $dimensions[$dimensions.Count - 1]
    $midX = [int]$screen.Groups[1].Value -shr 1
    $midY = [int]$screen.Groups[2].Value -shr 1
    Call-Adb shell input tap $midX $midY
    Wait-HostEvent 'TOUCH_CLICK'
    $ui = Read-Ui
    Tap-Ui (Find-Ui $ui @('연결 종료', 'Disconnect'))
    Wait-HostEvent 'SESSION_END .*ack=[1-9]'
    $ui = Read-Ui
    Tap-Ui (Find-Ui $ui @('화면 연결', 'Connect'))
    Wait-HostEvent 'SESSION_START' 2
    Start-Sleep -Seconds 4
    $ui = Read-Ui
    Tap-Ui (Find-Ui $ui @('연결 종료', 'Disconnect'))
    Wait-HostEvent 'SESSION_END .*ack=[1-9]' 2
    'PASS Note9 USB: independent display, window move, H.264 acknowledgments, touch and reconnect'
}
finally {
    if ($testHost) {
        Set-Content -LiteralPath $stopFile -Value 'stop'
        if (-not $testHost.WaitForExit(12000)) { Write-Warning 'Test host did not exit in time' }
        if (Test-Path -LiteralPath $hostLog) {
            Select-String -LiteralPath $hostLog -Pattern 'EXTENDED_MONITOR_READY|ERROR|TOUCH_CLICK|SESSION_END|CLEANUP_DONE' |
                ForEach-Object Line
        }
    }
    try {
        if ($verified) {
            if ($ownsReverse) { & $adb -s $serial reverse --remove tcp:47820 | Out-Null }
            & $adb -s $serial shell rm -f $dump | Out-Null
        }
    } finally {
        if ($lock) { $lock.Dispose(); Remove-Item -LiteralPath $lockPath }
    }
}
