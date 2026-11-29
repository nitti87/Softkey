#Requires -Version 5.1
[CmdletBinding()]
param(
    [switch]$DisableSmartAppControl,
    [switch]$Elevated
)

$ErrorActionPreference = 'Stop'
$programFiles = [IO.Path]::GetFullPath([Environment]::GetFolderPath('ProgramFiles'))
$root = Join-Path $programFiles 'SoftKey-UIAccess-Test'
$log = Join-Path $programFiles 'SoftKey-private-install.log'
$thumbprint = '093405919B8DF0EF0F13D124D7DB22FE685979BB'
if (-not $Elevated) {
    if ($DisableSmartAppControl) {
        Write-Warning 'Den privata installationen stänger av Smart App Control. Antivirus och realtidsskydd behålls.'
    }
    $shell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $options = '-NoProfile -ExecutionPolicy RemoteSigned -File "{0}" -Elevated' -f $PSCommandPath
    if ($DisableSmartAppControl) { $options += ' -DisableSmartAppControl' }
    $worker = Start-Process -FilePath $shell -Verb RunAs -ArgumentList $options -PassThru -WindowStyle Hidden
    $worker.WaitForExit()
    if ($worker.ExitCode -ne 0) { throw "Installationen misslyckades. Läs $log för detaljer." }
    $instance = Start-Process -FilePath (Join-Path $root 'SoftKey.exe') -WorkingDirectory $root -PassThru -WindowStyle Normal
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt 12) {
        $instance.Refresh()
        if ($instance.HasExited) { throw "SoftKey avslutades med kod $($instance.ExitCode)." }
        if ($instance.MainWindowHandle -ne [IntPtr]::Zero -and $instance.MainWindowTitle -eq 'SoftKey') { exit 0 }
        Start-Sleep -Milliseconds 200
    }
    throw 'SoftKey installerades men tangentbordet blev inte synligt.'
}

. (Join-Path $PSScriptRoot 'SoftKey.Installation.ps1')
. (Join-Path $PSScriptRoot 'SoftKey.UpdatePackage.ps1')
Assert-SoftKeyInstallAdministrator

function Assert-Defender {
    $status = Get-MpComputerStatus
    if (-not $status.AntivirusEnabled -or -not $status.RealTimeProtectionEnabled) {
        throw 'Microsoft Defender Antivirus och realtidsskydd måste vara aktiva.'
    }
}

function Test-DesktopRuntime {
    $dotnet = Join-Path $programFiles 'dotnet\dotnet.exe'
    if (-not [IO.File]::Exists($dotnet)) { return $false }
    $frameworks = & $dotnet --list-runtimes
    return $LASTEXITCODE -eq 0 -and [bool]($frameworks -match '^Microsoft\.WindowsDesktop\.App 10\.0\.[0-9]+ ')
}

function Install-DesktopRuntime([string]$directory) {
    if (Test-DesktopRuntime) { return }
    $runtime = Join-Path $directory 'desktop-runtime.exe'
    $bundled = Join-Path $PSScriptRoot 'desktop-runtime.exe'
    if ([IO.File]::Exists($bundled)) {
        if ((Get-Item -LiteralPath $bundled).Length -lt 20MB) { throw 'Det medföljande .NET-paketet saknar installationsfiler.' }
        [IO.File]::Copy($bundled, $runtime)
    }
    else {
        $index = Invoke-RestMethod -UseBasicParsing -TimeoutSec 30 -Uri 'https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json'
        $release = $index.releases | Where-Object { $_.windowsdesktop.version -eq $index.'latest-runtime' } | Select-Object -First 1
        $asset = @($release.windowsdesktop.files | Where-Object { $_.name -eq 'windowsdesktop-runtime-win-x64.exe' -and $_.rid -eq 'win-x64' })
        if ($asset.Count -ne 1 -or $asset[0].hash -cnotmatch '^[0-9a-fA-F]{128}$') { throw 'Microsofts .NET-paket kunde inte identifieras.' }
        $download = [uri]$asset[0].url
        if ($download.Scheme -ne 'https' -or $download.Host -notin 'builds.dotnet.microsoft.com', 'download.visualstudio.microsoft.com') {
            throw 'Microsofts .NET-paket har en oväntad adress.'
        }
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 180 -Uri $download -OutFile $runtime
        if ((Get-FileHash -LiteralPath $runtime -Algorithm SHA512).Hash -ine $asset[0].hash) { throw 'Kontrollsumman för .NET-paketet stämmer inte.' }
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $runtime
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)' -or
        ([Diagnostics.FileVersionInfo]::GetVersionInfo($runtime).ProductName -notlike '*Windows Desktop Runtime*')) {
        throw 'Signaturen på .NET-installationen kunde inte verifieras.'
    }
    $worker = Start-Process -FilePath $runtime -ArgumentList '/install','/quiet','/norestart' -Wait -PassThru -WindowStyle Hidden
    if ($worker.ExitCode -notin 0, 3010 -or -not (Test-DesktopRuntime)) {
        throw "Microsoft .NET Desktop Runtime kunde inte installeras (kod $($worker.ExitCode))."
    }
}

$stage = Join-Path $programFiles ('SoftKey-Private-' + [Guid]::NewGuid().ToString('N'))
$trustedStores = [Collections.Generic.List[string]]::new()
$shortcut = $null
$installed = $false
$stageCreated = $false
$mutex = [Threading.Mutex]::new($false, 'Global\SoftKey.PrivateInstall.v1')
$ownsMutex = $false
try {
    try { $ownsMutex = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $ownsMutex = $true }
    if (-not $ownsMutex) { throw 'En SoftKey-installation pågår redan.' }
    if ([IO.Directory]::Exists($root) -or [IO.File]::Exists($root)) {
        throw 'SoftKey finns redan. Uppdatera via Arkiv i den befintliga installationen.'
    }
    if (-not [Environment]::Is64BitProcess -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64' -or [Environment]::OSVersion.Version.Major -lt 10) {
        throw 'Installationspaketet kräver Windows 10 eller senare med x64.'
    }
    if ((Get-Item -LiteralPath $programFiles -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'Program Files kan inte vara en länk.'
    }
    Assert-Defender
    $null = New-Item -ItemType Directory -Path $stage
    $stageCreated = $true
    $payload = (New-Item -ItemType Directory -Path (Join-Path $stage 'program')).FullName
    $archive = Join-Path $stage 'package.zip'
    [IO.File]::Copy((Join-Path $PSScriptRoot 'SoftKey-package.zip'), $archive)
    $cert = [Security.Cryptography.X509Certificates.X509Certificate2]::new((Join-Path $PSScriptRoot 'SoftKey-publisher.cer'))
    if ($cert.Thumbprint -ne $thumbprint -or $cert.HasPrivateKey -or $cert.NotAfter -le (Get-Date)) {
        throw 'SoftKeys offentliga signeringscertifikat är ogiltigt.'
    }
    $manifest = Read-SoftKeyUpdateArchive -ArchivePath $archive -TrustedCertificate $cert
    Install-DesktopRuntime $stage
    foreach ($storeName in 'Root','TrustedPublisher') {
        $store = [Security.Cryptography.X509Certificates.X509Store]::new($storeName, 'LocalMachine')
        try {
            $store.Open([Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)
            if ($store.Certificates.Find('FindByThumbprint', $thumbprint, $false).Count -eq 0) {
                $store.Add($cert)
                $trustedStores.Add($storeName)
            }
        }
        finally { $store.Dispose() }
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        foreach ($record in $manifest.Files) {
            $path = Join-Path $payload $record.Name
            [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($record.Name), $path)
            if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $record.SHA256) { throw 'En programfil har ändrats.' }
            if ([IO.Path]::GetExtension($path) -in '.exe','.dll') {
                $signature = Get-AuthenticodeSignature -LiteralPath $path
                if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $thumbprint) {
                    throw "Signaturen kunde inte verifieras för $($record.Name)."
                }
            }
        }
    }
    finally { $zip.Dispose() }
    if ($DisableSmartAppControl) {
        $null = Disable-SoftKeyPrivateInstallSmartAppControl -ResultPath ($log + '.sac.json')
    }
    Assert-Defender
    [IO.Directory]::Move($payload, $root)
    $installed = $true
    $probe = Start-Process -FilePath (Join-Path $root 'SoftKey.exe') -ArgumentList '--verify-update-startup', $manifest.BuildNumber -WorkingDirectory $root -PassThru -WindowStyle Hidden
    if (-not $probe.WaitForExit(15000)) {
        $probe.Kill()
        $probe.WaitForExit()
        throw 'Startprovet kunde inte slutföras i tid.'
    }
    if ($probe.ExitCode -ne 0) { throw 'Det installerade tangentbordets startprov misslyckades.' }
    [IO.File]::WriteAllText((Join-Path $root 'installed-update-build.txt'), [string]$manifest.BuildNumber)
    $shortcutPath = Join-Path ([Environment]::GetFolderPath('CommonPrograms')) 'SoftKey.lnk'
    if (-not [IO.File]::Exists($shortcutPath)) {
        $link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcutPath)
        $link.TargetPath = Join-Path $root 'SoftKey.exe'
        $link.WorkingDirectory = $root
        $link.Description = 'SoftKey'
        $link.Save()
        $shortcut = $shortcutPath
    }
    Assert-Defender
    "Installerad SoftKey $($manifest.BuildNumber)." | Set-Content -LiteralPath $log -Encoding UTF8
    exit 0
}
catch {
    $_.Exception.Message | Set-Content -LiteralPath $log -Encoding UTF8
    if ($shortcut) { [IO.File]::Delete($shortcut) }
    if ($installed) { [IO.Directory]::Move($root, (Join-Path $stage 'program')) }
    foreach ($storeName in $trustedStores) {
        $store = [Security.Cryptography.X509Certificates.X509Store]::new($storeName, 'LocalMachine')
        try {
            $store.Open([Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)
            $store.Remove($cert)
        }
        finally { $store.Dispose() }
    }
    exit 1
}
finally {
    if ($stageCreated -and [IO.Directory]::Exists($stage) -and (Split-Path -Parent ([IO.Path]::GetFullPath($stage))) -eq $programFiles) {
        [IO.Directory]::Delete($stage, $true)
    }
    if ($ownsMutex) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
