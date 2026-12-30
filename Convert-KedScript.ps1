#requires -Version 7.6
# Convert a project into a new directory. Keep the original and its editing locks intact.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Destination
)
$ErrorActionPreference = 'Stop'
$sourceRoot = (Resolve-Path -LiteralPath $Source).Path.TrimEnd([IO.Path]::DirectorySeparatorChar)
$target = [IO.Path]::GetFullPath($Destination, $PWD.Path)
if (!(Test-Path -LiteralPath (Join-Path $sourceRoot 'ked-project.json') -PathType Leaf)) { throw 'KED 작품 루트를 지정하세요.' }
if ((Test-Path -LiteralPath $target) -or $target.StartsWith($sourceRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) {
    throw '원본 밖에 있는 새 대상 폴더를 지정하세요.'
}
foreach ($name in 'Ked.AssetKeys','Ked.Presentation.Core','St.Spec','St.Authoring') {
    $lib = Join-Path $PSScriptRoot "lib/R03/$name.dll"
    [void][Reflection.Assembly]::LoadFrom($lib)
}
$spec = [Ked.Presentation.Core.StageCommandSpecTable]::Default
$sourceFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Force | Where-Object Name -ne '.ked')
foreach ($item in $sourceFiles) {
    if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        ($item.PSIsContainer -and (Get-ChildItem -LiteralPath $item.FullName -Force -Recurse -Attributes ReparsePoint | Select-Object -First 1))) {
        throw "연결된 파일이나 폴더는 복사하지 않습니다 · $($item.Name)"
    }
}
[void](New-Item -ItemType Directory -Path $target)
foreach ($item in $sourceFiles) { Copy-Item -LiteralPath $item.FullName -Destination $target -Recurse -Force }
$settings = [St.Authoring.Composing.ComposeSettings]::FromRoot($target)
if (!(Test-Path -LiteralPath $settings.Staging)) { throw '변환할 story/staging 폴더가 없습니다.' }

function Invoke-KedComposition([bool]$CheckOnly) {
    $result = [St.Authoring.Composing.ComposeFolder]::Run($settings.Staging,$settings,$CheckOnly,$spec)
    if ($result.Held -or !$result.Result.Ok) {
        $reasons = @($result.Result.Errors) + @($result.Files | Where-Object Reason | ForEach-Object { "$($_.Name) · $($_.Reason)" })
        throw ('합성 보류 · ' + ($reasons -join ', '))
    }
    return $result
}

$before = Invoke-KedComposition $true
$files = Get-ChildItem -LiteralPath $settings.Staging -Filter '*.yarn' -File |
    Where-Object { ![St.Authoring.Composing.LayerComposer]::IsRetiredName($_.Name) }
$converted = 0
foreach ($file in $files) {
    $old = [IO.File]::ReadAllText($file.FullName)
    if ([Ked.Presentation.Core.KedScript]::IsSource($old)) { continue }
    $script = [Ked.Presentation.Core.KedScript]::Format($old)
    $program = [Ked.Presentation.Core.KedScript]::Compile($script)
    if ([Ked.Presentation.Core.KedScript]::Format($program) -cne $script) { throw "왕복 변환 불일치 · $file" }
    if ($script -cne $old) {
        [IO.File]::WriteAllText($file.FullName,$script)
        $converted++
    }
}
$after = Invoke-KedComposition $true
if ($before.Result.Game.Count -ne $after.Result.Game.Count) { throw '재생 파일 수가 변경됐습니다.' }
foreach ($entry in $before.Result.Game.GetEnumerator()) {
    if (!$after.Result.Game.ContainsKey($entry.Key)) { throw "재생 파일 누락 · $($entry.Key)" }
    $value = $after.Result.Game[$entry.Key]
    if ($null -eq $entry.Value -and $null -eq $value) { continue }
    if ($null -eq $entry.Value -or $null -eq $value) { throw "재생 파일 삭제 여부 변경 · $($entry.Key)" }
    if ([Ked.Presentation.Core.KedScript]::Format($entry.Value) -cne [Ked.Presentation.Core.KedScript]::Format($value)) {
        throw "원본과 변환 후 재생 내용이 다릅니다 · $($entry.Key)"
    }
}
[void](Invoke-KedComposition $false)
$check = Invoke-KedComposition $true
if ($check.Files.Count -ne 0) { throw '재합성 결과가 일정하지 않습니다.' }
[pscustomobject]@{ Project=$target; Converted=$converted; PlaybackFiles=$check.Scenes }
