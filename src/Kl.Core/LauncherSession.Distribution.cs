using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kl.Core;

public sealed record DistributionCheck(DistributionReview? Review, string? Problem, string[] Missing);

public sealed record DistributionReview(string Project, bool AllAssets, string Title, string Player,
    int Episodes, int Lines, long Bytes, string[] Content, string[] Runtime, string Credits, string[] Warnings, string Revision)
{
    public IReadOnlyList<string> RequiredConfirmations { get; init; } = [];
    private sealed class Approval(string revision)
    {
        private int used;
        public bool Consume(string current) => current == revision && Interlocked.Exchange(ref used,1) == 0;
    }
    private Approval? Confirmation { get; init; }
    public DistributionReview ConfirmTerms() => this with { Confirmation = new(Revision) };
    internal bool ConsumeApproval(string revision) => Confirmation?.Consume(revision) == true;
}

public sealed partial class LauncherSession
{
    // 배포된 0.6.0은 시작 프로그램의 등록 생략 요청을 읽지 않는다.
    // 같은 버전의 수정 빌드와 구분하기 위해 확인된 관리 어셈블리만 식별한다.
    internal static bool ChangesPlayerRegistration(string name, string digest) =>
        name.StartsWith("Player/", StringComparison.Ordinal) &&
        name.EndsWith("_Data/Managed/Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase) &&
        digest.Equals("dbccfa3faae05fe53fe7feb6381f8fb58e00e424707dba0624b6cfd97c404053", StringComparison.OrdinalIgnoreCase);

    private sealed record ExportFile(string Source, string Name, string Hash, long Size);
    private sealed record ExportPlan(DistributionReview Review, ProjectManifest Manifest, string Run, ExportFile[] Files);

    public (DistributionReview? Review, string? Problem) ReviewDistribution(string project, bool allAssets = false)
    {
        var check = CheckDistribution(project, allAssets);
        return (check.Review, check.Problem);
    }

    public DistributionCheck CheckDistribution(string project, bool allAssets)
    {
        try { return new(PrepareDistribution(project, allAssets).Review, null, []); }
        catch (InvalidDataException e) when (e.Data["MissingAssets"] is string[] keys)
        { return new(null, e.Message, keys); }
        catch (Exception e) when (CastingError(e)) { return new(null, e.Message, []); }
    }

    private ExportPlan PrepareDistribution(string project, bool allAssets, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        RequireStableProject(project);
        EnsureProject(project);
        var view = KedProject.Read(project).Project ?? throw new InvalidDataException("작품을 다시 여세요.");
        if (view.Story is not { HasGame: true })
            throw new InvalidDataException("프로젝트에 재생 데이터가 없습니다.");
        StorySync.CheckCurrent(project);
        string source = SourceVersion(project);
        var data = new DistributionStory(project) { ForDistribution = true };
        data.InspectIndexed(allAssets);
        var sources = ReadSources(project, out var ledger);
        if (view.Story.Manuscript != null)
        {
            var (plan, issue) = LoadCasting(project);
            if (issue != null) data.Warnings.Add("원고 확인 필요 · " + issue);
            if (plan?.DraftProblem is { } problem) throw new InvalidDataException(problem);
            if (plan is { State: DraftState.Pending } || plan?.NeedsReview == true)
                throw new InvalidDataException("배정이 아직 반영되지 않았습니다. 프로젝트 편집 화면에서 배정을 확인하세요.");
            if (plan is { State: DraftState.Changed or DraftState.Unknown })
                data.Warnings.Add("초안과 다른 연출이 있습니다. 현재 재생본을 확인하세요.");
        }

        var target = TargetOf(view, true);
        if (target.Status.Problem != null) throw new InvalidDataException(target.Status.Problem);
        if (target.Status.Package is not { } package || target.Binding != view.Manifest.Binding ||
            target.Executable is not { } executable)
            throw new InvalidDataException("프로젝트에 고정된 템플릿을 확인하세요.");
        if (TemplateContent.Extra(project, package, data) is { } digest &&
            Feedback(target.Binding, digest) is { State: "rejected" } rejection)
            throw new InvalidDataException($"Player가 이 게임 구성을 거절했습니다 · {rejection.Property} · {rejection.Reason}");
        string playerFolder = Path.GetDirectoryName(executable)!;
        string run = Path.GetFileName(executable);
        string[] runtime = [.. package.Manifest.Files.Where(f => f.Path.StartsWith("Player/", StringComparison.Ordinal)).Select(f => f.Path[7..])];
        string label = package.Label;
        List<string> confirmations = [];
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
        var digests = package.Manifest.Files.ToDictionary(f => f.Path, f => f.Sha256);
        if (files.Any(f => f.Name != "start.exe" && digests[f.Name] != f.Hash))
            throw new InvalidDataException("검사하는 동안 템플릿 파일이 바뀌었습니다.");
        foreach (string relative in data.Files) Include(project, relative, "Content/" + relative);
        if (files.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != files.Count)
            throw new InvalidDataException("Windows에서 이름이 겹치는 파일이 있습니다.");
        if (files.Any(f => ChangesPlayerRegistration(f.Name, f.Hash)))
            data.Warnings.Add("Player 0.6.0 · 수신자 PC의 공용 Player 경로가 바뀔 수 있습니다. 배포 전 등록 생략을 지원하는 빌드로 교체하세요.");
        string credits = DistributionCredits(view,label,data,sources,confirmations,files.ToDictionary(f => f.Name));
        if (LedgerStamp(project) != ledger || SourceVersion(project) != source) throw new InvalidDataException("출처 기록이 바뀌었습니다. 다시 검사하세요.");
        string revision = CastingFile.Hash(JsonSerializer.SerializeToUtf8Bytes(new
        {
            view.Manifest,
            target.Revision,
            source,
            allAssets, ledger, confirmations,
            files,
            credits,
            data.Warnings
        }));
        var review = new DistributionReview(project, allAssets, view.Name, label,
            data.Episodes, data.Lines, files.Sum(f => f.Size), [.. data.Files], runtime, credits, [.. data.Warnings], revision)
            { RequiredConfirmations = confirmations.AsReadOnly() };
        return new(review, view.Manifest, run, [.. files]);
    }

    private static string DistributionCredits(ProjectView project, string label, DistributionStory data,
        ProjectSource[] sources, List<string> confirmations, IReadOnlyDictionary<string,ExportFile> snapshot)
    {
        var groups = new SortedDictionary<string,List<string>>(StringComparer.Ordinal) { ["story"] = [] };
        foreach (var file in data.Files)
        {
            if (!file.StartsWith("assets/",StringComparison.Ordinal) &&
                !file.StartsWith("game/ui/",StringComparison.Ordinal) && !file.StartsWith("game/theme/",StringComparison.Ordinal)
                && !file.EndsWith("motions.json",StringComparison.Ordinal) && file != "game/emojis.json") continue;
            var target = file.StartsWith("assets/portraits/",StringComparison.Ordinal)
                ? string.Join('/',file.Split('/').Take(3)) : file;
            if (!groups.TryGetValue(target,out var paths)) groups[target] = paths = [];
            paths.Add(file);
        }
        StringBuilder text = new();
        text.AppendLine(project.Name).AppendLine($"Player · {label}");
        text.AppendLine("게임 이용 조건 · Player/Notices.txt");
        void Confirm(string path, string reason)
        {
            var warning = $"이용 조건 직접 확인 · {path} · {reason}";
            data.Warnings.Add(warning);
            confirmations.Add(warning);
        }

        foreach (var (target, included) in groups)
        {
            text.AppendLine().AppendLine(target);
            var credit = sources.FirstOrDefault(c => c.Target == target);
            if (credit?.Source is { } listing)
                text.AppendLine($"원본 기여 · {listing.Title} · {listing.Creator}").AppendLine($"원본 이용 조건 · {listing.Terms}");
            else text.AppendLine("창작자와 이용 조건 미기록");
            if (credit == null)
            {
                Confirm(target,"미기록");
                continue;
            }

            var comparison = CompareFiles(project.Folder,new(target),credit,snapshot);
            if (comparison.Problem != null) throw new InvalidDataException($"{target} · {comparison.Problem}");
            var rows = comparison.Files.ToDictionary(f => f.Path);
            var paths = target == "story" ? rows.Keys.Order(StringComparer.Ordinal) : included.Order(StringComparer.Ordinal);
            foreach (var path in paths)
            {
                if (!rows.TryGetValue(path,out var row) || row.Problem != null)
                    throw new InvalidDataException($"출처 파일을 확인할 수 없습니다 · {path} · {row?.Problem}");
                string status = row.State switch
                {
                    SourceState.Same => "원본 일치",
                    SourceState.Changed => "변경",
                    SourceState.Added => "추가",
                    SourceState.Missing => "원고에서 제외",
                    _ => "원본 비교 불가"
                };
                if (row.State == SourceState.Missing && (target != "story" || row.Declared))
                    throw new InvalidDataException($"필요한 출처 파일이 없습니다 · {path}");
                bool check = credit.Source == null || row.State != SourceState.Same;
                text.AppendLine($"{path} · {status}" + (check ? " · 현재 이용 조건 미확정" : ""));
                if (check) Confirm(path,credit.Source == null ? "미기록 · " + status : status);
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
            var plan = PrepareDistribution(reviewed.Project, reviewed.AllAssets, cancellation);
            if (plan.Review.Revision != reviewed.Revision) throw new InvalidDataException("검토 후 파일이 바뀌었습니다. 다시 검사하세요.");
            if (plan.Review.RequiredConfirmations.Count != 0 && !reviewed.ConsumeApproval(plan.Review.Revision))
                throw new InvalidDataException("이번 배포에 포함되는 자료의 이용 조건을 직접 확인하세요.");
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
                Add(GameStart.FileName, JsonSerializer.SerializeToUtf8Bytes(new
                {
                    format = GameStart.Format,
                    edition,
                    player = plan.Run,
                    sha256 = plan.Files.Single(f => f.Name == "Player/" + plan.Run).Hash
                }));
                Add(content + KedProject.FileName, JsonSerializer.SerializeToUtf8Bytes(new
                {
                    plan.Manifest.Format,
                    plan.Manifest.ProjectId,
                    Name = title,
                    plan.Manifest.Template,
                    Distribution = true
                }, ContractJson.Options));
                string credits = title + plan.Review.Credits[plan.Review.Title.Length..];
                Add("Credits.txt", Encoding.UTF8.GetBytes(credits));
                string readme = $"{title}\r\n\r\n압축을 새 폴더에 모두 풀고 {gameName} 파일을 실행하세요.\r\n" +
                    "Player 폴더 안의 파일은 직접 실행하지 마세요. 쓰기 가능한 짧은 경로에 풀어 주세요. 게임이 시작되지 않으면 드라이브 바로 아래의 폴더에서 다시 시도하세요.\r\n" +
                    "저장 기록은 게임 폴더와 별도로 사용자 계정에 보관됩니다.\r\n" +
                    "창작자와 이용 조건은 Credits.txt에서 확인하세요.\r\n";
                Add("README.txt", Encoding.UTF8.GetBytes(readme));
            }
            if (PrepareDistribution(reviewed.Project, reviewed.AllAssets, cancellation).Review.Revision != reviewed.Revision)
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
