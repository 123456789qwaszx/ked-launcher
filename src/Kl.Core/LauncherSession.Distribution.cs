using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kl.Core;

public sealed record DistributionCheck(DistributionReview? Review, string? Problem, string[] Missing);

public sealed record DistributionReview(string Project, string Story, bool AllAssets, string Title, string Player,
    int Episodes, int Lines, long Bytes, string[] Content, string[] Runtime, string Credits, string[] Warnings, string Revision);

public sealed partial class LauncherSession
{
    // 배포된 0.6.0은 시작 프로그램의 등록 생략 요청을 읽지 않는다.
    // 같은 버전의 수정 빌드와 구분하기 위해 확인된 관리 어셈블리만 식별한다.
    internal static bool ChangesPlayerRegistration(string name, string digest) =>
        name.StartsWith("Player/", StringComparison.Ordinal) &&
        name.EndsWith("_Data/Managed/Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase) &&
        digest.Equals("dbccfa3faae05fe53fe7feb6381f8fb58e00e424707dba0624b6cfd97c404053", StringComparison.OrdinalIgnoreCase);

    private sealed record ExportFile(string Source, string Name, string Hash, long Size);
    private sealed record ExportPlan(DistributionReview Review, string ProjectVersion, string Run, ExportFile[] Files,
        TemplateBinding? Binding);

    public (DistributionReview? Review, string? Problem) ReviewDistribution(string project, string story, bool allAssets = false)
    {
        var check = CheckDistribution(project, story, allAssets);
        return (check.Review, check.Problem);
    }

    public DistributionCheck CheckDistribution(string project, string story, bool allAssets)
    {
        try { return new(PrepareDistribution(project, story, allAssets).Review, null, []); }
        catch (InvalidDataException e) when (e.Data["MissingAssets"] is string[] keys)
        { return new(null, e.Message, keys); }
        catch (Exception e) when (CastingError(e)) { return new(null, e.Message, []); }
    }

    private ExportPlan PrepareDistribution(string project, string story, bool allAssets, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (Remote is { Saving: true } remote && remote.Root == project)
            throw new InvalidDataException("저장·합성을 마친 뒤 내보내세요.");
        EnsureProject(project);
        var view = KedProject.Read(project).Project ?? throw new InvalidDataException("작품을 다시 여세요.");
        if (!view.Stories.Any(s => s.Name == story && s.HasGame))
            throw new InvalidDataException("선택한 이야기의 재생 데이터가 없습니다.");
        StorySync.CheckCurrent(project, story);
        string source = SourceVersion(project, story);
        var data = new DistributionStory(project, story) { ForDistribution = true };
        data.Inspect(allAssets);
        var sources = ReadSources(project, out _);
        if (view.Stories.Single(s => s.Name == story).Manuscript != null)
        {
            var (plan, issue) = LoadCasting(project, story);
            if (issue != null) data.Warnings.Add("원고 확인 필요 · " + issue);
            if (plan?.DraftProblem is { } problem) throw new InvalidDataException(problem);
            if (plan is { State: DraftState.Pending } || plan?.NeedsReview == true)
                throw new InvalidDataException("배정이 아직 반영되지 않았습니다. 프로젝트 편집 화면에서 배정을 확인하세요.");
            if (plan is { State: DraftState.Changed or DraftState.Unknown })
                data.Warnings.Add("초안과 다른 연출이 있습니다. 현재 재생본을 확인하세요.");
        }

        var target = TargetOf(view, true);
        if (target.Status.Problem != null) throw new InvalidDataException(target.Status.Problem);
        var player = target.Status.Template;
        var package = target.Status.Package;
        if (player == null && package == null)
            throw new InvalidDataException("도구 관리에서 Player를 설치하거나 프로젝트 편집 화면에서 외부 Player를 선택하세요.");
        if (package != null)
        {
            if (target.Binding?.Story != story)
                throw new InvalidDataException("템플릿의 배포 대상 이야기를 선택하세요.");
            if (TemplateContent.Extra(project, package, data) is { } digest &&
                Feedback(target.Binding, digest) is { State: "rejected" } rejection)
                throw new InvalidDataException($"Player가 이 게임 구성을 거절했습니다 · {rejection.Property} · {rejection.Reason}");
        }
        var executable = target.Executable!;
        if (player != null && DistributionCommands.Check(player, data.Commands) is { } warning) data.Warnings.Add(warning);
        string playerFolder = Path.GetDirectoryName(executable)!;
        string run = Path.GetFileName(executable);
        string[] runtime = package == null ? RuntimeFiles(playerFolder, run, player!, data.Warnings) :
            [.. package.Manifest.Files.Where(f => f.Path.StartsWith("Player/", StringComparison.Ordinal)).Select(f => f.Path[7..])];
        string label = package?.Label ?? player!.Label;
        string credits = DistributionCredits(view, story, label, player, data, sources);
        var files = new List<ExportFile>();
        void Include(string root, string relative, string name)
        {
            var file = ContentUnit.Resolve(root, relative);
            if (!File.Exists(file)) throw new InvalidDataException($"배포에 필요한 파일이 없습니다 · {relative}");
            using var input = File.OpenRead(file);
            if (input.Length == 0 && (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Content/", StringComparison.Ordinal)))
                throw new InvalidDataException($"빈 파일입니다 · {relative}");
            cancellation.ThrowIfCancellationRequested();
            string hash = ContentPackage.Copy(input, Stream.Null, input.Length, cancellation);
            files.Add(new(file, name, hash, input.Length));
        }
        Include(_paths.Root, "export/KedStart.exe", "start.exe");
        foreach (string relative in runtime) Include(playerFolder, relative, "Player/" + relative);
        if (package != null)
        {
            Include(Path.GetDirectoryName(playerFolder)!, "Notices.txt", "Notices.txt");
            var digests = package.Manifest.Files.ToDictionary(f => f.Path, f => f.Sha256);
            if (files.Any(f => f.Name != "start.exe" && digests[f.Name] != f.Hash))
                throw new InvalidDataException("검사하는 동안 템플릿 파일이 바뀌었습니다.");
        }
        foreach (string relative in data.Files) Include(project, relative, "Content/" + relative);
        if (files.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != files.Count)
            throw new InvalidDataException("Windows에서 이름이 겹치는 파일이 있습니다.");
        if (player?.ExeSha256 != null && files.Single(f => f.Name == "Player/" + run).Hash != player.ExeSha256)
            throw new InvalidDataException("Player가 바뀌었습니다.");
        if (files.Any(f => ChangesPlayerRegistration(f.Name, f.Hash)))
            data.Warnings.Add("Player 0.6.0 · 수신자 PC의 공용 Player 경로가 바뀔 수 있습니다. 배포 전 등록 생략을 지원하는 빌드로 교체하세요.");
        string revision = CastingFile.Hash(JsonSerializer.SerializeToUtf8Bytes(new
        {
            view.Name,
            view.Player,
            story,
            player,
            target.Revision,
            source,
            allAssets,
            files,
            credits,
            data.Warnings
        }));
        var review = new DistributionReview(project, story, allAssets, view.Name, label,
            data.Episodes, data.Lines, files.Sum(f => f.Size), [.. data.Files], runtime, credits, [.. data.Warnings], revision);
        return new(review, package?.Manifest.ProjectVersion ?? player!.ProjectVersion, run, [.. files], target.Binding);
    }

    private static string[] RuntimeFiles(string folder, string run, PlayerTemplate player, SortedSet<string> warnings, bool requiredOnly = false)
    {
        ContentUnit.CheckPath(run);
        ContentUnit.RejectLink(folder);
        if (!run.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Windows 실행 파일이 필요합니다.");
        string data = Path.GetFileNameWithoutExtension(run) + "_Data";
        var files = new SortedSet<string>(StringComparer.Ordinal) { run };
        bool standard = player.Id == PlayerTemplate.BuiltIn;
        if (standard || Directory.Exists(ContentUnit.Resolve(folder, data)))
        {
            files.Add("UnityPlayer.dll");
            files.Add(data + "/globalgamemanagers");
            foreach (string name in new[] { "UnityCrashHandler64.exe", "GameAssembly.dll", "baselib.dll", "WinPixEventRuntime.dll" })
                if (File.Exists(ContentUnit.Resolve(folder, name))) files.Add(name);
            if (!requiredOnly)
            {
                foreach (string directory in new[] { data, "MonoBleedingEdge", "D3D12" })
                    foreach (var path in DistributionStory.Walk(folder, directory))
                        if (!path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) &&
                            !path.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) files.Add(path);
            }
            if (!files.Contains("GameAssembly.dll"))
            {
                files.Add("MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll");
                files.Add(data + "/Managed/Assembly-CSharp.dll");
            }
        }
        if (!standard)
        {
            string manifest = ContentUnit.Resolve(folder, "ked-runtime-files.json");
            if (File.Exists(manifest))
            {
                using var input = File.OpenRead(manifest);
                if (input.Length > 1024 * 1024 || JsonSerializer.Deserialize<string[]>(input) is not { } extra)
                    throw new InvalidDataException("ked-runtime-files.json 파일 목록을 확인하세요.");
                foreach (string file in extra)
                {
                    ContentUnit.CheckPath(file);
                    files.Add(file);
                }
            }
            warnings.Add("외부 Player의 부속 파일과 저장 방식을 확인하세요. Unity 이외의 추가 파일은 ked-runtime-files.json에 지정합니다.");
        }
        return [.. files];
    }

    private static string DistributionCredits(ProjectView project, string story, string label, PlayerTemplate? player,
        DistributionStory data, ProjectSource[] sources)
    {
        var targets = new SortedSet<string>(StringComparer.Ordinal) { "stories/" + story };
        if (player != null) targets.Add(player.Unit.Target);
        foreach (string file in data.Files)
        {
            if (file.StartsWith("assets/portraits/", StringComparison.Ordinal)) targets.Add(string.Join('/', file.Split('/').Take(3)));
            else if (file.StartsWith("game/ui/", StringComparison.Ordinal) || file.StartsWith("game/theme/", StringComparison.Ordinal))
                targets.Add(file);
            else if (file.StartsWith("assets/", StringComparison.Ordinal) || file.EndsWith("motions.json", StringComparison.Ordinal)
                || file == "game/emojis.json") targets.Add(file);
        }
        StringBuilder text = new();
        text.AppendLine(project.Name).AppendLine($"이야기 · {story}").AppendLine($"Player · {label}");
        if (player == null) text.AppendLine("게임 이용 조건 · Notices.txt");
        foreach (var target in targets)
        {
            var credit = sources.FirstOrDefault(c => c.Target == target);
            text.AppendLine().AppendLine(target);
            if (credit?.Source is { } listing)
                text.AppendLine($"{listing.Title} · {listing.Creator}").AppendLine(listing.Terms);
            else
            {
                text.AppendLine("창작자와 이용 조건 미기록");
                data.Warnings.Add($"이용 조건 직접 확인 · {target}");
            }
        }
        return text.ToString();
    }

    public (string? File, string? Problem) ExportDistribution(DistributionReview reviewed, string parent, string title,
        CancellationToken cancellation = default, IProgress<int>? progress = null)
    {
        string? pending = null;
        bool created = false;
        try
        {
            ContentUnit.CheckPath(title);
            if (title.Length > 80 || title.Contains('/')) throw new InvalidDataException("작품 이름은 1~80자로 입력하세요.");
            parent = Path.GetFullPath(parent);
            ContentUnit.RejectLink(parent);
            if (IsInstalledTemplate(parent) || !Directory.Exists(parent) || KedProject.Find(parent) != null)
                throw new InvalidDataException("프로젝트 밖의 저장 위치를 선택하세요.");
            string destination = ContentUnit.Resolve(parent, title + ".zip");
            if (Path.Exists(destination)) throw new InvalidDataException("같은 이름의 ZIP이 이미 있습니다. 이름이나 저장 위치를 바꾸세요.");
            var plan = PrepareDistribution(reviewed.Project, reviewed.Story, reviewed.AllAssets, cancellation);
            if (plan.Review.Revision != reviewed.Revision) throw new InvalidDataException("검토 후 파일이 바뀌었습니다. 다시 검사하세요.");
            string edition = Guid.NewGuid().ToString("N");
            string content = $"Content/{edition}/";
            string gameName = title + ".exe";
            pending = Path.Combine(parent, $".ked-{edition}.part");
            using (var output = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, false, Encoding.UTF8))
            {
                created = true;
                int completed = 0;
                foreach (var file in plan.Files)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string name = file.Name == "start.exe" ? gameName :
                        file.Name.StartsWith("Content/", StringComparison.Ordinal) ? content + file.Name[8..] : file.Name;
                    ContentUnit.RejectLink(file.Source);
                    using var input = File.OpenRead(file.Source);
                    using var entry = zip.CreateEntry(name, CompressionLevel.Fastest).Open();
                    if (ContentPackage.Copy(input, entry, file.Size, cancellation) != file.Hash)
                        throw new InvalidDataException($"복사 중 파일이 바뀌었습니다 · {file.Name}");
                    progress?.Report(++completed);
                }
                void Add(string name, byte[] bytes)
                {
                    using var stream = zip.CreateEntry(name).Open();
                    stream.Write(bytes);
                }
                var start = new Dictionary<string, object>
                {
                    ["format"] = plan.Binding == null ? GameStart.Format : GameStart.HomeFormat,
                    ["edition"] = edition,
                    ["player"] = plan.Run,
                    ["story"] = reviewed.Story,
                    ["sha256"] = plan.Files.Single(f => f.Name == "Player/" + plan.Run).Hash
                };
                if (plan.Binding != null) start["binding"] = plan.Binding;
                Add(GameStart.FileName, JsonSerializer.SerializeToUtf8Bytes(start, PlayerTemplate.Json));
                Add(content + KedProject.FileName, JsonSerializer.SerializeToUtf8Bytes(new
                {
                    format = "ked-project/1",
                    name = title,
                    player = plan.ProjectVersion
                }));
                string credits = title + plan.Review.Credits[plan.Review.Title.Length..];
                Add("Credits.txt", Encoding.UTF8.GetBytes(credits));
                string readme = $"{title}\r\n\r\n압축을 새 폴더에 모두 풀고 {gameName} 파일을 실행하세요.\r\n" +
                    "Player 폴더 안의 파일은 직접 실행하지 마세요. 쓰기 가능한 경로에 풀어 주세요.\r\n" +
                    "폴더를 옮기거나 새 배포본으로 교체하면 이전 저장 기록을 찾지 못할 수 있습니다.\r\n" +
                    "창작자와 이용 조건은 Credits.txt에서 확인하세요.\r\n";
                Add("README.txt", Encoding.UTF8.GetBytes(readme));
            }
            if (PrepareDistribution(reviewed.Project, reviewed.Story, reviewed.AllAssets, cancellation).Review.Revision != reviewed.Revision)
                throw new InvalidDataException("압축 중 작품이 바뀌었습니다. 다시 검사하세요.");
            cancellation.ThrowIfCancellationRequested();
            File.Move(pending, destination);
            return (destination, null);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        { return (null, "압축을 취소했습니다. 기존 ZIP은 그대로입니다."); }
        catch (Exception e) when (CastingError(e)) { return (null, e.Message); }
        finally
        {
            if (created && pending != null && File.Exists(pending))
            {
                try { File.Delete(pending); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
