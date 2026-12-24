namespace Kl.Core;

public sealed record TemplateEntry(string Id, string Version, InstalledTemplate? Package, string? Problem);

public sealed partial class LauncherSession
{
    private readonly TemplateStore _templates;
    private readonly IReleaseSource _templateSource;

    public async Task<(InstalledTemplate? Package, string? Problem)> DownloadTemplateAsync(
        string id, IProgress<DownloadProgress>? progress, CancellationToken token)
    {
        if (id is not (CatalogTemplate.Classic or CatalogTemplate.Cycle))
            return (null, "공식 카탈로그에 없는 템플릿입니다.");
        if (WriteProblem != null) return (null, WriteProblem);
        string? zip = null;
        try
        {
            token.ThrowIfCancellationRequested();
            var source = _templateSource;
            var local = Path.Combine(_paths.Root, "template-feed");
            if (source is GitHubReleaseSource && Directory.Exists(Path.Combine(local, id)))
                source = new FolderReleaseSource(local);
            var listing = await source.ListAsync(id, null, token).ConfigureAwait(false);
            if (listing.Status == ListingStatus.RateLimited) return (null, "다운로드 요청이 많습니다. 잠시 후 다시 시도하세요.");
            if (listing.Status == ListingStatus.Offline) return (null, "배포 서버에 연결할 수 없습니다. 네트워크를 확인하세요.");
            var entry = listing.Entries.FirstOrDefault(e => e.Assets.ContainsKey("ked-template.sha256"));
            if (entry == null) return (null, "다운로드할 배포본을 찾을 수 없습니다. ZIP이나 폴더가 있으면 가져올 수 있습니다.");
            var json = await source.ReadTextAsync(entry.ManifestLocation, token).ConfigureAwait(false);
            var manifest = ReleaseManifest.Parse(json, id, entry.Version).Manifest;
            if (manifest == null || !manifest.Packages.TryGetValue("win-x64", out var package) ||
                package.Sha256 == null || !entry.Assets.TryGetValue(package.Asset, out var url))
                return (null, "Windows용 템플릿 배포 정보를 확인할 수 없습니다.");
            var fingerprint = (await source.ReadTextAsync(entry.Assets["ked-template.sha256"], token)
                .ConfigureAwait(false)).Trim().ToLowerInvariant();
            if (!TemplateBinding.Digest(fingerprint)) return (null, "템플릿 지문 형식이 올바르지 않습니다.");
            zip = Path.Combine(Path.GetTempPath(), $"ked-{Guid.NewGuid():N}.zip");
            await source.DownloadAsync(url, zip, progress, token).ConfigureAwait(false);
            if (await ToolInstaller.HashAsync(zip, token).ConfigureAwait(false) != package.Sha256)
                return (null, "다운로드한 ZIP이 배포 정보와 다릅니다. 다시 시도하세요.");
            var installed = _templates.Install(zip, fingerprint, token, id, entry.Version.ToString());
            _firstWarning = null;
            lock (_listGate) _displayList = null;
            return (installed, null);
        }
        catch (OperationCanceledException) { return (null, "다운로드를 취소했습니다."); }
        catch (Exception e) when (CastingError(e) || e is ReleaseSourceException or FormatException)
        {
            return (null, "템플릿 다운로드 실패 · " + e.Message);
        }
        finally
        {
            if (zip != null)
            {
                try { File.Delete(zip); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    public Stream OpenScreenshot(InstalledTemplate game, CatalogScreenshot shot)
    {
        var m = game.Manifest;
        if (m.Catalog == null || !m.Catalog.Screenshots.Contains(shot))
            throw new InvalidDataException("등록되지 않은 스크린샷입니다.");
        var path = ContentUnit.Resolve(_templates.Folder(m.TemplateId, m.Version), shot.Path);
        return File.OpenRead(path);
    }
    private readonly Lock _listGate = new();
    private (long At, IReadOnlyList<TemplateEntry> Entries)? _displayList;

    // 공식 배포와 동봉본은 호출자가 따로 받은 manifest 지문을 반드시 대조한다.
    public (InstalledTemplate? Package, string? Problem) InstallTemplate(string source, string? expectedFingerprint = null,
        CancellationToken cancellation = default, string? expectedId = null)
    {
        try
        {
            var game = _templates.Install(source, expectedFingerprint, cancellation, expectedId);
            _firstWarning = null;
            lock (_listGate) _displayList = null;
            return (game, null);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return (null, "설치를 취소했습니다."); }
        catch (Exception e) when (CastingError(e)) { return (null, "템플릿 설치 실패 · " + e.Message); }
    }

    // 도구 모음의 주기적인 표시와 관리창이 목록을 공유한다. 실행과 복사는 별도로 전체 파일을 검사한다.
    public IReadOnlyList<TemplateEntry> TemplateList(bool refresh = true)
    {
        lock (_listGate)
        {
            if (!refresh && _displayList is { } last && Environment.TickCount64 - last.At < 3000)
                return last.Entries;
            var entries = ReadTemplateList();
            _displayList = (Environment.TickCount64, entries);
            return entries;
        }
    }

    private IReadOnlyList<TemplateEntry> ReadTemplateList()
    {
        var entries = new List<TemplateEntry>();
        try
        {
            if (!Directory.Exists(_templates.Root)) return entries;
            foreach (string folder in Directory.EnumerateDirectories(_templates.Root).Order(StringComparer.Ordinal))
            {
                string id = Path.GetFileName(folder);
                if (!TemplateBinding.ValidId(id)) continue;
                ContentUnit.RejectLink(folder);
                foreach (string path in Directory.EnumerateDirectories(folder).Order(StringComparer.Ordinal))
                {
                    string version = Path.GetFileName(path);
                    if (!ToolVersion.TryParse(version, out _)) continue;
                    try { entries.Add(new(id, version, _templates.Read(id, version, null, false), null)); }
                    catch (Exception e) when (CastingError(e)) { entries.Add(new(id, version, null, e.Message)); }
                }
            }
        }
        catch (Exception e) when (CastingError(e)) { entries.Add(new("", "", null, e.Message)); }
        return entries;
    }

    public string? RemoveTemplate(string id, string version)
    {
        try
        {
            string folder = _templates.Folder(id, version);
            if (_player.Uses(folder) || _samplePlayer.Uses(folder) || _state.Projects.Any(root => PlayerLink.IsRunning(root) &&
                ReadEditableProject(root).Project is { } p && SelectedPlayer(p).Binding is { } b &&
                b.TemplateId == id && b.Version == version))
                return "이 판을 사용 중인 게임을 먼저 닫으세요.";
            _templates.Remove(id, version);
            _firstWarning = null;
            lock (_listGate) _displayList = null;
            return null;
        }
        catch (Exception e) when (CastingError(e)) { return "제거 실패 · " + e.Message; }
    }

    private bool IsInstalledTemplate(string path) => Path.GetFullPath(path).StartsWith(
        Path.Combine(_paths.Root, "templates") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    public ProjectRead CreateTemplateProject(InstalledTemplate selected, string parent, string name, bool fromSample = false)
        => CreateTemplateCopy(selected, parent, name, fromSample, false);

    private ProjectRead CreateTemplateCopy(InstalledTemplate selected, string parent, string name, bool fromSample, bool temporary)
    {
        try
        {
            var m = selected.Manifest;
            var package = _templates.Read(m.TemplateId, m.Version, selected.Fingerprint, true);
            string source = ContentUnit.Resolve(_templates.Folder(m.TemplateId, m.Version), fromSample ? SampleFolderName : "Starter");
            var original = KedProject.Read(source);
            return original.Project == null ? original : CopyProject(original.Project, parent, name, package, temporary);
        }
        catch (Exception e) when (CastingError(e))
        {
            lock (_listGate) _displayList = null;
            return new(null, e.Message);
        }
    }

    public string? ChangeTemplateVersion(ProjectView project, PlayerSelection previous, InstalledTemplate selected)
    {
        try
        {
            EnsureProject(project.Folder);
            var selection = SelectedPlayer(project);
            if (selection.Binding is not { } old || selection.Revision != previous.Revision || old != previous.Binding)
                return "작품의 선택을 다시 확인하세요. 구형 작품은 변환하지 않습니다.";
            if (old.Version == selected.Manifest.Version && old.TemplateId == selected.Manifest.TemplateId &&
                old.Fingerprint != selected.Fingerprint) return "고정한 판과 다른 지문입니다. 원래 설치본을 복구하세요.";
            if (old.TemplateId != selected.Manifest.TemplateId) return "게임 규칙이 다릅니다. 별도 작품을 만드세요.";
            if (WorkspaceInUse(project.Folder)) return "게임과 편집기를 먼저 닫으세요.";
            var next = old with { Version = selected.Manifest.Version, Fingerprint = selected.Fingerprint };
            var package = _templates.Read(next.TemplateId, next.Version, next.Fingerprint, true);
            var current = KedProject.Read(project.Folder).Project;
            if (current == null) return "작품을 다시 여세요.";
            package.Check(current, next);
            using var batch = new CastingBatch(project.Folder);
            string file = Path.Combine(batch.Root, SelectionFile);
            File.WriteAllBytes(file, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(next, PlayerTemplate.Json));
            batch.Add(file, ContentUnit.Resolve(project.Folder, SelectionFile), selection.Revision);
            if (WorkspaceInUse(project.Folder)) return "게임과 편집기를 먼저 닫으세요.";
            batch.Commit();
            return null;
        }
        catch (Exception e) when (CastingError(e)) { return e.Message; }
    }

    // 견본 체험은 최근 작품과 작업 사본을 변경하지 않는다.
    private readonly PlayerLink _samplePlayer;
    private string? _sampleFolder;
    private InstalledTemplate? _sample;
    private int _startingSample;

    private InstalledTemplate? ActiveSample => Volatile.Read(ref _startingSample) == 0 &&
        _sampleFolder is { } folder && _samplePlayer.Alive(folder) ? _sample : null;

    public string ShowSample() => ActiveSample != null && _samplePlayer.ShowGame(_sampleFolder!)
        ? "견본 창으로 이동했습니다." : "견본 창을 확인하세요.";

    // 임시 견본은 현재 작품의 위치·편집 채널과 섞이지 않는다.
    public string? TemplateSampleStatus()
    {
        if (ActiveSample == null || _sampleFolder is not { } folder) return null;
        if (!PlayerLink.IsRunning(folder)) return "견본 실행 요청 중";
        if (_samplePlayer.Channel is not { } channel || channel.Folder != folder)
            return "견본 실행 중 · 표시 응답 없음";
        var state = channel.Read();
        return state switch
        {
            { Connected: false } => "견본 실행 중 · 표시 응답 없음",
            { Report.Mode: "home" } => "견본 홈 표시 확인",
            { Report.Mode: "error" } => "견본 실행 거절 · 게임 창을 확인하세요.",
            { Report.Mode: "play" } => "견본 플레이 중",
            _ => "견본 실행 중 · 화면 표시 응답 대기 중"
        };
    }

    public PlayResult PlayTemplateSample(InstalledTemplate selected)
    {
        if (Interlocked.Exchange(ref _startingSample, 1) != 0)
            return new(PlayOutcome.Failed, "견본을 준비하고 있습니다.");
        try
        {
            if (_sampleFolder != null && _samplePlayer.Busy(_sampleFolder))
                return new(PlayOutcome.Failed, "먼저 실행 중인 견본 창을 닫으세요.");
            ContentUnit.RejectLink(_paths.SamplesDirectory);
            Directory.CreateDirectory(_paths.SamplesDirectory);
            var copy = CreateTemplateCopy(selected, _paths.SamplesDirectory, "play-" + Guid.NewGuid().ToString("N"), true, true);
            if (copy.Project is not { } project) return new(PlayOutcome.Failed, copy.Problem!);
            _sampleFolder = project.Folder;
            _sample = selected;
            var target = TargetOf(project, true);
            var result = target.Status.Problem is { } problem ? Blocked(target, problem) :
                _samplePlayer.Title(project.Folder, target.Executable!, Track(project, target, selected.Manifest.Story, null));
            _ = CleanSample(project.Folder, _samplePlayer.Owned(project.Folder));
            return result;
        }
        catch (Exception e) when (CastingError(e)) { return new(PlayOutcome.Failed, e.Message); }
        finally { Volatile.Write(ref _startingSample, 0); }
    }

    private static async Task CleanSample(string folder, IStartedProcess? process)
    {
        while (process is { HasExited: false }) await Task.Delay(500).ConfigureAwait(false);
        try
        {
            ContentUnit.RejectLink(folder);
            if (!PlayerLink.IsRunning(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception e) when (ContentError(e)) { /* 남아 있는 체험 사본을 다시 사용하지 않는다. */ }
    }
}
