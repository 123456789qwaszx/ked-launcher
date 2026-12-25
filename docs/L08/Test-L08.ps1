#requires -Version 7.5
param([string]$Kit = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
function Check($ok, $why) { if (!$ok) { throw "L08: $why" } }
function SHA($path) { (Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant() }
function ReadDoc($path, $schema) {
    $raw = Get-Content -LiteralPath $path -Raw -Encoding utf8
    if ($schema) { Check (Test-Json -Json $raw -SchemaFile "$Kit/schemas/$schema.schema.json") $path }
    $raw | ConvertFrom-Json -AsHashtable -Depth 60 -NoEnumerate
}
function Reject($doc, $schema) {
    $json = ConvertTo-Json -InputObject $doc -Depth 50
    $ok = Test-Json -Json $json -SchemaFile "$Kit/schemas/$schema.schema.json" -ErrorAction SilentlyContinue
    Check (!$ok) "invalid $schema accepted"
}
function TestArguments($v) {
    $m = @{}
    $a = $v.argv
    if ($a.Count % 2) { return $false }
    for ($i=0; $i -lt $a.Count; $i+=2) {
        $k = $a[$i]
        if ($m.ContainsKey($k) -or $k -cnotmatch '^--[a-z-]+$') { return $false }
        $m[$k] = $a[$i+1]
    }
    if ($m['--project'] -cne 'D:\KED\야간 열차') { return $false }
    $mode = $m['--ked-launch']
    if ($v.distribution -ne ($mode -ceq 'distributionHome')) { return $false }
    switch -CaseSensitive ($mode) {
        { $_ -cin 'previewStart','studioHome','distributionHome' } { return $m.Count -eq 2 }
        'previewLine' { return $m.Count -eq 3 -and $m['--preview-line'] -cmatch '^line:[\w-]+$' }
        'seek' {
            $t = $m['--at-us']
            return $m.Count -eq 4 -and $m['--preview-line'] -cmatch '^line:[\w-]+$' -and $t -match '^[0-9]+$' -and $null -ne ($t -as [long])
        }
        'stand' {
            if (!$m['--stand']) { return $false }
            foreach ($k in $m.Keys) {
                if ($k -cin '--project','--ked-launch') { continue }
                if (($k -cnotin '--stand','--beside','--background') -or ($m[$k] -notmatch '^[\w-]+$')) { return $false }
            }
            return $true
        }
        default { return $false }
    }
}
$examples = "$Kit/examples"
$session = ReadDoc "$examples/session.json" session
$pkg = ReadDoc "$examples/template.json" template
$start = ReadDoc "$examples/start.json" start
$release = ReadDoc "$examples/distribution.json" project
Check ($release.distribution -and $release.projectId -ceq $session.projectId -and $pkg.executable -ceq "Player/$($start.player)" -and $start.sha256 -ceq $pkg.files[0].sha256) 'package'
$session.binding = @{}
Reject $session session
$release.story = 'old'
Reject $release project
$start.player = '../KedPlayer.exe'
Reject $start start
$pkg.launch = 'ked-launch/1'
Reject $pkg template
$cli = ReadDoc "$examples/cli.json"
foreach ($v in $cli) { Check ((TestArguments $v) -eq $v.accept) ($v.argv -join ' ') }
$d = ReadDoc "$examples/display.json"
foreach ($v in $d.cases) {
    $accept = !$v.consumed
    foreach ($k in $d.pending.Keys) { if ($v.reply[$k] -cne $d.pending[$k]) { $accept = $false } }
    Check ($accept -eq $v.accept) 'display'
}
Write-Host "PASS schemas, CLI $($cli.Count), display $($d.cases.Count)"
$ids = @{}
$texts = @{}
foreach ($key in 'empty','dialogue','classic','cycle') {
    $root = "$Kit/fixtures/$key"
    $path = "$root/ked-project.json"
    $project = ReadDoc $path project
    Check (!$project.Contains('distribution') -and !$ids.ContainsKey($project.projectId)) "$key identity"
    $ids[$project.projectId] = $true
    foreach ($old in 'stories','game/story','ked-player.json','story/story','story/runtime.target.json') {
        Check (!(Test-Path -LiteralPath "$root/$old")) "$key legacy $old"
    }
    if ($key -eq 'empty') {
        Check (@(Get-ChildItem $root -Force).Count -eq 1) 'empty'
        Write-Host 'PASS empty'
        continue
    }
    $src = "$root/story"
    $game = "$root/game/script"
    $index = ReadDoc "$game/index.json" script
    $book = ReadDoc "$src/project.vnproject.json"
    $count = @{dialogue=1;classic=2;cycle=8}[$key]
    Check ($book.files.Count -eq $count -and $book.chapters.Count -eq $count -and $index.chapters.Count -eq $count) "$key count"
    $lines = @{}
    $nodes = @{}
    $chapters = @{}
    $receipts = @{}
    foreach ($f in (ReadDoc "$src/exported/.delivered.json").files) {
        Check ($f.folder -ceq '../../game/script' -and $f.name -cmatch '^[\w-]+(\.progression\.json|\.yarn)$|^index\.json$') 'delivery'
        $receipts.Add($f.name, $f.sha256)
    }
    if ($key -eq 'classic') {
        Check ($session.projectId -ceq $project.projectId -and $session.projectHash -ceq (SHA $path) -and $index.startChapterId -ceq 'z_depart') 'classic identity'
        $composed = (ReadDoc "$src/staging/.composed.json").files
        foreach ($k in $composed.Keys) { $receipts.Add($k,$composed[$k]) }
    }
    $outputs = @(Get-ChildItem $game -File -Force)
    Check ($outputs.Count -eq 1+2*$count -and $outputs.Count -eq $receipts.Count) "$key outputs"
    foreach ($file in $outputs) { Check ($receipts[$file.Name] -ceq (SHA $file.FullName)) "$key hash $file" }
    for ($i=0; $i -lt $count; $i++) {
        $ref = $book.files[$i]
        $ch = $book.chapters[$i]
        $id = $ch.chapterId
        $chapters.Add($id,$true)
        $name = $index.chapters[$i]
        Check ($ref.id -cmatch '^sf_[0-9]+$' -and $ref.path -ceq "chapters/$($ref.id).vnstory.json" -and $name -ceq "$id.progression.json") "$key reference"
        $board = ReadDoc "$src/$($ref.path)"
        $graph = ReadDoc "$game/$name"
        Check ($board.fileId -ceq $ref.id -and $graph.ChapterId -ceq $id -and (SHA "$game/$name") -ceq (SHA "$src/exported/$name")) $name
        Check ($graph.StartEpisodeId -cin $graph.Nodes.EpisodeId -and $graph.Nodes.Count -eq $board.nodes.Count) "$id entry"
        $y = "$($id)_room.yarn"
        $raw = Get-Content "$src/exported/yarn/$y" -Raw
        $final = Get-Content "$game/$y" -Raw
        if ($id -eq 'z_depart') {
            Check ($raw -notmatch '<<at' -and $final -match '<<at start shot_zoom' -and $final -ceq (Get-Content "$src/staging/$y" -Raw)) 'staging'
        } else { Check ($raw -ceq $final) "$y fallback" }
        foreach ($node in $graph.Nodes) {
            $ep = $node.EpisodeId
            $nodes.Add($ep,$true)
            foreach ($edge in $node.NextOptions) { Check ($edge.TargetEpisodeId -cin $graph.Nodes.EpisodeId) "$ep edge" }
            $row = @($board.nodes | Where-Object episodeMark -CEQ $ep)
            Check ($row.Count -eq 1 -and $ep -cin $ch.episodes.episodeId -and $raw.Contains("title: $($node.DialogueEntryId)")) "$ep node"
            if ($index.startChapterId -ceq $id -and $graph.StartEpisodeId -ceq $ep) { Check ($book.startNode -ceq $row[0].id) 'startNode' }
            $scriptData = $row[0].script
            foreach ($line in $scriptData.lines) {
                $lid = $line.id
                $text = $scriptData.locales[0].entries[$lid].text
                $lines.Add($lid,$text)
                Check ($raw.Contains("$text #line:$lid") -and $final.Contains("$text #line:$lid")) "$key $lid"
            }
        }
    }
    Check ($chapters.ContainsKey($index.startChapterId) -and $lines.Count -eq @{dialogue=1;classic=2;cycle=11}[$key]) "$key lines"
    $texts[$key] = $lines['demo_001']
    if ($key -eq 'cycle') {
        $schedule = ReadDoc "$root/game/cycle/schedule.json"
        Check ($schedule.Count -eq 9 -and $index.startChapterId -ceq 'ch_open') 'schedule'
        foreach ($slot in $schedule) { Check ($slot.ChapterId -cin $chapters.Keys) $slot.Id }
    }
    $index.chapters[0] = '../outside.progression.json'
    Reject $index script
    Write-Host "PASS $key chapters=$count lines=$($lines.Count)"
}
Check ($texts.dialogue -and $texts.classic -and $texts.dialogue -cne $texts.classic) 'cross-project line identity'
Write-Host 'PASS L08-4C'
