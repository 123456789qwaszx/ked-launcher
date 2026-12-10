namespace Kl.Core;

/// <summary>
/// 런처의 한 번 — 화면이 부르는 것은 이것 하나다. 아는 툴 · 깔린 판 · 받을 판 · 고른 판을 쥐고,
/// 새로 고침 · 받기 · 고르기 · 지우기 · 실행을 한다. 어느 것도 던지지 않고 결과로 답한다.
/// </summary>
public sealed class LauncherSession
{
    public const string SelfTool = "ked-launcher";

    /// <summary>플레이어의 묶음에 든 견본 프로젝트 — 깐 판의 폴더 바로 아래(런타임 docs/PLAN_player.md §5.4).</summary>
    public const string SampleFolderName = "sample-project";

    /// <summary>플레이어의 자리 파일 — 런처로 깔지 않은 플레이어(소스에서 지은 것)를 「재생」이 찾는 곳(docs/SPEC.md §6.1).</summary>
    public const string PlayerLocationName = "player";

    private readonly LauncherPaths _paths;
    private readonly ToolsFile _tools;
    private readonly ReleaseCatalog _catalog;
    private readonly InstalledTools _installed;
    private readonly ToolInstaller _installer;
    private readonly ToolRunner _runner;
    private readonly PlayerLink _player;
    private readonly IProcessStarter _starter;
    private readonly LauncherState _state;
    private readonly ProgramLocations? _locations;
    private readonly Dictionary<string, string> _locationProblems = new(StringComparer.Ordinal);
    private readonly ToolVersion _launcherVersion;
    private readonly Dictionary<string, ToolReleases> _releases = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private ToolReleases _self;

    public LauncherSession(
        LauncherPaths paths,
        ToolsFile tools,
        IReleaseSource source,
        IProcessStarter starter,
        ToolVersion launcherVersion,
        Func<DateTimeOffset>? clock = null,
        ProgramLocations? locations = null)
    {
        _paths = paths;
        _tools = tools;
        _starter = starter;
        _locations = locations;
        _launcherVersion = launcherVersion;
        _catalog = new ReleaseCatalog(source, paths, clock);
        _installed = new InstalledTools(paths);
        _installer = new ToolInstaller(source, paths);
        _runner = new ToolRunner(starter);
        _player = new PlayerLink(starter);
        _state = LauncherState.Load(paths.StateFile);

        WriteProblem = paths.WriteProblem();

        if (WriteProblem is null)
        {
            _installer.CleanLeftovers();
        }

        foreach (string tool in tools.Tools)
        {
            _releases[tool] = _catalog.Cached(tool);
        }

        _self = _catalog.Cached(SelfTool);

        // 자리 파일이 없거나 죽은 자리를 가리키면 메운다 — 살아 있는 자리는 덮지 않는다(마지막에 켠 것이 이긴다).
        WriteLocations(onlyMissing: true);
    }

    /// <summary>
    /// 런처 폴더(<paramref name="root"/>)의 <c>tools.json</c>을 읽어 연다. 릴리스의 자리는 GitHub —
    /// 환경 변수 <see cref="FolderReleaseSource.EnvironmentVariable"/>가 있으면 그 폴더다.
    /// </summary>
    /// <exception cref="LauncherConfigException"><c>tools.json</c>을 읽지 못했다.</exception>
    public static LauncherSession Open(string root, ToolVersion launcherVersion)
    {
        LauncherPaths paths = new(root);
        ToolsFile tools = ToolsFile.Read(paths.ToolsFile);

        IReleaseSource source = Environment.GetEnvironmentVariable(FolderReleaseSource.EnvironmentVariable) is { Length: > 0 } folder
            ? new FolderReleaseSource(folder)
            : new GitHubReleaseSource(tools.Owner, launcherVersion);

        return new LauncherSession(
            paths, tools, source, new SystemProcessStarter(), launcherVersion,
            locations: new ProgramLocations(ProgramLocations.DefaultDirectory()));
    }

    public ToolVersion LauncherVersion => _launcherVersion;

    /// <summary>처음 쓰는 사람의 안내(<c>tools.json</c>의 <c>guide</c>) — 없으면 <c>null</c>.</summary>
    public string? Guide => _tools.Guide;

    /// <summary>런처 폴더에 쓸 수 없는 까닭 — 있으면 받기가 막힌다.</summary>
    public string? WriteProblem { get; }

    /// <summary>런처 자신의 더 새 판 — 없으면 <c>null</c>.</summary>
    public ToolVersion? NewerLauncher
    {
        get
        {
            lock (_gate)
            {
                return _self.Latest is { } latest && latest.Version > _launcherVersion ? latest.Version : null;
            }
        }
    }

    /// <summary>카드 — <c>tools.json</c>의 차례.</summary>
    public IReadOnlyList<ToolCard> Cards()
    {
        Dictionary<string, IReadOnlyList<InstalledVersion>> installed = _tools.Tools.ToDictionary(tool => tool, _installed.List, StringComparer.Ordinal);

        Dictionary<string, ReleaseManifest> picked = new(StringComparer.Ordinal);

        foreach ((string tool, IReadOnlyList<InstalledVersion> versions) in installed)
        {
            if (ToolCard.Pick(versions, _state.Picked(tool)) is { } version)
            {
                picked[tool] = version.Manifest;
            }
        }

        IReadOnlyDictionary<string, IReadOnlyList<PinMismatch>> mismatches = PinCheck.Run(picked);

        lock (_gate)
        {
            return _tools.Tools
                .Select(tool => ToolCard.Build(
                    tool,
                    installed[tool],
                    _state.Picked(tool),
                    _releases[tool],
                    mismatches.TryGetValue(tool, out IReadOnlyList<PinMismatch>? found) ? found : [],
                    _tools.GuideOf(tool),
                    LocationNotices(tool, installed[tool])))
                .ToList();
        }
    }

    /// <summary>모든 툴(과 런처 자신)의 릴리스를 다시 묻는다. 한 툴이 닿지 않아도 나머지는 간다.</summary>
    public async Task RefreshAsync(CancellationToken cancellation)
    {
        List<string> names = [.. _tools.Tools, SelfTool];
        ToolReleases[] results = await Task.WhenAll(names.Select(name => _catalog.RefreshAsync(name, cancellation))).ConfigureAwait(false);

        // 새로 고침은 화면의 스레드 밖에서 끝난다 — 그동안 화면이 카드를 읽거나 받기를 누를 수 있다.
        lock (_gate)
        {
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i] == SelfTool)
                {
                    _self = results[i];
                }
                else
                {
                    _releases[names[i]] = results[i];
                }
            }
        }
    }

    /// <summary>받을 수 있는 최신 판을 깐다 — 끝나면 그 판을 고른다.</summary>
    public async Task<InstallResult> InstallAsync(string tool, IProgress<DownloadProgress>? progress, CancellationToken cancellation)
    {
        if (WriteProblem is { } problem)
        {
            return new InstallResult(InstallOutcome.Failed, $"런처 폴더에 쓸 수 없다 — {problem}");
        }

        ToolReleases? releases;

        lock (_gate)
        {
            _releases.TryGetValue(tool, out releases);
        }

        if (releases is not { Entry: { } entry, Latest: { } manifest, ManifestJson: { } json })
        {
            return new InstallResult(InstallOutcome.Failed, "받을 판을 모른다 — 새로 고친 뒤 다시");
        }

        InstallResult result = await _installer.InstallAsync(tool, entry, manifest, json, progress, cancellation).ConfigureAwait(false);

        if (result.Ok)
        {
            _state.Pick(tool, manifest.Version);
            WriteLocations(tool);
        }

        return result;
    }

    /// <summary>「실행」이 열 판을 고른다 — 깔린 판만.</summary>
    public void Pick(string tool, ToolVersion version)
    {
        if (_installed.List(tool).Any(i => i.Version == version))
        {
            _state.Pick(tool, version);
            WriteLocations(tool);
        }
    }

    /// <summary>판 하나를 지운다. 고른 판이었으면 남은 것 가운데 가장 높은 판이 골라진다.</summary>
    public RemoveResult Remove(string tool, ToolVersion version)
    {
        RemoveResult result = _installer.Remove(tool, version);

        if (result.Ok && _state.Picked(tool) == version)
        {
            _state.Pick(tool, null);
        }

        if (result.Ok)
        {
            // 지운 판을 가리키던 자리는 남은 판으로 옮긴다. 남은 판이 없으면 그대로 둔다 — 읽는 쪽이 "찾지 못했다"로 본다.
            WriteLocations(tool);
        }

        return result;
    }

    /// <summary>
    /// 고른 판의 실행 파일 자리를 PC에 적는다(docs/SPEC.md §6.1) — <c>tools.json</c>의 <c>programs</c>에 적힌 것만.
    /// 깔거나 판을 고르거나 지울 때는 그 툴의 것을 덮어쓰고, 켤 때는 없는 것 · 죽은 자리만 메운다.
    /// </summary>
    private void WriteLocations(string? tool = null, bool onlyMissing = false)
    {
        if (_locations is null || _tools.Programs is null)
        {
            return;
        }

        foreach ((string name, ProgramFile program) in _tools.Programs)
        {
            if (tool is not null && program.Tool != tool)
            {
                continue;
            }

            if (onlyMissing && _locations.Read(name) is not null)
            {
                continue;
            }

            if (ToolCard.Pick(_installed.List(program.Tool), _state.Picked(program.Tool)) is not { } picked)
            {
                continue;
            }

            string executable = Path.Combine(picked.Directory, program.File);

            if (!File.Exists(executable))
            {
                // 이 판에 그 파일이 없다 — 카드가 알린다(LocationNotices).
                continue;
            }

            if (_locations.Write(name, executable) is { } problem)
            {
                _locationProblems[name] = problem;
            }
            else
            {
                _locationProblems.Remove(name);
            }
        }
    }

    /// <summary>그 툴의 자리에 대해 카드가 알릴 것 — 고른 판에 그 파일이 없다 · 자리를 적지 못했다.</summary>
    private List<string> LocationNotices(string tool, IReadOnlyList<InstalledVersion> installed)
    {
        List<string> notices = [];

        if (_locations is null || _tools.Programs is null || ToolCard.Pick(installed, _state.Picked(tool)) is not { } picked)
        {
            return notices;
        }

        foreach ((string name, ProgramFile program) in _tools.Programs)
        {
            if (program.Tool != tool)
            {
                continue;
            }

            if (!File.Exists(Path.Combine(picked.Directory, program.File)))
            {
                notices.Add($"이 판에는 {program.File} 파일이 없다 — 다른 툴이 찾지 못한다({name}.txt에 자리를 적지 않았다)");
            }
            else if (_locationProblems.TryGetValue(name, out string? problem))
            {
                notices.Add($"{program.File} 파일의 자리를 PC에 적지 못했다 — {problem}");
            }
        }

        return notices;
    }

    public RunResult Run(string tool)
        => ToolCard.Pick(_installed.List(tool), _state.Picked(tool)) is { } picked
            ? _runner.Run(picked)
            : new RunResult(false, "깔린 판이 없다");

    // ── 프로젝트(docs/SPEC.md §8.4 · §8.5) ─────────────────────────────────

    /// <summary>연 프로젝트 폴더 — 마지막에 연 것이 맨 앞이다(지금 보이는 프로젝트).</summary>
    public IReadOnlyList<string> RecentProjects => _state.Projects;

    /// <summary>
    /// 지금 보이는 프로젝트를 폴더에서 다시 읽는다 — 진실은 폴더다(이야기를 더하거나 빼면 다음에 읽을 때 따라온다).
    /// 연 프로젝트가 없으면 <c>null</c>. 폴더가 사라졌거나 읽지 못하면 까닭이 든 결과.
    /// </summary>
    public ProjectRead? Project() => _state.Projects.Count > 0 ? KedProject.Read(_state.Projects[0]) : null;

    /// <summary>
    /// 프로젝트를 연다 — 고른 폴더에서 위로 올라가며 <c>ked-project.json</c>을 찾는다(이야기 폴더를 골라도 그 프로젝트가 열린다).
    /// 읽었으면 맨 앞에 기억한다. 프로젝트가 아니면 기억하지 않고 까닭을 돌려준다.
    /// </summary>
    public ProjectRead OpenProject(string folder)
    {
        if (KedProject.Find(folder) is not { } project)
        {
            return new ProjectRead(null, $"프로젝트가 아니다 — 이 폴더와 그 위에 {KedProject.FileName}이 없다: {folder}");
        }

        ProjectRead read = KedProject.Read(project);

        if (read.Project is not null)
        {
            _state.TouchProject(project);
        }

        return read;
    }

    /// <summary>그 프로젝트를 목록에서 잊는다 — 폴더는 건드리지 않는다.</summary>
    public void ForgetProject(string folder) => _state.ForgetProject(folder);

    /// <summary>
    /// 지금 프로젝트의 이야기를 플레이어에서 처음부터 튼다(<see cref="PlayerLink"/>). 플레이어는 런처가 깐 것(고른 판)이고,
    /// 깔지 않았으면 PC의 자리 파일이 가리키는 것이다(소스에서 지은 플레이어를 한 번 켠 PC).
    /// </summary>
    public PlayResult Play(string story)
    {
        if (_state.Projects.Count == 0)
        {
            return new PlayResult(PlayOutcome.Failed, "연 프로젝트가 없다");
        }

        return _player.PlayStory(_state.Projects[0], story, PlayerExecutable());
    }

    private string? PlayerExecutable()
    {
        if (_tools.ToolOf(ToolsFile.PlayerRole) is { } tool
            && ToolCard.Pick(_installed.List(tool), _state.Picked(tool)) is { } picked
            && ToolRunner.Executable(picked, out _) is { } executable)
        {
            return executable;
        }

        return _locations?.Read(PlayerLocationName);
    }

    /// <summary>
    /// 그 일을 맡은 툴(<c>tools.json</c>의 <c>roles</c>)을 열 것의 경로와 함께 연다 — 「쓰기」는 이야기의 프로젝트 파일, 「연출」은
    /// 이야기 폴더, 「몸짓」은 저작본. 툴은 받은 것을 연 채 뜬다(인자를 받기 전의 판은 그냥 뜬다).
    /// </summary>
    public RunResult OpenWith(string role, string path)
    {
        if (_tools.ToolOf(role) is not { } tool)
        {
            return new RunResult(false, $"이 런처의 tools.json에 그 일({role})을 맡은 툴이 없다");
        }

        return ToolCard.Pick(_installed.List(tool), _state.Picked(tool)) is { } picked
            ? _runner.Run(picked, path)
            : new RunResult(false, "그 툴이 깔려 있지 않다 — 아래 카드에서 받는다");
    }

    /// <summary>그 일을 맡은 툴의 이름 — 깔린 판의 이름, 없으면 저장소 이름. 맡은 툴이 없으면 <c>null</c>.</summary>
    public string? ToolTitle(string role)
    {
        if (_tools.ToolOf(role) is not { } tool)
        {
            return null;
        }

        return ToolCard.Pick(_installed.List(tool), _state.Picked(tool))?.Manifest.Name ?? tool;
    }

    /// <summary>깐 플레이어(고른 판)의 판 — 깔리지 않았으면 <c>null</c>.</summary>
    public ToolVersion? InstalledPlayer
        => _tools.ToolOf(ToolsFile.PlayerRole) is { } tool ? ToolCard.Pick(_installed.List(tool), _state.Picked(tool))?.Version : null;

    /// <summary>
    /// 프로젝트가 맞춘 플레이어의 판(<c>player</c> 칸)과 깐 플레이어를 견준 한 줄 — "맞음"이거나 "새 판이 필요함". 칸이 없으면 <c>null</c>.
    /// </summary>
    public PlayerMatch? MatchPlayer(ProjectView project)
        => project.Player is { } wanted ? PlayerMatch.Of(wanted, InstalledPlayer) : null;

    /// <summary>
    /// 견본 프로젝트를 받는다 — 깐 플레이어 곁의 견본을 <paramref name="parent"/> 안에 <c>sample-project</c> 폴더로 복사하고 연다.
    /// 깐 폴더 안의 견본은 손대지 않는 본보기다(판을 갈면 잃는다) — 고쳐 볼 것은 이 사본이다.
    /// </summary>
    public ProjectRead TakeSample(string parent)
    {
        if (_tools.ToolOf(ToolsFile.PlayerRole) is not { } tool
            || ToolCard.Pick(_installed.List(tool), _state.Picked(tool)) is not { } picked)
        {
            return new ProjectRead(null, "견본은 플레이어의 묶음에 들어 있다 — 아래 Player 카드에서 플레이어를 먼저 받는다");
        }

        string destination = Path.Combine(parent, SampleFolderName);

        return KedProject.CopySample(Path.Combine(picked.Directory, SampleFolderName), destination) is { } problem
            ? new ProjectRead(null, $"견본을 받지 못했다 — {problem}")
            : OpenProject(destination);
    }

    /// <summary>빈 프로젝트의 틀을 그 폴더에 세우고 연다 — 깐 플레이어가 있으면 그 판을 <c>player</c> 칸에 적는다.</summary>
    public ProjectRead NewProject(string folder)
    {
        string? player = InstalledPlayer is { } version ? PlayerMatch.Short(version) : null;

        return KedProject.Create(folder, player) is { } problem
            ? new ProjectRead(null, $"프로젝트를 만들지 못했다 — {problem}")
            : OpenProject(folder);
    }

    /// <summary>주소를 브라우저로 연다 — 릴리스 노트 · 설명서 · 런처의 새 판.</summary>
    public string? OpenPage(string url) => _starter.Open(url);

    /// <summary>런처 자신의 릴리스 쪽.</summary>
    public string? SelfPage
    {
        get
        {
            lock (_gate)
            {
                return _self.Entry?.PageUrl is { } url && url.StartsWith("https://", StringComparison.Ordinal) ? url : null;
            }
        }
    }
}
