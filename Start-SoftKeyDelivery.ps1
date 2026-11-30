#Requires -Version 5.1
param([switch]$Configure, [switch]$Once, [switch]$PrepareCredential, [string]$SignToolPath,
    [securestring]$GitHubToken, [string]$CredentialPath)

$ErrorActionPreference = 'Stop'
$repository = 'nitti87/Softkey'
$api = "https://api.github.com/repos/$repository"
$taskName = 'SoftKey-DeliverUpdates'
$protectedRoot = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'SoftKey-Delivery'
$windows = [Environment]::GetFolderPath('Windows')
$publisher = '093405919B8DF0EF0F13D124D7DB22FE685979BB'
$deliveryFiles = @('Start-SoftKeyDelivery.js', 'Start-SoftKeyDelivery.ps1', 'SoftKey.DeliveryPackage.ps1',
    'Publish-SoftKeyUpdatePackage.ps1', 'SoftKey.GitHub.ps1', 'SoftKey.UpdateDistribution.ps1', 'SoftKey.UpdatePackage.ps1')

function Assert-SoftKeyDeliveryDirectory([string]$Path) {
    $directory = Get-Item -LiteralPath $Path
    if (-not $directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'SoftKey delivery requires a protected directory without links.'
    }
    $acl = Get-Acl -LiteralPath $directory.FullName
    $trusted = 'S-1-5-18', 'S-1-5-32-544'
    if ($acl.GetOwner([Security.Principal.SecurityIdentifier]).Value -notin $trusted) {
        throw 'Only Administrators or SYSTEM may own the delivery directory.'
    }
    foreach ($rule in $acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])) {
        if ($rule.AccessControlType -eq 'Allow' -and $rule.IdentityReference.Value -notin $trusted) {
            throw 'The delivery directory must be restricted to Administrators and SYSTEM.'
        }
    }
}

function New-SoftKeyProtectedDirectory([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) {
        $security = [Security.AccessControl.DirectorySecurity]::new()
        $security.SetSecurityDescriptorSddlForm('O:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)')
        $null = [IO.Directory]::CreateDirectory($Path, $security)
    }
    Assert-SoftKeyDeliveryDirectory $Path
}

function Initialize-SoftKeyDeliveryDirectory {
    $programFiles = Split-Path -Parent $protectedRoot
    if ((Get-Item -LiteralPath $programFiles).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'Program Files must not be a link.'
    }
    New-SoftKeyProtectedDirectory $protectedRoot
}

function New-SoftKeyDeliveryTriggers([string]$Account) {
    $periodic = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 2)
    $logon = New-ScheduledTaskTrigger -AtLogOn -User $Account
    $wakeClass = Get-CimClass -ClassName MSFT_TaskEventTrigger -Namespace Root/Microsoft/Windows/TaskScheduler
    $wakeQuery = '<QueryList><Query Id="0" Path="System"><Select Path="System">' +
        '*[System[(Provider[@Name=''Microsoft-Windows-Power-Troubleshooter''] and EventID=1) or ' +
        '(Provider[@Name=''Microsoft-Windows-Kernel-Power''] and (EventID=107 or EventID=507))]]' +
        '</Select></Query></QueryList>'
    $wake = New-CimInstance -ClientOnly -CimClass $wakeClass -Property @{
        Enabled = $true
        Delay = 'PT5S'
        Subscription = $wakeQuery
    }
    @($periodic, $logon, $wake)
}

function New-SoftKeyDeliveryAction([string]$Worker) {
    if ((Split-Path -Parent $Worker) -ine $protectedRoot -or (Split-Path -Leaf $Worker) -cnotmatch '^worker-[0-9a-f]{32}$') {
        throw 'The delivery launcher must run from a protected worker directory.'
    }
    Assert-SoftKeyDeliveryDirectory $protectedRoot
    Assert-SoftKeyDeliveryDirectory $Worker
    $hostPath = Join-Path $windows 'System32\wscript.exe'
    $launcher = Join-Path $Worker 'Start-SoftKeyDelivery.js'
    if (-not [IO.File]::Exists($hostPath) -or -not [IO.File]::Exists($launcher)) {
        throw 'The background launcher for SoftKey delivery is missing.'
    }
    New-ScheduledTaskAction -Execute $hostPath -WorkingDirectory $Worker -Argument ('//B //NoLogo "{0}"' -f $launcher)
}

function Write-DeliveryJson([string]$Path, $Value) {
    $temporary = $Path + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllText($temporary, ($Value | ConvertTo-Json -Depth 4))
        if ([IO.File]::Exists($Path)) { [IO.File]::Replace($temporary, $Path, [NullString]::Value) }
        else { [IO.File]::Move($temporary, $Path) }
    } finally { if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) } }
}

function Get-DeliveryToken($Configuration) {
    $encrypted = $Configuration.Token
    # Windows PowerShell 5.1 wrote an omitted token as {} in earlier installations.
    if ($encrypted -is [string] -and -not [string]::IsNullOrWhiteSpace($encrypted)) {
        $secret = ConvertTo-SecureString -String $encrypted
        try { return ([pscredential]::new('SoftKey', $secret)).GetNetworkCredential().Password }
        finally { $secret.Dispose() }
    }
    foreach ($target in 'git:https://nitti87@github.com', 'git:https://github.com') {
        $saved = Get-SoftKeyWindowsCredentialPassword -TargetName $target -ExpectedUser 'nitti87'
        if ($saved) { return $saved }
    }
}

function Get-DeliveryHeaders([string]$Token) {
    if (-not $Token) { throw 'No saved GitHub credential was available. Prepare the credential in your standard Windows session or supply a SecureString token.' }
    Get-SoftKeyGitHubHeaders -Token $Token
}

function Export-DeliveryCredential([securestring]$Token, [string]$Path) {
    $encrypted = ConvertFrom-SecureString $Token
    $stream = [IO.File]::Open([IO.Path]::GetFullPath($Path), 'CreateNew', 'Write', 'None')
    try {
        $bytes = [Text.Encoding]::ASCII.GetBytes($encrypted)
        $stream.Write($bytes, 0, $bytes.Length)
    } finally { $stream.Dispose() }
}

function Read-DeliveryCredential([string]$Path) {
    $file = Get-Item -LiteralPath $Path
    if ($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $file.Length -lt 1 -or $file.Length -gt 16384) {
        throw 'The prepared GitHub credential file is invalid.'
    }
    return [IO.File]::ReadAllText($file.FullName)
}

function New-DeliveryConfiguration([securestring]$GitHubToken, [string]$CredentialPath) {
    $configuration = @{ Token = $null }
    if ($GitHubToken) { $configuration.Token = ConvertFrom-SecureString $GitHubToken }
    elseif ($CredentialPath) { $configuration.Token = Read-DeliveryCredential $CredentialPath }
    return $configuration
}

function Assert-DeliverySignTool([string]$Path) {
    $file = Get-Item -LiteralPath $Path
    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if ($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $file.VersionInfo.OriginalFilename -ine 'SignTool.exe' -or $signature.Status -ne 'Valid' -or
        $signature.SignerCertificate.Subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)') {
        throw 'SignTool must be a valid Microsoft-signed SignTool.exe.'
    }
}

if ($env:SOFTKEY_DELIVERY_FUNCTIONS_ONLY -eq '1') { return }
if (([int][bool]$Configure + [int][bool]$Once + [int][bool]$PrepareCredential) -ne 1) {
    throw 'Choose -Configure, -Once or -PrepareCredential.'
}
if (-not $Configure -and ($SignToolPath -or $GitHubToken)) { throw 'Delivery configuration is only accepted with -Configure.' }
if (($Once -and $CredentialPath) -or ($Configure -and $GitHubToken -and $CredentialPath)) {
    throw 'Supply a prepared credential file or a SecureString token during configuration.'
}
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if ($PrepareCredential) {
    if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) -or -not $CredentialPath) {
        throw 'Prepare the GitHub credential in a standard PowerShell session and supply -CredentialPath.'
    }
    . (Join-Path $PSScriptRoot 'SoftKey.GitHub.ps1')
    $localCredential = Get-SoftKeyStoredGitHubToken -GitPath (Get-SoftKeyGitPath)
    if (-not $localCredential) { throw 'No Git Credential Manager login was found for nitti87 in this Windows session.' }
    $secure = ConvertTo-SecureString $localCredential -AsPlainText -Force
    try { Export-DeliveryCredential $secure $CredentialPath }
    finally { $secure.Dispose(); $localCredential = $null }
    Write-Output 'Encrypted delivery credential prepared for this Windows account.'
    return
}
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'SoftKey delivery requires Windows PowerShell with administrator privileges.'
}
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    throw 'Configure the protected delivery worker from Windows PowerShell (5.1).'
}

$env:PSModulePath = Join-Path $PSHOME 'Modules'
$env:PATH = Join-Path $windows 'System32'
if ($Configure) { Initialize-SoftKeyDeliveryDirectory }
else {
    if ((Split-Path -Parent $PSScriptRoot) -ine $protectedRoot -or (Split-Path -Leaf $PSScriptRoot) -cnotmatch '^worker-[0-9a-f]{32}$') {
        throw 'Run -Configure to migrate delivery to Program Files before running the worker.'
    }
    Assert-SoftKeyDeliveryDirectory $protectedRoot
    Assert-SoftKeyDeliveryDirectory $PSScriptRoot
}
$temp = Join-Path $protectedRoot 'Temp'
New-SoftKeyProtectedDirectory $temp
$env:TEMP = $temp
$env:TMP = $temp
$status = Join-Path $protectedRoot 'status.json'

if ($Configure) {
    $worker = Join-Path $protectedRoot ('worker-' + [guid]::NewGuid().ToString('N'))
    New-SoftKeyProtectedDirectory $worker
    foreach ($name in $deliveryFiles) {
        [IO.File]::Copy((Join-Path $PSScriptRoot $name), (Join-Path $worker $name))
    }
    $tool = Join-Path $worker 'signtool.exe'
    [IO.File]::Copy((Get-Item -LiteralPath $SignToolPath).FullName, $tool)
    Assert-DeliverySignTool $tool
    . (Join-Path $worker 'SoftKey.GitHub.ps1')
    $configuration = New-DeliveryConfiguration $GitHubToken $CredentialPath
    $headers = Get-DeliveryHeaders (Get-DeliveryToken $configuration)
    try {
        $account = Invoke-RestMethod -Uri 'https://api.github.com/user' -Headers $headers -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 25
        if ($account.login -ine 'nitti87') { throw 'The saved GitHub credential must belong to nitti87.' }
        $repo = Invoke-RestMethod -Uri $api -Headers $headers -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 25
        if ($repo.full_name -ine $repository) { throw 'SoftKey delivery requires its GitHub repository.' }
    } finally { $headers.Clear() }
    Import-Module (Join-Path $PSHOME 'Modules\Microsoft.PowerShell.Security\Microsoft.PowerShell.Security.psd1')
    $certificate = Get-Item -LiteralPath "Cert:\LocalMachine\My\$publisher"
    if (-not $certificate.HasPrivateKey) { throw 'The local SoftKey signing certificate has no private key.' }
    Write-DeliveryJson (Join-Path $worker 'configuration.json') $configuration
    $action = New-SoftKeyDeliveryAction $worker
    $triggers = New-SoftKeyDeliveryTriggers $identity.Name
    $owner = New-ScheduledTaskPrincipal -UserId $identity.Name -LogonType Interactive -RunLevel Highest
    $taskOptions = @{
        MultipleInstances = 'IgnoreNew'
        StartWhenAvailable = $true
        ExecutionTimeLimit = New-TimeSpan -Minutes 20
        AllowStartIfOnBatteries = $true
        DontStopIfGoingOnBatteries = $true
        RestartCount = 2
        RestartInterval = New-TimeSpan -Minutes 1
    }
    $settings = New-ScheduledTaskSettingsSet @taskOptions
    $legacy = Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
    if ($legacy) {
        $null = Disable-ScheduledTask -TaskName $taskName
        if ($legacy.State -in 'Queued', 'Running') { Stop-ScheduledTask -TaskName $taskName }
    }
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $triggers -Principal $owner -Settings $settings -Force | Out-Null
    Start-ScheduledTask -TaskName $taskName
    Write-Output 'Protected SoftKey delivery is configured and its first check has started.'
    return
}

. (Join-Path $PSScriptRoot 'SoftKey.GitHub.ps1')
. (Join-Path $PSScriptRoot 'SoftKey.UpdateDistribution.ps1')
. (Join-Path $PSScriptRoot 'SoftKey.DeliveryPackage.ps1')
try { $lock = [IO.File]::Open((Join-Path $protectedRoot 'delivery.lock'), 'OpenOrCreate', 'ReadWrite', 'None') }
catch [IO.IOException] {
    if (($_.Exception.HResult -band 0xffff) -in 32, 33) { return }
    throw
}

$headers = $null
$run = $null
$publishedBuild = 0
$publishedCommit = $null
$publicFeedVerified = $false
$step = 'ReadConfiguration'
function Set-DeliveryStatus([string]$State, [string]$Message = '') {
    Write-DeliveryJson $status @{
        State = $State
        Step = $step
        Build = $run.run_number
        Commit = $run.head_sha
        PublishedBuild = $publishedBuild
        PublishedCommit = $publishedCommit
        PublicFeedVerified = $publicFeedVerified
        Message = $Message
        Time = [DateTime]::UtcNow.ToString('o')
    }
}

try {
    if (Test-Path -LiteralPath $status) {
        $previous = Get-Content -LiteralPath $status -Raw | ConvertFrom-Json
        if ($previous.PublishedBuild) {
            $publishedBuild = $previous.PublishedBuild
            $publishedCommit = $previous.PublishedCommit
            $publicFeedVerified = $previous.PublicFeedVerified -eq $true
        }
    }
    $configuration = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'configuration.json') -Raw | ConvertFrom-Json
    $headers = Get-DeliveryHeaders (Get-DeliveryToken $configuration)
    $step = 'CheckGitHub'
    Set-DeliveryStatus 'Running'
    $runs = Invoke-RestMethod -Uri "$api/actions/workflows/build-and-test.yml/runs?branch=main&event=push&status=success&per_page=1" -Headers $headers -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 25
    $run = $runs.workflow_runs | Select-Object -First 1
    if (-not $run) { Set-DeliveryStatus 'Waiting' 'No successful main build is available.'; return }
    Assert-SoftKeyDeliveryRun $run $repository
    if ($publishedBuild -gt $run.run_number -or
        ($publishedBuild -eq $run.run_number -and $publishedCommit -ceq $run.head_sha -and $publicFeedVerified)) {
        Set-DeliveryStatus 'Published'
        return
    }

    $step = 'VerifyAndSign'
    Set-DeliveryStatus 'Running'
    $output = Join-Path $protectedRoot 'Packages'
    New-SoftKeyProtectedDirectory $output
    $package = Join-Path $output "SoftKey-update-$($run.run_number).zip"
    $certificate = Get-SoftKeyReleaseCertificate
    if (-not [IO.File]::Exists($package)) {
        $release = Get-SoftKeyReleases $headers | Where-Object { $_.tag_name -ceq "softkey-preview-$($run.run_number)" } | Select-Object -First 1
        $asset = if ($release) { Get-SoftKeyReleaseAsset $release $run.run_number }
        if ($asset) {
            $download = @{ Asset = $asset; Headers = $headers; Path = $package; Certificate = $certificate; BuildNumber = $run.run_number; Commit = $run.head_sha }
            $null = Save-SoftKeyReleaseAsset @download
        } else {
            $tool = Join-Path $PSScriptRoot 'signtool.exe'
            Assert-DeliverySignTool $tool
            New-SoftKeyDeliveryPackage -Run $run -Api $api -Headers $headers -ArchivePath $package -SignTool $tool -Publisher $publisher
        }
    }
    $manifest = Read-SoftKeyUpdateArchive -ArchivePath $package -TrustedCertificate $certificate
    if ($manifest.Commit -cne $run.head_sha -or $manifest.BuildNumber -ne $run.run_number) {
        throw 'The signed package does not match the selected successful push.'
    }

    $step = 'PublishAndVerify'
    Set-DeliveryStatus 'Running'
    $notes = Get-SoftKeyDeliveryNotes -Api $api -Headers $headers -Commit $run.head_sha -PreviousCommit $publishedCommit
    $previousContentsToken = $env:SOFTKEY_GITHUB_CONTENTS_TOKEN
    $env:SOFTKEY_GITHUB_CONTENTS_TOKEN = $headers.Authorization.Substring('Bearer '.Length)
    try {
        $publishArgs = @{ PackagePath = $package; PublishPreview = $true }
        if ($notes) { $publishArgs.ReleaseNotes = $notes }
        $delivery = & (Join-Path $PSScriptRoot 'Publish-SoftKeyUpdatePackage.ps1') @publishArgs
    } finally { $env:SOFTKEY_GITHUB_CONTENTS_TOKEN = $previousContentsToken }
    if ($delivery.Status -ne 'Preview' -or $delivery.Commit -cne $run.head_sha -or $delivery.BuildNumber -ne $run.run_number) {
        throw 'GitHub did not confirm the selected update.'
    }
    $publishedBuild = $run.run_number
    $publishedCommit = $run.head_sha
    $publicFeedVerified = $true
    Set-DeliveryStatus 'Published'
} catch {
    Set-DeliveryStatus 'Failed' $_.Exception.Message
    throw
} finally {
    if ($headers) { $headers.Clear() }
    $lock.Dispose()
}
