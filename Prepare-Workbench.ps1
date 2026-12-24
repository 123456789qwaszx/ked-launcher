param([Parameter(Mandatory)][string]$Source, [Parameter(Mandatory)][string]$Destination, [switch]$Pinned)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -eq 5) { $env:PSModulePath = "$PSHOME\Modules;$env:PSModulePath" }
$Source = (Resolve-Path $Source).Path
$Destination = [IO.Path]::GetFullPath($Destination)
$pin = Get-Content -Encoding utf8 "$PSScriptRoot/workbench.lock.json" -Raw | ConvertFrom-Json
if ($Pinned) {
    $head = git -C $Source rev-parse HEAD
    if ($LASTEXITCODE -or $head -ne $pin.commit -or (git -C $Source status --porcelain --untracked-files=normal)) {
        throw 'Workbench 소스 버전을 확인하세요.'
    }
}
if ((Get-Content -Encoding utf8 "$Source/VERSION" -Raw).Trim() -ne $pin.version) { throw 'Workbench 버전 불일치' }
foreach ($file in 'Control.cs','Contract.cs') {
    $a = (Get-Content -Encoding utf8 "$Source/src/Kwb.Protocol/$file" -Raw).Replace("`r","")
    $b = (Get-Content -Encoding utf8 "$PSScriptRoot/src/Kl.Core/WorkbenchV1/$file" -Raw).Replace("`r","")
    if ($a.TrimEnd() -cne $b.TrimEnd()) { throw "Workbench 통신 규격 불일치 $file" }
}
& "$Source/Publish-Workbench.ps1" -Destination $Destination -NoZip -Options @('-p:NuGetAudit=false')
$manifest = Get-Content -Encoding utf8 "$Destination/workbench.json" -Raw | ConvertFrom-Json
if ($manifest.version -ne $pin.version -or $manifest.protocol -ne 1 -or
    $manifest.sha256 -ne (Get-FileHash "$Destination/KedWorkbench.exe").Hash) { throw 'Workbench 설치 검증 실패' }
