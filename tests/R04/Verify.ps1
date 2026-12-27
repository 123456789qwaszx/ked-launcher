param([Parameter(Mandatory)][string]$Root)
$ErrorActionPreference = 'Stop'
$Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
if ((Get-Content -LiteralPath (Join-Path $Root 'test-only.txt') -Raw) -ne 'Launcher R04') { throw 'Expected a prepared test project.' }
$oldRoot = $env:KED_R04_TEST_ROOT
$oldStep = $env:KED_R04_TEST_STEP
$env:KED_R04_TEST_ROOT = $Root
$env:KED_R04_TEST_STEP = 'verify'
try {
    $dll = Join-Path $PSScriptRoot '../../tests/Kl.Core.Tests/bin/Release/net10.0/Kl.Core.Tests.dll'
    dotnet vstest $dll '--TestCaseFilter:FullyQualifiedName=Kl.Core.Tests.SourceHistoryTests.RoundTrip'
    if ($LASTEXITCODE -ne 0) { throw 'Launcher round trip failed.' }
    $outputs = @("reapplied/ked-sources.json","direct/ked-sources.json","All.zip","Used.zip")
    foreach ($name in $outputs) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $Root $name)).Hash
        Write-Output "$name $hash"
    }
} finally {
    $env:KED_R04_TEST_ROOT = $oldRoot
    $env:KED_R04_TEST_STEP = $oldStep
}
