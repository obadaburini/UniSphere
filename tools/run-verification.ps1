param(
    [switch]$Browser,
    [switch]$Database
)

$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

$results = [System.Collections.Generic.List[object]]::new()
$hasFailure = $false

function Add-Result([string]$Name, [string]$Status, [string]$Details) {
    $script:results.Add([pscustomobject]@{ Name = $Name; Status = $Status; Details = $Details })
    Write-Host ("[{0}] {1} - {2}" -f $Status, $Name, $Details)
}

function Invoke-Check([string]$Name, [string]$Command, [string[]]$Arguments) {
    $previousErrorPreference = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $output = @(& $Command @Arguments 2>&1)
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previousErrorPreference
    }
    if ($exitCode -eq 0) {
        $detail = ($output | ForEach-Object { [string]$_ } | Where-Object { $_ -match '(?i)\bpassed\b|Build succeeded' } | Select-Object -Last 1)
        if (-not $detail) { $detail = 'Command completed successfully.' }
        Add-Result $Name 'PASS' $detail.Trim()
        return $true
    }

    $joined = $output -join "`n"
    if ($Name -eq 'Release build' -and $joined -match '(?i)No Six Labors license found|Six Labors license.*(missing|required|invalid|expired)|license.*required') {
        Add-Result $Name 'BLOCKED' 'A valid vendor-issued Six Labors license is required; validation remains enabled.'
        return $false
    }

    foreach ($entry in $output) {
        $line = [string]$entry
        if ($env:SIXLABORS_LICENSE_KEY) {
            $line = $line.Replace($env:SIXLABORS_LICENSE_KEY, '[REDACTED]')
        }
        Write-Host $line
    }
    $script:hasFailure = $true
    Add-Result $Name 'FAIL' "Exit code $exitCode."
    return $false
}

function Invoke-NodeCheck([string]$Name, [string]$Path) {
    Invoke-Check $Name 'node' @($Path) | Out-Null
}

function Test-CheckEndpoint([string]$Url) {
    try {
        $uri = [Uri]$Url
        $client = [System.Net.Sockets.TcpClient]::new()
        try {
            $connect = $client.ConnectAsync($uri.Host, $uri.Port)
            if (-not $connect.Wait(1000)) { return $false }
            $connect.GetAwaiter().GetResult()
            return $true
        }
        finally {
            $client.Dispose()
        }
    }
    catch {
        return $false
    }
}

$debugBuildPassed = Invoke-Check 'Debug solution build' 'dotnet' @('build', 'UniSphere.sln', '--configuration', 'Debug', '--nologo', '-m:1')

if ($debugBuildPassed) {
    $dotnetChecks = @(
        @{ Name = 'Campus request-protection checks'; Project = 'tests/UniSphere.CampusChecks'; Mode = '--request-protection' },
        @{ Name = 'Campus SMTP checks (intercepted)'; Project = 'tests/UniSphere.CampusChecks'; Mode = '--smtp' },
        @{ Name = 'Campus Razor rendering checks'; Project = 'tests/UniSphere.CampusChecks'; Mode = '--ui-render' },
        @{ Name = 'Campus marker icon checks'; Project = 'tests/UniSphere.CampusChecks'; Mode = '--campus-marker-icons' },
        @{ Name = 'Lost & Found provider checks (fake transport)'; Project = 'tests/UniSphere.LostAndFoundChecks'; Mode = '--provider-checks-only' }
    )
    foreach ($check in $dotnetChecks) {
        Invoke-Check $check.Name 'dotnet' @('run', '--no-build', '--no-restore', '--no-launch-profile', '--project', $check.Project, '--', $check.Mode) | Out-Null
    }
}
else {
    foreach ($name in @('Campus request-protection checks', 'Campus SMTP checks (intercepted)', 'Campus Razor rendering checks',
            'Campus marker icon checks', 'Lost & Found provider checks (fake transport)')) {
        Add-Result $name 'SKIPPED' 'The Debug solution build failed.'
    }
}

$nodeChecks = @(
    @{ Name = 'Delegated password and theme checks'; Path = 'tests/UniSphere.CampusChecks/platform-client-checks.cjs' },
    @{ Name = 'Campus marker DOM checks'; Path = 'tests/UniSphere.CampusChecks/campus-marker-icons.test.cjs' },
    @{ Name = 'Campus preferences checks'; Path = 'tests/UniSphere.CampusChecks/preferences-checks.cjs' },
    @{ Name = 'Campus voice checks'; Path = 'tests/UniSphere.CampusChecks/voice-checks.cjs' },
    @{ Name = 'Campus code resolution checks'; Path = 'tests/UniSphere.CampusChecks/resolve-plus-codes.cjs' },
    @{ Name = 'Lost & Found document processing checks'; Path = 'tests/UniSphere.LostAndFoundChecks/document-processing-checks.cjs' },
    @{ Name = 'Lost & Found readiness checks'; Path = 'tests/UniSphere.LostAndFoundChecks/readiness-checks.cjs' }
)
if (Get-Command node -ErrorAction SilentlyContinue) {
    foreach ($check in $nodeChecks) { Invoke-NodeCheck $check.Name $check.Path }

    $applicationScripts = @(Get-ChildItem 'UniSphere/wwwroot/js' -Filter '*.js' -File -Recurse)
    $syntaxFailed = $false
    foreach ($file in $applicationScripts) {
        & node --check $file.FullName
        if ($LASTEXITCODE -ne 0) { $syntaxFailed = $true }
    }
    if ($syntaxFailed) {
        $script:hasFailure = $true
        Add-Result 'Application JavaScript syntax' 'FAIL' 'At least one application JavaScript file failed node --check.'
    }
    else {
        Add-Result 'Application JavaScript syntax' 'PASS' "$($applicationScripts.Count) files passed node --check."
    }
}
else {
    foreach ($check in $nodeChecks) { Add-Result $check.Name 'BLOCKED' 'Node.js is not installed or not on PATH.' }
    Add-Result 'Application JavaScript syntax' 'BLOCKED' 'Node.js is not installed or not on PATH.'
    $script:hasFailure = $true
}

Invoke-Check 'Release build' 'dotnet' @('build', 'UniSphere.sln', '--configuration', 'Release', '--no-restore', '--nologo', '-m:1') | Out-Null

if ($Browser) {
    $chromeCandidates = @()
    foreach ($commandName in @('chrome.exe', 'chromium', 'google-chrome')) {
        $browserCommand = Get-Command $commandName -ErrorAction SilentlyContinue
        if ($browserCommand) { $chromeCandidates += $browserCommand.Source }
    }
    foreach ($rootPath in @($env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:LOCALAPPDATA)) {
        if ($rootPath) {
            $candidate = Join-Path $rootPath 'Google\Chrome\Application\chrome.exe'
            if (Test-Path -LiteralPath $candidate -PathType Leaf) { $chromeCandidates += $candidate }
        }
    }
    $chromeCandidates = $chromeCandidates | Select-Object -Unique
    $checkUrl = if ($env:UNISPHERE_CHECK_URL) { $env:UNISPHERE_CHECK_URL } else { 'http://127.0.0.1:5188' }
    if ($chromeCandidates.Count -gt 0) {
        $standaloneBrowserChecks = @(
            'tests/UniSphere.CampusChecks/otp-browser-checks.cjs',
            'tests/UniSphere.CampusChecks/voice-browser-checks.cjs'
        )
        foreach ($path in $standaloneBrowserChecks) { Invoke-NodeCheck ("Browser: " + [IO.Path]::GetFileName($path)) $path }
        if (Test-CheckEndpoint $checkUrl) {
            foreach ($path in @('tests/UniSphere.CampusChecks/browser-checks.cjs', 'tests/UniSphere.CampusChecks/ui-browser-checks.cjs')) {
                Invoke-NodeCheck ("Browser: " + [IO.Path]::GetFileName($path)) $path
            }
        }
        else {
            Add-Result 'Campus UI browser checks' 'BLOCKED' "The application is not listening at $checkUrl. Use a disposable test host; the runner will not start the app against configured databases."
        }
    }
    else {
        Add-Result 'Browser checks' 'SKIPPED' 'Chrome/Chromium was not found. Run with a supported browser installed.'
    }
}
else {
    Add-Result 'Browser checks' 'SKIPPED' 'Optional; rerun with -Browser on a machine with Chrome/Chromium.'
}

if ($Database) {
    if (-not $debugBuildPassed) {
        Add-Result 'Database integration checks' 'SKIPPED' 'The Debug solution build failed.'
    }
    elseif (-not (Get-Command sqllocaldb.exe -ErrorAction SilentlyContinue)) {
        Add-Result 'Database integration checks' 'SKIPPED' 'SQL Server LocalDB is unavailable. No configured/shared database was used.'
    }
    else {
        $previousCheckConnection = $env:UNISPHERE_CHECK_CONNECTION
        try {
            $env:UNISPHERE_CHECK_CONNECTION = 'Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True'
            $databaseChecks = @(
                @{ Name = 'Campus disposable LocalDB checks'; Command = 'dotnet'; Arguments = @('run', '--no-build', '--no-restore', '--no-launch-profile', '--project', 'tests/UniSphere.CampusChecks', '--', '--isolated-localdb') },
                @{ Name = 'Campus path disposable LocalDB checks'; Command = 'dotnet'; Arguments = @('run', '--no-build', '--no-restore', '--no-launch-profile', '--project', 'tests/UniSphere.CampusPathChecks', '--', '--isolated-localdb') },
                @{ Name = 'Maintenance disposable LocalDB checks'; Command = 'dotnet'; Arguments = @('run', '--no-build', '--no-restore', '--no-launch-profile', '--project', 'tests/UniSphere.CampusChecks', '--', '--maintenance-only') },
                @{ Name = 'Lost & Found disposable LocalDB checks'; Command = 'dotnet'; Arguments = @('run', '--no-build', '--no-restore', '--no-launch-profile', '--project', 'tests/UniSphere.LostAndFoundChecks') },
                @{ Name = 'Microsoft authentication disposable LocalDB checks'; Command = 'dotnet'; Arguments = @('run', '--no-build', '--no-restore', '--no-launch-profile', '--project', 'tests/UniSphere.MicrosoftAuthChecks') }
            )
            foreach ($check in $databaseChecks) {
                Invoke-Check $check.Name $check.Command $check.Arguments | Out-Null
            }
        }
        finally {
            $env:UNISPHERE_CHECK_CONNECTION = $previousCheckConnection
        }
    }
}
else {
    foreach ($name in @(
            'Campus/CampusPath/Maintenance database integration checks',
            'Lost & Found image/storage and database integration checks',
            'Microsoft authentication LocalDB integration checks')) {
        Add-Result $name 'SKIPPED' 'Database-dependent checks are separate. Use -Database only when SQL Server LocalDB is installed; the runner never uses configured/shared databases.'
    }
}

$counts = $results | Group-Object Status | Sort-Object Name
Write-Host "`nVerification summary"
foreach ($count in $counts) { Write-Host ("{0}: {1}" -f $count.Name, $count.Count) }

if ($env:GITHUB_STEP_SUMMARY) {
    $summary = @(
        '## UniSphere verification results',
        '',
        '| Status | Check | Details |',
        '|---|---|---|'
    )
    foreach ($result in $results) {
        $details = $result.Details.Replace('|', '\|')
        $summary += "| $($result.Status) | $($result.Name) | $details |"
    }
    $summary += ''
    $summary += '**Release readiness:** A Release build is reported as `BLOCKED`, not passed, unless a valid vendor-issued license is available and the actual Release build succeeds.'
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value ($summary -join [Environment]::NewLine)
}

if ($script:hasFailure) { exit 1 }

# GitHub Actions propagates the last native exit code unless the script exits explicitly.
exit 0
