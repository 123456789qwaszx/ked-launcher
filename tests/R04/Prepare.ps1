param([Parameter(Mandatory)][string]$Root)
$ErrorActionPreference = 'Stop'
$Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
if (!(Test-Path -LiteralPath $Root)) { [IO.Directory]::CreateDirectory($Root) | Out-Null }
if (Get-ChildItem -LiteralPath $Root -Force) { throw 'Use a new, empty test directory.' }
$oldRoot = $env:KED_R04_TEST_ROOT
$oldStep = $env:KED_R04_TEST_STEP
$env:KED_R04_TEST_ROOT = $Root
$env:KED_R04_TEST_STEP = 'prepare'
try {
    $dll = Join-Path $PSScriptRoot '../../tests/Kl.Core.Tests/bin/Release/net10.0/Kl.Core.Tests.dll'
    dotnet vstest $dll '--TestCaseFilter:FullyQualifiedName=Kl.Core.Tests.SourceHistoryTests.RoundTrip'
    if ($LASTEXITCODE -ne 0) { throw 'Launcher round trip failed.' }
    $outputs = @("project/ked-sources.json","alternate/ked-sources.json","test-only.txt")
    foreach ($name in $outputs) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $Root $name)).Hash
        Write-Output "$name $hash"
    }
} finally {
    $env:KED_R04_TEST_ROOT = $oldRoot
    $env:KED_R04_TEST_STEP = $oldStep
}
