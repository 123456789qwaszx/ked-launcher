namespace Kl.Core;

/// <summary>
/// 런처의 한 번 — 화면이 부르는 것은 이것 하나다. 아는 툴 · 깔린 판 · 받을 판 · 고른 판을 쥐고,
/// 새로 고침 · 받기 · 고르기 · 지우기 · 실행을 한다. 어느 것도 던지지 않고 결과로 답한다.
/// </summary>
public sealed class LauncherSession
{
    public const string SelfTool = "ked-launcher";

    private readonly LauncherPaths _paths;
    private readonly ToolsFile _tools;
    private readonly ReleaseCatalog _catalog;
    private readonly InstalledTools _installed;
    private readonly ToolInstaller _installer;
    private readonly ToolRunner _runner;
    private readonly IProcessStarter _starter;
    private readonly LauncherState _state;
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
        Func<DateTimeOffset>? clock = null)
    {
        _paths = paths;
        _tools = tools;
        _starter = starter;
        _launcherVersion = launcherVersion;
        _catalog = new ReleaseCatalog(source, paths, clock);
        _installed = new InstalledTools(paths);
        _installer = new ToolInstaller(source, paths);
        _runner = new ToolRunner(starter);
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

        return new LauncherSession(paths, tools, source, new SystemProcessStarter(), launcherVersion);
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
                    _tools.GuideOf(tool)))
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
        }

        return result;
    }

    /// <summary>「실행」이 열 판을 고른다 — 깔린 판만.</summary>
    public void Pick(string tool, ToolVersion version)
    {
        if (_installed.List(tool).Any(i => i.Version == version))
        {
            _state.Pick(tool, version);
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

        return result;
    }

    public RunResult Run(string tool)
        => ToolCard.Pick(_installed.List(tool), _state.Picked(tool)) is { } picked
            ? _runner.Run(picked)
            : new RunResult(false, "깔린 판이 없다");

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
