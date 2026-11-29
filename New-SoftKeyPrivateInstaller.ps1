#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [string]$RuntimeInstaller,
    [switch]$Final
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SoftKey.UpdatePackage.ps1')
$thumbprint = '093405919B8DF0EF0F13D124D7DB22FE685979BB'
$certificate = Get-Item -LiteralPath "Cert:\LocalMachine\Root\$thumbprint"
$signedArchive = (Get-Item -LiteralPath $PackagePath).FullName
$manifest = Read-SoftKeyUpdateArchive -ArchivePath $signedArchive -TrustedCertificate $certificate
$output = (New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot 'obj\PrivateInstaller') -Force).FullName
$edition = if ($Final) { 'privat' } else { 'test' }
$bundle = Join-Path $output "SoftKey-installation-$edition-$($manifest.BuildNumber).zip"
if ([IO.File]::Exists($bundle)) { throw 'Installationspaketet finns redan.' }
$stage = Join-Path $output ([Guid]::NewGuid().ToString('N'))
$temporary = "$stage.zip"
$stageCreated = $false
try {
    $null = New-Item -ItemType Directory -Path $stage
    $stageCreated = $true
    Copy-Item -LiteralPath $signedArchive -Destination (Join-Path $stage 'SoftKey-package.zip')
    foreach ($name in 'Install-SoftKeyPrivate.ps1','SoftKey.Installation.ps1','SoftKey.UpdatePackage.ps1') {
        $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $name))
        [IO.File]::WriteAllText((Join-Path $stage $name), $source, [Text.UTF8Encoding]::new($true))
    }
    [IO.File]::WriteAllBytes((Join-Path $stage 'SoftKey-publisher.cer'), $certificate.Export('Cert'))
    if ($RuntimeInstaller) {
        $runtimeFile = Get-Item -LiteralPath $RuntimeInstaller
        # Windows Installer caches the small bootstrapper separately from its payload.
        if ($runtimeFile.Length -lt 20MB) { throw 'Ange hela Microsofts offlinepaket, inklusive dess installationsfiler.' }
        $runtime = $runtimeFile.FullName
        $signature = Get-AuthenticodeSignature -LiteralPath $runtime
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)' -or
            ([Diagnostics.FileVersionInfo]::GetVersionInfo($runtime).ProductName -notlike '*Windows Desktop Runtime*')) {
            throw 'Ange en Microsoft-signerad Windows Desktop Runtime-installation.'
        }
        Copy-Item -LiteralPath $runtime -Destination (Join-Path $stage 'desktop-runtime.exe')
    }
    $flag = if ($Final) { ' -DisableSmartAppControl' } else { '' }
    $launcher = @"
@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install-SoftKeyPrivate.ps1"$flag
if errorlevel 1 pause
"@
    [IO.File]::WriteAllText((Join-Path $stage 'Installera SoftKey.cmd'), $launcher, [Text.Encoding]::ASCII)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $temporary)
    [IO.File]::Move($temporary, $bundle)
    Write-Output $bundle
}
finally {
    if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
    if ($stageCreated -and [IO.Directory]::Exists($stage) -and (Split-Path -Parent ([IO.Path]::GetFullPath($stage))) -eq $output) {
        [IO.Directory]::Delete($stage, $true)
    }
}
