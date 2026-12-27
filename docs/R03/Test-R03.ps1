#requires -Version 7.2
param([string]$Dll = "$PSScriptRoot/bin/Ked.AssetKeys.dll")
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
function Require-R03($condition, $message) { if (!$condition) { throw $message } }
function Read-R03($file) { Get-Content -LiteralPath "$PSScriptRoot/fixtures/$file.json" -Raw -Encoding utf8 | ConvertFrom-Json }
$files = @(Get-ChildItem -LiteralPath "$PSScriptRoot/tasks" -Filter '*.md')
Require-R03 ($files.Count -eq 10) 'Expected ten per-repository tasks.'
$path = (Resolve-Path -LiteralPath $Dll).Path
Add-Type -Path $path
$cases = Read-R03 keys
$entries = [Collections.Generic.List[ValueTuple[Ked.AssetKeys.AssetKind,string]]]::new()
foreach ($row in $cases.valid) {
    $kind = [Ked.AssetKeys.AssetKind]$row[0]
    $key = [Ked.AssetKeys.AssetKey]::FromProjectPath($kind,$row[1])
    Require-R03 ($key.Value -ceq $row[2]) "Wrong key $row"
    Require-R03 ($key.Equals([Ked.AssetKeys.AssetKey]::FromProjectPath($kind,$key.NewProjectPath()))) "Round trip $row"
    $entries.Add([ValueTuple]::Create($kind,[string]$row[1]))
}
$index = [Ked.AssetKeys.AssetIndex]::new($entries)
foreach ($row in $cases.valid) {
    $key = [Ked.AssetKeys.AssetKey]::Parse($row[0],$row[2])
    Require-R03 ($index.Resolve($key) -ceq $row[1]) "Original path $row"
}
foreach ($row in $cases.invalid) {
    try { [void][Ked.AssetKeys.AssetKey]::Parse($row[0],$row[1]); throw "Accepted $row" }
    catch { if ($_.Exception.GetBaseException() -isnot [FormatException]) { throw } }
}
foreach ($row in $cases.collision) {
    $entries.Clear()
    foreach ($file in $row[1..2]) { $entries.Add([ValueTuple]::Create([Ked.AssetKeys.AssetKind]$row[0],[string]$file)) }
    try { [void][Ked.AssetKeys.AssetIndex]::new($entries); throw "Missed collision $row" }
    catch {
        $e = $_.Exception.GetBaseException()
        if ($e -isnot [FormatException] -or !$e.Message.Contains($row[1]) -or !$e.Message.Contains($row[2])) { throw }
    }
}
$usage = Read-R03 usage
$template = Read-R03 template-assets
Require-R03 ($usage.format -ceq 'st-assets/3' -and $usage.projectId -cmatch '^[0-9a-f]{32}$' -and $usage.problems.Count -eq 0) 'Usage example'
Require-R03 ($template.format -ceq 'ked-template-assets/1' -and $template.templateId -ceq 'ked-template-cycle') 'Template example'
foreach ($entry in @($usage.uses.resolved) + @($template.assets)) {
    Require-R03 ([Ked.AssetKeys.AssetKey]::Parse($entry.kind,$entry.key).Value -ceq $entry.key) 'Non-canonical example'
}
"PASS R03 valid=$($cases.valid.Count) invalid=$($cases.invalid.Count) collisions=$($cases.collision.Count) tasks=$($files.Count)"
"SHA256 $((Get-FileHash -LiteralPath $path).Hash)"
