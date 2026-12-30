#requires -Version 7.0
param([Parameter(Mandatory)][string]$Source, [Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$id = 'ked-template-yuzu'
$version = '1.2.0'
$hash = '190de315e0b090d6b58fd3a7e9da297c08642d86e29adf0cd66c2b2eac51036d'
$asset = "$id-v$version-win-x64.zip"
$sourceFile = Get-Item -LiteralPath $Source
if ((Get-FileHash -LiteralPath $sourceFile.FullName -Algorithm SHA256).Hash -ne $hash) {
    throw 'Yuzu package SHA-256 mismatch'
}
$folder = Join-Path $Destination $id
if (Test-Path -LiteralPath $folder) { throw "Use a clean template feed. Already exists $folder" }
$release = Join-Path $folder "v$version"
$null = New-Item -ItemType Directory -Path $release
$null = New-Item -ItemType Directory -Path "$folder/screenshots"
Copy-Item -LiteralPath $sourceFile.FullName -Destination "$release/$asset"
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path "$release/$asset").Path)
try {
    $manifest = $zip.GetEntry('ked-template.json')
    $stream = $manifest.Open()
    try { $fingerprint = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash.ToLowerInvariant() }
    finally { $stream.Dispose() }
    $reader = [IO.StreamReader]::new($manifest.Open())
    try { $template = $reader.ReadToEnd() | ConvertFrom-Json }
    finally { $reader.Dispose() }
    if ($template.templateId -cne $id -or $template.version -cne $version -or
        $template.executable -cne 'Player/KedPlayer.exe') { throw 'Unexpected Yuzu manifest' }
    $catalog = $template.catalog
    foreach ($shot in $catalog.screenshots) {
        if ($shot.path -cnotmatch '^Editor/(screenshots/[a-zA-Z0-9_-]+[.]png)$') { throw 'Invalid screenshot path' }
        $entry = $zip.GetEntry($shot.path)
        $shot.path = $Matches[1]
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $folder $shot.path))
    }
    $catalog | ConvertTo-Json -Depth 12 | Set-Content "$folder/catalog.json" -Encoding utf8NoBOM
    $fingerprint | Set-Content "$release/ked-template.sha256" -Encoding utf8NoBOM
    [ordered]@{
        format = 'ked-release/1'
        tool = $id
        name = $catalog.name
        version = $version
        packages = @{ 'win-x64' = [ordered]@{
            asset = $asset
            run = $template.executable
            sha256 = $hash
            size = $sourceFile.Length
        } }
    } | ConvertTo-Json -Depth 8 | Set-Content "$release/release.json" -Encoding utf8NoBOM
} finally { $zip.Dispose() }
