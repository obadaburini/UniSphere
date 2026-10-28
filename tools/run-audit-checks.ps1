param([switch]$Browser)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

function Run-Check([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Check failed: $Command $($Arguments -join ' ') (exit $LASTEXITCODE)" }
}

# Explicit isolation flags are mandatory. No application host, shared database,
# configured SMTP sender, or live Azure client is started by this runner.
$previousCheckConnection = $env:UNISPHERE_CHECK_CONNECTION
try {
    $env:UNISPHERE_CHECK_CONNECTION = 'Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True'
    Run-Check dotnet @('build', 'UniSphere.sln', '--nologo', '-m:1')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.CampusChecks', '--', '--isolated-localdb')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.CampusChecks', '--', '--email-auth-local')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.CampusChecks', '--', '--smtp')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.CampusChecks', '--', '--ui-render')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.CampusPathChecks', '--', '--isolated-localdb')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.LostAndFoundChecks')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.LostAndFoundChecks', '--', '--card-review-only')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.LostAndFoundChecks', '--', '--audit-data')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.LostAndFoundChecks', '--', '--cleanup-races-only')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.LostAndFoundChecks', '--', '--cleanup-claims-migration')
    Run-Check dotnet @('run', '--no-build', '--no-launch-profile', '--project', 'tests/UniSphere.LostAndFoundChecks', '--', '--uploader-details-only')
    Run-Check node @('UniSphere/tools/header-theme-checks.cjs')
    if ($Browser) { Run-Check node @('UniSphere/tools/header-checks.cjs') }

}
finally { $env:UNISPHERE_CHECK_CONNECTION = $previousCheckConnection }
