param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [string]$SignToolPath
)

# Development entry point. Reuse both existing installers; keep the active Windows
# registration at its present protected path and never copy personal word files.
$ErrorActionPreference = 'Stop'
$shellPath = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
if ($SignToolPath) { $SignToolPath = (Get-Item -LiteralPath $SignToolPath).FullName }
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $arguments = '-NoProfile -ExecutionPolicy RemoteSigned -File "{0}" -Configuration {1}' -f $PSCommandPath, $Configuration
    if ($SignToolPath) { $arguments += (' -SignToolPath "{0}"' -f $SignToolPath) }
    $worker = Start-Process -FilePath $shellPath -Verb RunAs -WindowStyle Hidden -PassThru -ArgumentList $arguments
    # Start-Process -Wait also waits for descendants, including the reopened GUI.
    $worker.WaitForExit()
    exit $worker.ExitCode
}
. (Join-Path $PSScriptRoot 'SoftKey.Update.ps1')
. (Join-Path $PSScriptRoot 'SoftKey.Logon.Installation.ps1')
$mainRoot = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'SoftKey-UIAccess-Test'
$logonRoot = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'SoftKey-Logon-Test'
$reportPath = Join-Path $PSScriptRoot 'obj\UIAccessTest\paired-update-result.json'
$thumbprint = '093405919B8DF0EF0F13D124D7DB22FE685979BB'
$machine = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64)
$user = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::CurrentUser, [Microsoft.Win32.RegistryView]::Registry64)
$users = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::Users, [Microsoft.Win32.RegistryView]::Registry64)
$context = @{ Backup = $null; Hashes = @{}; Recovered = $false; Separate = $false }
$desktopSettingsPath = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'SoftKey\settings.json'
$logonFiles = @('SoftKey.Logon.exe','SoftKey.Logon.dll','SoftKey.Logon.deps.json','SoftKey.Logon.runtimeconfig.json',
    'SoftKey.Locked.exe','SoftKey.Locked.dll','SoftKey.Locked.deps.json','SoftKey.Locked.runtimeconfig.json','logon-settings.json')
function Invoke-UpdateChild([string]$Script, [string[]]$Options) {
    & $shellPath -NoProfile -ExecutionPolicy RemoteSigned -File (Join-Path $PSScriptRoot $Script) @Options
    if ($LASTEXITCODE -ne 0) { throw ($Script + ' failed with exit code ' + $LASTEXITCODE) }
}
function Assert-UpdateFile([string]$Path) {
    if ((Get-Item -LiteralPath $Path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'An update path must not be a link.' }
    if ([IO.Path]::GetExtension($Path) -in '.exe','.dll') {
        $signature = Get-AuthenticodeSignature -LiteralPath $Path
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $thumbprint) { throw ('Invalid signed component: ' + $Path) }
    }
}
function Read-DesktopSettings([string]$Path) {
    try {
        $file = Get-Item -LiteralPath $Path -ErrorAction Stop
        if ($file.Length -gt 65536 -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) { return }
        Get-Content -Raw -LiteralPath $Path | ConvertFrom-Json -ErrorAction Stop
    }
    catch { return }
}
function Initialize-KeyboardSpacing {
    $key = $machine.OpenSubKey('SOFTWARE\SoftKey', $true)
    try {
        if ($key -and $null -ne ($stored = $key.GetValue('KeyboardSpacing'))) {
            if ($stored -is [byte[]] -and $stored.Length -eq 2 -and $stored[0] -le 12 -and $stored[1] -le 12 -and
                ($stored[0] -lt 3 -or $stored[1] -lt 3)) {
                $gap = [byte[]]@([Math]::Max(3, [int]$stored[0]), [Math]::Max(3, [int]$stored[1]))
                $key.SetValue('KeyboardSpacing', $gap, [Microsoft.Win32.RegistryValueKind]::Binary)
            }
            return
        }
    }
    finally { if ($key) { $key.Dispose() } }

    foreach ($path in @($desktopSettingsPath, ($desktopSettingsPath + '.bak'))) {
        $settings = Read-DesktopSettings $path
        if ($null -eq $settings) { continue }
        if ($settings.HasPersonalKeyboardLayout -eq $true) { return }
        $horizontal = $settings.HorizontalKeyGap
        $vertical = $settings.VerticalKeyGap
        if ($null -eq $horizontal -and $null -eq $vertical) { return }
        if (($null -ne $horizontal -and $horizontal -isnot [int] -and $horizontal -isnot [long]) -or
            ($null -ne $vertical -and $vertical -isnot [int] -and $vertical -isnot [long])) { continue }
        $gap = foreach ($value in @($horizontal, $vertical)) {
            if ($null -eq $value) { 4 }
            else { [Math]::Min(12, [Math]::Max(3L, [long]$value)) }
        }
        $key = $machine.CreateSubKey('SOFTWARE\SoftKey')
        try {
            if ($null -eq $key.GetValue('KeyboardSpacing')) {
                $key.SetValue('KeyboardSpacing', [byte[]]$gap, [Microsoft.Win32.RegistryValueKind]::Binary)
            }
        }
        finally { $key.Dispose() }
        return
    }
}
function Initialize-AutoclickTiming {
    $key = $machine.CreateSubKey('SOFTWARE\SoftKey')
    try {
        if ($null -ne $key.GetValue('AutoclickTiming')) { return }
        foreach ($path in @($desktopSettingsPath, ($desktopSettingsPath + '.bak'))) {
            $settings = Read-DesktopSettings $path
            $delay = $settings.DwellMs
            $tolerance = $settings.JitterPx
            if (($delay -isnot [int] -and $delay -isnot [long]) -or ($tolerance -isnot [int] -and $tolerance -isnot [long])) { continue }
            $delay = [Math]::Min(5000L, [Math]::Max(200L, $delay))
            $tolerance = [Math]::Min(100L, [Math]::Max(2L, $tolerance))
            [byte[]]$timing = @(($delay -band 255), ($delay -shr 8), $tolerance)
            $filter = $settings.MotionFilter
            if (($filter -is [int] -or $filter -is [long]) -and $filter -in 1, 2) { $timing += [byte]$filter }
            if (($filter -is [int] -or $filter -is [long]) -and $filter -eq 3) {
                $distance = $settings.CustomMotion.RecentDistancePx
                $period = $settings.CustomMotion.RecentPeriodMs
                $directional = $settings.CustomMotion.DirectionalDistancePx
                $gap = $settings.CustomMotion.DirectionalGapMs
                $nonIntegers = @(@($distance, $period, $directional, $gap) | Where-Object { $_ -isnot [int] -and $_ -isnot [long] })
                if ($nonIntegers.Count -eq 0 -and $distance -ge 2 -and $distance -le 40 -and $directional -ge 2 -and $directional -le 40 -and
                    $period -ge 80 -and $period -le 500 -and $gap -ge 80 -and $gap -le 500) {
                    $timing += [byte[]]@(3, $distance, ($period -band 255), ($period -shr 8), $directional, ($gap -band 255), ($gap -shr 8))
                }
            }
            $key.SetValue('AutoclickTiming', $timing, [Microsoft.Win32.RegistryValueKind]::Binary)
            return
        }
    }
    finally { $key.Dispose() }
}
function Initialize-KeyboardArea {
    $key = $machine.CreateSubKey('SOFTWARE\SoftKey')
    try {
        if ($null -ne $key.GetValue('KeyboardAreaSize')) { return $true }
        # The reopened desktop keyboard saves its laid-out key area after the startup render.
        for ($attempt = 0; $attempt -lt 10; $attempt++) {
            $settings = Read-DesktopSettings $desktopSettingsPath
            $width = $settings.KeyboardArea.Width
            $height = $settings.KeyboardArea.Height
            if (($width -is [int] -or $width -is [long]) -and ($height -is [int] -or $height -is [long]) -and
                $width -ge 160 -and $width -le 4096 -and $height -ge 90 -and $height -le 2160) {
                $bytes = [byte[]]@(($width -band 255), ($width -shr 8), ($height -band 255), ($height -shr 8))
                $key.SetValue('KeyboardAreaSize', $bytes, [Microsoft.Win32.RegistryValueKind]::Binary)
                return $true
            }
            Start-Sleep -Milliseconds 200
        }
        return $false
    }
    finally { $key.Dispose() }
}
function Initialize-DragKeySize {
    $key = $machine.CreateSubKey('SOFTWARE\SoftKey')
    try {
        if ($null -ne $key.GetValue('SmallDragKeyIcons')) { return }
        foreach ($path in @($desktopSettingsPath, ($desktopSettingsPath + '.bak'))) {
            $settings = Read-DesktopSettings $path
            if ($null -eq $settings) { continue }
            $small = $settings.SmallDragKeyIcons -is [bool] -and $settings.SmallDragKeyIcons
            $key.SetValue('SmallDragKeyIcons', [int]$small, [Microsoft.Win32.RegistryValueKind]::DWord)
            return
        }
    }
    finally { $key.Dispose() }
}
function ConvertTo-ThemeEnumIndex($value, [string[]]$names, [int]$maxValue) {
    if ($value -is [int] -or $value -is [long]) {
        if ($value -ge 0 -and $value -le $maxValue) { return [int]$value }
        return 0
    }
    if ($value -is [string]) {
        for ($i = 0; $i -lt $names.Length; $i++) {
            if ($value -ieq $names[$i]) { return $i }
        }
    }
    return 0
}
function ConvertTo-WindowsThemeAccent {
    $dwm = $user.OpenSubKey('Software\Microsoft\Windows\DWM')
    try {
        if ($null -eq $dwm) { return $null }
        $raw = $dwm.GetValue('AccentColor')
        if ($raw -is [int]) {
            $r = $raw -band 0xFF
            $g = ($raw -shr 8) -band 0xFF
            $b = ($raw -shr 16) -band 0xFF
        }
        else {
            $raw = $dwm.GetValue('ColorizationColor')
            if ($raw -isnot [int]) { return $null }
            $r = ($raw -shr 16) -band 0xFF
            $g = ($raw -shr 8) -band 0xFF
            $b = $raw -band 0xFF
        }
    }
    finally { if ($null -ne $dwm) { $dwm.Dispose() } }
    $rf = $r / 255.0; $gf = $g / 255.0; $bf = $b / 255.0
    $max = [Math]::Max($rf, [Math]::Max($gf, $bf))
    $min = [Math]::Min($rf, [Math]::Min($gf, $bf))
    $chroma = $max - $min
    if ($chroma -lt 0.08 -or ($max -gt 0 -and ($chroma / $max) -lt 0.14)) { return 0 }
    if ($max -eq $rf) { $hue = (($gf - $bf) / $chroma) % 6.0 }
    elseif ($max -eq $gf) { $hue = ($bf - $rf) / $chroma + 2.0 }
    else { $hue = ($rf - $gf) / $chroma + 4.0 }
    $hue *= 60.0
    if ($hue -lt 0) { $hue += 360.0 }
    $anchors = @(
        @{ Index = 3; Hue = 28.0 },
        @{ Index = 2; Hue = 172.0 },
        @{ Index = 0; Hue = 212.0 },
        @{ Index = 1; Hue = 268.0 },
        @{ Index = 4; Hue = 342.0 }
    )
    $best = 0; $bestDist = [double]::MaxValue
    foreach ($a in $anchors) {
        $diff = [Math]::Abs($hue - $a.Hue)
        $dist = [Math]::Min($diff, 360.0 - $diff)
        if ($dist -lt $bestDist) { $bestDist = $dist; $best = $a.Index }
    }
    return $best
}
function ConvertTo-KeyFinishBits($finish) {
    if ($null -eq $finish) { return 0 }
    # Match SignInThemeSettings.EncodeFinish. Missing controls inherit the profile.
    $profile = ConvertTo-ThemeEnumIndex $finish.Profile @('Standard','Mechanical','Porcelain','Nordic') 3
    $digits = 0
    foreach ($name in @('Dish','Rounding','Shadow','Gloss')) {
        $digits *= 7
        $value = $finish.$name
        if ($value -is [int] -or $value -is [long] -or $value -is [double]) {
            $bounded = [Math]::Max(0.0, [Math]::Min(100.0, [double]$value))
            $digits += 1 + [int][Math]::Round($bounded / 20.0, [MidpointRounding]::AwayFromZero)
        }
    }
    return (($digits * 4 + $profile) -shl 18)
}
function ConvertTo-KeyDetailsBits($details, [int]$style, [int]$profile) {
    if ($null -eq $details) { return 0 }
    # Match SignInThemeSettings.EncodeDetails(details.Validated(style, profile)).
    $defaultAccentEsc = ($style -ne 2)
    $defaultHoming = ($style -ne 2)
    $defaultMatte = ($profile -eq 1 -or $profile -eq 3)
    $bits = 0
    if ($details.AccentEsc -is [bool] -and $details.AccentEsc -ne $defaultAccentEsc) {
        $bits = $bits -bor $(if ($details.AccentEsc) { 2 } else { 1 })
    }
    if ($details.HomingMarks -is [bool] -and $details.HomingMarks -ne $defaultHoming) {
        $bits = $bits -bor ($(if ($details.HomingMarks) { 2 } else { 1 }) -shl 2)
    }
    if ($details.MatteTexture -is [bool] -and $details.MatteTexture -ne $defaultMatte) {
        $bits = $bits -bor ($(if ($details.MatteTexture) { 2 } else { 1 }) -shl 4)
    }
    if ($details.BoldLegends -is [bool] -and $details.BoldLegends) { $bits = $bits -bor (1 -shl 6) }
    if ($details.TopLeftLegends -is [bool] -and $details.TopLeftLegends) { $bits = $bits -bor (1 -shl 7) }
    if ($details.LeftLight -is [bool] -and $details.LeftLight) { $bits = $bits -bor (1 -shl 8) }
    return $bits
}
function Initialize-SignInTheme {
    $key = $machine.CreateSubKey('SOFTWARE\SoftKey')
    try {
        $installedTheme = $key.GetValue('Theme')
        $installedDetails = $key.GetValue('ThemeDetails')
        foreach ($path in @($desktopSettingsPath, ($desktopSettingsPath + '.bak'))) {
            $settings = Read-DesktopSettings $path
            if ($null -eq $settings) { continue }
            if ($settings.DarkTheme -isnot [bool] -and $null -eq $settings.Appearance) { continue }
            $dark = $settings.DarkTheme -is [bool] -and $settings.DarkTheme
            $appearance = $settings.Appearance
            $accent = 0; $contrast = 0; $feedback = 0; $style = 0; $depthBits = 0; $followWindows = $false
            if ($null -ne $appearance) {
                $accent = ConvertTo-ThemeEnumIndex $appearance.Accent @('Slate','Lavender','Petrol','Copper','Burgundy') 4
                $contrast = ConvertTo-ThemeEnumIndex $appearance.Contrast @('Standard','Soft','Strong') 2
                $feedback = ConvertTo-ThemeEnumIndex $appearance.Feedback @('Standard','Subtle','Clear') 2
                $style = ConvertTo-ThemeEnumIndex $appearance.Style @('Obsidian','Retro','Classic') 2
                if ($null -ne $appearance.Depth3D -and ($appearance.Depth3D -is [int] -or $appearance.Depth3D -is [long] -or $appearance.Depth3D -is [double])) {
                    $clampedDepth = [Math]::Max(0.0, [Math]::Min(100.0, [double]$appearance.Depth3D))
                    $snappedDepth = [int]([Math]::Round($clampedDepth / 10.0, [MidpointRounding]::AwayFromZero) * 10)
                    if ($snappedDepth -ne 60) {
                        $depthBits = ([int]($snappedDepth / 10) + 1) -shl 14
                    }
                }
                if ($appearance.FollowWindows -is [bool] -and $appearance.FollowWindows) {
                    $followWindows = $true
                    $personalize = $user.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Themes\Personalize')
                    try {
                        if ($null -ne $personalize -and $personalize.GetValue('AppsUseLightTheme') -eq 0) { $dark = $true }
                        elseif ($null -ne $personalize -and $personalize.GetValue('AppsUseLightTheme') -eq 1) { $dark = $false }
                    }
                    finally { if ($null -ne $personalize) { $personalize.Dispose() } }
                    $winAccent = ConvertTo-WindowsThemeAccent
                    if ($null -ne $winAccent) { $accent = [int]$winAccent }
                }
            }
            $encoded = 0x1000 -bor ([int]$dark) -bor ($accent -shl 1) -bor ($contrast -shl 4) -bor ($feedback -shl 6) -bor ($style -shl 9) -bor $depthBits
            $encoded = $encoded -bor (ConvertTo-KeyFinishBits $appearance.Finish)
            if ($followWindows) { $encoded = $encoded -bor 0x0100 }
            if ($installedTheme -isnot [int] -or $installedTheme -ne $encoded) {
                $key.SetValue('Theme', $encoded, [Microsoft.Win32.RegistryValueKind]::DWord)
            }
            $profileIndex = if ($null -ne $appearance -and $null -ne $appearance.Finish) {
                ConvertTo-ThemeEnumIndex $appearance.Finish.Profile @('Standard','Mechanical','Porcelain','Nordic') 3
            } else { 0 }
            $detailsBits = if ($null -ne $appearance) {
                ConvertTo-KeyDetailsBits $appearance.Details $style $profileIndex
            } else { 0 }
            if ($detailsBits -ne 0) {
                if ($installedDetails -isnot [int] -or $installedDetails -ne $detailsBits) {
                    $key.SetValue('ThemeDetails', $detailsBits, [Microsoft.Win32.RegistryValueKind]::DWord)
                }
            }
            elseif ($null -ne $installedDetails) {
                $key.DeleteValue('ThemeDetails', $false)
            }
            if ($followWindows) {
                $liveKey = $machine.CreateSubKey('SOFTWARE\SoftKey\LiveTheme')
                try {
                    $security = [System.Security.AccessControl.RegistrySecurity]::new()
                    $security.SetAccessRuleProtection($true, $false)
                    $full = [System.Security.AccessControl.RegistryRights]::FullControl
                    $userRights = [System.Security.AccessControl.RegistryRights]::ReadKey -bor [System.Security.AccessControl.RegistryRights]::SetValue
                    $allow = [System.Security.AccessControl.AccessControlType]::Allow
                    $security.AddAccessRule([System.Security.AccessControl.RegistryAccessRule]::new(
                        [System.Security.Principal.SecurityIdentifier]::new([System.Security.Principal.WellKnownSidType]::LocalSystemSid, $null), $full, $allow))
                    $security.AddAccessRule([System.Security.AccessControl.RegistryAccessRule]::new(
                        [System.Security.Principal.SecurityIdentifier]::new([System.Security.Principal.WellKnownSidType]::BuiltinAdministratorsSid, $null), $full, $allow))
                    $security.AddAccessRule([System.Security.AccessControl.RegistryAccessRule]::new($identity.User, $userRights, $allow))
                    $liveKey.SetAccessControl($security)
                    $liveKey.SetValue('Dark', [int]$dark, [Microsoft.Win32.RegistryValueKind]::DWord)
                    $liveKey.SetValue('Accent', [int]$accent, [Microsoft.Win32.RegistryValueKind]::DWord)
                }
                finally { $liveKey.Dispose() }
            }
            return
        }
    }
    finally { $key.Dispose() }
}
try {
    if (Get-Process -Name SoftKey -ErrorAction SilentlyContinue) { throw 'Close SoftKey before updating.' }
    if ((Test-Path -LiteralPath (Join-Path $mainRoot '.update-pending.json')) -or
        (Test-Path -LiteralPath (Join-Path $mainRoot '.update-pending-v2.json'))) {
        throw 'En tidigare SoftKey-uppdatering väntar på återställning vid Windows-start.'
    }
    $at = $machine.OpenSubKey("$script:SoftKeyAccessibilityPath\ATs\$script:SoftKeyLogonAtName")
    try { $registeredExe = if ($at) { $at.GetValue('StartExe', '') } else { '' } }
    finally { if ($at) { $at.Dispose() } }
    $enabled = @()
    foreach ($hive in @($machine,$user)) {
        $key = $hive.OpenSubKey($script:SoftKeyAccessibilityPath)
        try { $value = if ($key) { $key.GetValue('Configuration', $null) } else { $null } }
        finally { if ($key) { $key.Dispose() } }
        $enabled += (@((Get-SoftKeyLogonAtList $value) | Where-Object { $_.Trim() -ieq $script:SoftKeyLogonAtName }).Count -gt 0)
    }
    if ($enabled[0] -ne $enabled[1]) { throw 'The existing sign-in choices disagree. No update was started.' }
    if ($enabled[0]) {
        if ($registeredExe -ieq (Join-Path $logonRoot 'SoftKey.Logon.exe')) { $context.Separate = $true }
        elseif ($registeredExe -ine (Join-Path $mainRoot 'SoftKey.Logon.exe')) { throw 'The active sign-in installation has an unexpected path.' }
    }
    $sofTypeSnapshot = Get-SoftKeySofTypeSecureSnapshot $machine
    Invoke-SoftKeyPairedUpdate -SeparateLogon $context.Separate -Desktop {
        $signOptions = @('-Configuration', $Configuration)
        if ($SignToolPath) { $signOptions += @('-SignToolPath', $SignToolPath) }
        Invoke-UpdateChild 'Sign-SoftKey.ps1' $signOptions
    } -Backup {
        foreach ($path in @([Environment]::GetFolderPath('ProgramFiles'),$logonRoot) + @($logonFiles | ForEach-Object { Join-Path $logonRoot $_ })) { Assert-UpdateFile $path }
        $context.Backup = Join-Path $logonRoot ('.paired-update-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $context.Backup | Out-Null
        foreach ($name in $logonFiles) {
            $path = Join-Path $logonRoot $name
            $context.Hashes[$name] = (Get-FileHash -LiteralPath $path).Hash
            Copy-Item -LiteralPath $path -Destination (Join-Path $context.Backup $name)
        }
    } -Disable {
        Invoke-UpdateChild 'Install-SoftKeyLogonTest.ps1' @('-Disable')
    } -Logon {
        Invoke-UpdateChild 'Install-SoftKeyLogonTest.ps1' @('-UseInstalledPackage','-PreserveSettings')
    } -Verify {
        if ($context.Separate) {
            foreach ($name in $logonFiles | Where-Object { $_ -ne 'logon-settings.json' }) {
                Assert-UpdateFile (Join-Path $logonRoot $name)
                if ((Get-FileHash -LiteralPath (Join-Path $mainRoot $name)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $logonRoot $name)).Hash) { throw ('The two installed packages disagree: ' + $name) }
            }
            if ((Get-FileHash -LiteralPath (Join-Path $logonRoot 'logon-settings.json')).Hash -ne $context.Hashes['logon-settings.json']) { throw 'The sign-in settings changed.' }
        }
    } -Restore {
        Invoke-UpdateChild 'Install-SoftKeyLogonTest.ps1' @('-Disable')
        # Validate the entire protected recovery set before replacing any file.
        foreach ($name in $logonFiles) {
            $backup = Join-Path $context.Backup $name
            Assert-UpdateFile $backup
            if ((Get-FileHash -LiteralPath $backup).Hash -ne $context.Hashes[$name]) { throw 'A recovery file changed.' }
        }
        foreach ($name in $logonFiles) { [IO.File]::Copy((Join-Path $context.Backup $name), (Join-Path $logonRoot $name), $true) }
        Set-SoftKeyLogonRegistration $machine $user $registeredExe $true $users
        Set-SoftKeySofTypeSecureAccommodation $machine $sofTypeSnapshot $true
        $taskName = 'SoftKey-LoginBroker-' + $identity.User.Value
        $task = Get-ScheduledTask -TaskName $taskName
        if ($task.Actions.Count -ne 1 -or $task.Actions[0].Execute -ine (Join-Path $mainRoot 'SoftKey.Startup.exe') -or $task.Actions[0].Arguments -ne '--login-broker') { throw 'The widgets task has an unexpected action.' }
        Start-ScheduledTask -TaskName $taskName
        $context.Recovered = $true
    }
    Initialize-KeyboardSpacing
    Initialize-AutoclickTiming
    Initialize-DragKeySize
    Initialize-SignInTheme
    $keyboardAreaReady = Initialize-KeyboardArea
    [pscustomobject]@{Status='Installed';Time=(Get-Date).ToString('o');Desktop=$mainRoot;SeparateLoginUpdated=$context.Separate;
        ActiveLogin=$registeredExe;LoginSettingsPreserved=$true;KeyboardAreaAvailable=$keyboardAreaReady;
        RecoveryPath=$context.Backup;UserSignInTest='Awaiting user'} |
        ConvertTo-Json | Set-Content -LiteralPath $reportPath -Encoding UTF8
    Write-Output 'SoftKey and the enabled sign-in components are updated together.'
    exit 0
}
catch {
    New-Item -ItemType Directory -Path (Split-Path -Parent $reportPath) -Force | Out-Null
    [pscustomobject]@{Status='Failed';Time=(Get-Date).ToString('o');Message=$_.Exception.Message;
        PreviousLoginRestored=$context.Recovered;RecoveryPath=$context.Backup} | ConvertTo-Json | Set-Content -LiteralPath $reportPath -Encoding UTF8
    Write-Error -Message $_.Exception.Message -ErrorAction Continue
    exit 1
}
finally { $machine.Dispose(); $user.Dispose(); $users.Dispose() }
