# Run with the path of a trusted, published Kte.App directory.
param(
    [Parameter(Mandatory)][string] $Published,
    [Parameter(Mandatory)][string] $LauncherRoot
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $Published).Path
$root = (Resolve-Path -LiteralPath $LauncherRoot).Path
foreach ($file in 'KedTemplateEditor.exe','KedTemplateEditor.dll','Kte.Core.dll','KedTemplateEditor.runtimeconfig.json') {
    if (!(Test-Path -LiteralPath (Join-Path $source $file) -PathType Leaf)) { throw "Missing $file" }
}
$tools = [IO.Directory]::CreateDirectory((Join-Path $root 'tools')).FullName
$target = Join-Path $tools 'template-editor'
if ((Get-Item -LiteralPath $tools).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked tools folder' }
if ($tools.StartsWith($source + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or $tools -eq $source) { throw 'Publish outside tools first' }
$id = [Guid]::NewGuid().ToString('N')
$stage = Join-Path $tools "editor-stage-$id"
$backup = Join-Path $tools "editor-backup-$id"
Copy-Item -LiteralPath $source -Destination $stage -Recurse
if (Test-Path -LiteralPath $target) {
    [IO.Directory]::Move($target, $backup)
    Write-Output "Previous installation retained at $backup"
}
try { [IO.Directory]::Move($stage, $target) }
catch {
    if (Test-Path -LiteralPath $backup) { [IO.Directory]::Move($backup, $target) }
    throw
}
