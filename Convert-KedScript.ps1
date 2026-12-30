#requires -Version 7.6
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Destination,
    [switch]$RepairExisting
)
$ErrorActionPreference = 'Stop'
$sourceRoot = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $Source).Path)
$target = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Destination, $PWD.Path))
if (!(Test-Path -LiteralPath (Join-Path $sourceRoot 'ked-project.json') -PathType Leaf)) { throw 'KED 작품 루트를 지정하세요.' }
if ($target -eq $sourceRoot -or $target.StartsWith($sourceRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or
    $sourceRoot.StartsWith($target+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) { throw '원본과 사본은 서로 다른 경로여야 합니다.' }
if ($RepairExisting) {
    if (!(Test-Path -LiteralPath (Join-Path $target 'ked-project.json') -PathType Leaf)) { throw '복구할 변환 사본을 지정하세요.' }
} elseif (Test-Path -LiteralPath $target) { throw '대상은 새 경로여야 합니다.' }

# Use the same snapshot, ownership checks and atomic writes as the Studio that opens it.
$core = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../ked-workbench/src/Kwb.Core')).Path
dotnet build "$core/Kwb.Core.csproj" -c Release -p:NuGetAudit=false --verbosity quiet | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Workbench 빌드 실패' }
$bin = Join-Path $core 'bin/Release/net10.0'
foreach ($name in 'Ked.AssetKeys','Ked.Presentation.Core','St.Spec','St.Authoring','Kwb.Protocol','Kwb.Core') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $bin "$name.dll"))
}
if (!$RepairExisting) {
    $sourceFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Force | Where-Object Name -ne '.ked')
    foreach ($item in $sourceFiles) {
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            ($item.PSIsContainer -and (Get-ChildItem -LiteralPath $item.FullName -Force -Recurse -Attributes ReparsePoint | Select-Object -First 1))) {
            throw "연결된 파일이나 폴더는 복사하지 않습니다 · $($item.Name)"
        }
    }
    [void](New-Item -ItemType Directory -Path $target)
    foreach ($item in $sourceFiles) { Copy-Item -LiteralPath $item.FullName -Destination $target -Recurse -Force }
}
$count = [Kwb.Core.StorySync]::ConvertObjectScripts($sourceRoot,$target,$RepairExisting.IsPresent)
[pscustomobject]@{ Project=$target; Converted=$count; PlaybackFiles=@(Get-ChildItem -LiteralPath "$target/game/script" -File -Filter '*.yarn').Count; Repair=$RepairExisting.IsPresent }
