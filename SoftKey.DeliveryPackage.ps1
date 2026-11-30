function Assert-SoftKeyDeliveryRun($Run, [string]$Repository) {
    if ($Run.id -lt 1 -or $Run.run_number -lt 1 -or $Run.status -cne 'completed' -or $Run.conclusion -cne 'success' -or
        $Run.repository.full_name -ine $Repository -or $Run.head_repository.full_name -ine $Repository -or
        $Run.path -cne '.github/workflows/build-and-test.yml' -or $Run.event -cne 'push' -or
        $Run.head_branch -cne 'main' -or $Run.head_sha -cnotmatch '^[0-9a-f]{40}$') {
        throw 'The selected run must be a successful build-and-test run for a push to main.'
    }
}

function Test-SoftKeyArtifactLocation([uri]$Uri) {
    return $Uri -and $Uri.IsAbsoluteUri -and $Uri.Scheme -ceq 'https' -and $Uri.Port -eq 443 -and -not $Uri.UserInfo -and
        ($Uri.Host.EndsWith('.blob.core.windows.net', [StringComparison]::OrdinalIgnoreCase) -or
            $Uri.Host.EndsWith('.actions.githubusercontent.com', [StringComparison]::OrdinalIgnoreCase))
}

function Copy-SoftKeyArtifactStream([IO.Stream]$Source, [string]$Path, [long]$Size, [Threading.CancellationToken]$Cancel) {
    $destination = [IO.File]::Open($Path, 'CreateNew', 'Write', 'None')
    try {
        $buffer = [byte[]]::new(65536)
        while (($read = $Source.ReadAsync($buffer, 0, $buffer.Length, $Cancel).GetAwaiter().GetResult()) -gt 0) {
            if ($destination.Length + $read -gt $Size) { throw 'The GitHub artifact is larger than declared.' }
            $destination.Write($buffer, 0, $read)
        }
        if ($destination.Length -ne $Size) { throw 'The GitHub artifact is incomplete.' }
    } finally { $destination.Dispose() }
}

function Save-SoftKeyBuildArtifact([uri]$Endpoint, [hashtable]$Headers, $Artifact, [string]$Path) {
    Add-Type -AssemblyName System.Net.Http
    $handler = [Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect = $false
    $handler.UseCookies = $false
    $client = [Net.Http.HttpClient]::new($handler)
    $cancel = [Threading.CancellationTokenSource]::new([TimeSpan]::FromMinutes(2))
    $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Get, $Endpoint)
    $redirect = $null
    $response = $null
    try {
        foreach ($key in $Headers.Keys) { $null = $request.Headers.TryAddWithoutValidation($key, [string]$Headers[$key]) }
        $request.Headers.UserAgent.ParseAdd('SoftKey-Delivery/1.0')
        $redirect = $client.SendAsync($request, [Net.Http.HttpCompletionOption]::ResponseHeadersRead, $cancel.Token).GetAwaiter().GetResult()
        if ([int]$redirect.StatusCode -ne 302 -or -not (Test-SoftKeyArtifactLocation $redirect.Headers.Location)) {
            throw 'GitHub did not return an approved artifact download location.'
        }
        # The storage URL is time-limited and must receive no GitHub credential.
        $response = $client.GetAsync($redirect.Headers.Location, [Net.Http.HttpCompletionOption]::ResponseHeadersRead, $cancel.Token).GetAwaiter().GetResult()
        if (-not $response.IsSuccessStatusCode) { throw 'GitHub could not download the build artifact.' }
        $source = $response.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
        try { Copy-SoftKeyArtifactStream $source $Path $Artifact.size_in_bytes $cancel.Token }
        finally { $source.Dispose() }
        $hash = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($Artifact.digest -cne "sha256:$hash") { throw 'The GitHub artifact digest did not match.' }
    } finally {
        if ($response) { $response.Dispose() }
        if ($redirect) { $redirect.Dispose() }
        $request.Dispose()
        $cancel.Dispose()
        $client.Dispose()
    }
}

function Expand-SoftKeyBuildArtifact([string]$Path, [string]$Destination) {
    $expected = @(Get-SoftKeyUpdateFiles)
    $archiveFile = [IO.File]::OpenRead($Path)
    try {
        $zip = [IO.Compression.ZipArchive]::new($archiveFile, 'Read', $true)
        try {
            if ($zip.Entries.Count -ne $expected.Count) { throw 'The build artifact has an unexpected file count.' }
            $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            foreach ($entry in $zip.Entries) {
                if ($entry.FullName -cnotin $expected -or -not $seen.Add($entry.FullName) -or
                    $entry.Length -lt 1 -or $entry.Length -gt 32MB) {
                    throw 'The build artifact contains an unexpected or invalid file.'
                }
                $stream = $entry.Open()
                try { Copy-SoftKeyArtifactStream $stream (Join-Path $Destination $entry.FullName) $entry.Length ([Threading.CancellationToken]::None) }
                finally { $stream.Dispose() }
            }
        } finally { $zip.Dispose() }
    } finally { $archiveFile.Dispose() }
}

function New-SoftKeyDeliveryPackage {
    param($Run, [string]$Api, [hashtable]$Headers, [string]$ArchivePath, [string]$SignTool, [string]$Publisher)
    $result = Invoke-RestMethod -Uri "$Api/actions/runs/$($Run.id)/artifacts?name=SoftKey-unsigned" -Headers $Headers -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 25
    $artifacts = @($result.artifacts | Where-Object { $_.name -ceq 'SoftKey-unsigned' })
    if ($artifacts.Count -ne 1) { throw 'The successful GitHub run must contain exactly one SoftKey-unsigned artifact.' }
    $artifact = $artifacts[0]
    $endpoint = "$Api/actions/artifacts/$($artifact.id)/zip"
    if ($artifact.id -lt 1 -or $artifact.expired -ne $false -or $artifact.size_in_bytes -lt 1 -or $artifact.size_in_bytes -gt 64MB -or
        $artifact.archive_download_url -ine $endpoint -or $artifact.digest -cnotmatch '^sha256:[0-9a-f]{64}$' -or
        $artifact.workflow_run.id -ne $Run.id -or $artifact.workflow_run.head_sha -cne $Run.head_sha -or
        $artifact.workflow_run.repository_id -ne $Run.repository.id -or $artifact.workflow_run.head_repository_id -ne $Run.head_repository.id -or
        $artifact.workflow_run.head_branch -cne 'main') {
        throw 'The artifact does not match the selected successful SoftKey build.'
    }

    $certificate = Get-Item -LiteralPath "Cert:\LocalMachine\My\$Publisher"
    if (-not $certificate.HasPrivateKey) { throw 'The SoftKey signing certificate has no private key.' }
    $staging = Join-Path (Split-Path -Parent $ArchivePath) ('signing-' + [guid]::NewGuid().ToString('N'))
    $null = [IO.Directory]::CreateDirectory($staging)
    $unsignedZip = Join-Path $staging 'unsigned.zip'
    try {
        Save-SoftKeyBuildArtifact $endpoint $Headers $artifact $unsignedZip
        Expand-SoftKeyBuildArtifact $unsignedZip $staging
        foreach ($name in (Get-SoftKeyUpdateFiles | Where-Object { $_ -match '\.(exe|dll)$' })) {
            $file = Join-Path $staging $name
            & $SignTool sign /sm /s My /sha1 $Publisher /fd SHA256 $file | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "SignTool failed to sign $name." }
            $signature = Get-AuthenticodeSignature -LiteralPath $file
            if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $Publisher) {
                throw "Windows could not verify the SoftKey signature on $name."
            }
        }
        New-SoftKeyUpdateArchive -PackageDirectory $staging -ArchivePath $ArchivePath -BuildNumber $Run.run_number -Commit $Run.head_sha -Certificate $certificate
    } finally {
        # This new, flat staging directory contains only the download and the known package files.
        [IO.File]::Delete($unsignedZip)
        foreach ($name in Get-SoftKeyUpdateFiles) { [IO.File]::Delete((Join-Path $staging $name)) }
        [IO.Directory]::Delete($staging)
    }
}

function Get-SoftKeyDeliveryNotes([string]$Api, [hashtable]$Headers, [string]$Commit, [string]$PreviousCommit) {
    if ($Commit -cnotmatch '^[0-9a-f]{40}$') { return }
    $commits = @()
    if ($PreviousCommit -cmatch '^[0-9a-f]{40}$' -and $PreviousCommit -cne $Commit) {
        try {
            $comparison = Invoke-RestMethod -Uri "$Api/compare/$PreviousCommit...$($Commit)?per_page=100" -Headers $Headers -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 25
            if ($comparison.status -ceq 'ahead' -and $comparison.total_commits -le 100) {
                $commits = @($comparison.commits | Where-Object { @($_.parents).Count -le 1 } | Select-Object -Last 15)
                [array]::Reverse($commits)
            }
        } catch { }
    }
    if ($commits.Count -eq 0) {
        $commits = @(Invoke-RestMethod -Uri "$Api/commits/$Commit" -Headers $Headers -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 25)
    }
    $subjects = foreach ($entry in $commits) {
        $parts = ([string]$entry.commit.message) -split '\r?\n', 2
        [pscustomobject]@{ Subject = $parts[0]; Body = $parts[1] }
    }
    Format-SoftKeyDeliveryReleaseNotes -Subjects $subjects
}
