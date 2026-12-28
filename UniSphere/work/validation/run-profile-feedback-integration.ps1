$repo = Split-Path (Get-Location) -Parent
$log = Join-Path (Get-Location) 'work\validation\profile-feedback-server.log'
$errLog = Join-Path (Get-Location) 'work\validation\profile-feedback-server-errors.log'
$testDll = Join-Path $env:TEMP 'unisphere-profile-feedback-tests\UniSphere.LostAndFoundChecks.dll'
$fixture = Start-Process dotnet -ArgumentList ('"' + $testDll + '" --profile-feedback-browser') -WorkingDirectory $repo -WindowStyle Hidden -RedirectStandardOutput $log -RedirectStandardError $errLog -PassThru
try {
    $ready = $null
    for ($attempt=0; $attempt -lt 240; $attempt++) {
        $ready = Get-Content -LiteralPath $log | Select-String 'MOTION BROWSER READY: (http://127.0.0.1:\d+)' | Select-Object -Last 1
        if ($ready) { break }
        if ($fixture.HasExited) { Get-Content -LiteralPath $errLog; throw 'Disposable fixture exited before ready.' }
        Start-Sleep -Milliseconds 250
    }
    if (!$ready) { throw 'Disposable fixture startup timed out.' }
    $env:UNISPHERE_MOTION_URL = $ready.Matches[0].Groups[1].Value
    node work/validation/profile-feedback-integration-browser.cjs
    if ($LASTEXITCODE -ne 0) { throw 'Additional browser regression failed.' }
} finally {
    if ($ready) { Invoke-WebRequest -Uri ($env:UNISPHERE_MOTION_URL + '/__motion/stop') -Method Post -UseBasicParsing | Out-Null }
}
