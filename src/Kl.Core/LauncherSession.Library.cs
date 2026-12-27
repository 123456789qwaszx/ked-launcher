namespace Kl.Core;

public sealed record LibraryResult(LibraryItem? Item, string? Problem);
public sealed record LibraryList<T>(IReadOnlyList<T> Items, IReadOnlyList<string> Problems);

public sealed partial class LauncherSession
{
    private static bool ContentError(Exception e) => e is IOException or InvalidDataException or UnauthorizedAccessException
        or ArgumentException or NotSupportedException or System.Text.Json.JsonException;

    public string? ShowLibrary()
    {
        try
        {
            ContentUnit.RejectLink(_paths.LibraryDirectory);
            return ShowFolder(Directory.CreateDirectory(_paths.LibraryDirectory).FullName);
        }
        catch (Exception e) when (ContentError(e)) { return e.Message; }
    }

    public LibraryList<ContentUnit> ProjectContents(string project)
    {
        List<ContentUnit> items = [];
        try
        {
            var read = KedProject.Read(project);
            if (read.Project is not { } view)
                return new([], [read.Problem!]);
            items.AddRange(ContentUnit.Discover(view));
            return new(items, []);
        }
        catch (Exception e) when (ContentError(e)) { return new(items, [e.Message]); }
    }

    public LibraryList<LibraryItem> LibraryContents() => LibraryContents(null);

    private LibraryList<LibraryItem> LibraryContents(Dictionary<string, Dictionary<string, string>>? contents)
    {
        List<LibraryItem> items = [];
        List<string> problems = [];
        try
        {
            ContentUnit.RejectLink(_paths.LibraryDirectory);
            if (!Directory.Exists(_paths.LibraryDirectory)) return new([], []);
            foreach (string file in Directory.EnumerateFiles(_paths.LibraryDirectory, "*.kedpack"))
            {
                try
                {
                    ContentUnit.RejectLink(file);
                    using var input = File.OpenRead(file);
                    Dictionary<string, string>? paths = contents == null ? null : [];
                    var item = ContentPackage.Read(input, verify: false, paths: paths);
                    if (Path.GetFileName(file) != item.FileName)
                        throw new InvalidDataException("파일 이름이 바뀌었습니다. 패키지 열기로 다시 등록하세요.");
                    contents?.Add(item.Id, paths!);
                    items.Add(item);
                }
                catch (Exception e) when (ContentError(e))
                {
                    problems.Add($"{Path.GetFileName(file)} · {e.Message}");
                }
            }
        }
        catch (Exception e) when (ContentError(e)) { problems.Add(e.Message); }
        return new([.. items.OrderBy(i => i.Unit.Kind).ThenBy(i => i.FileName)], problems);
    }

    public LibraryResult StoreContent(string project, ContentUnit unit) => SaveStoryTitle(Register(output =>
    {
        EnsureProject(project);
        ContentPackage.Pack(project, unit, output);
    }, sourceProject: project), unit.IsStory ? KedProject.Read(project).Project?.Name : null);

    public LibraryResult ImportPackage(string path, StudioPart? expected = null) => Register(output =>
    {
        ContentUnit.RejectLink(path);
        using var input = File.OpenRead(path);
        if (input.Length > ContentPackage.MaxArchive) throw new InvalidDataException("패키지가 너무 큽니다.");
        input.CopyTo(output);
    }, importPath: path, expected: expected);

    // 사용자가 직접 고른 옛 패키지 곁의 출처만 읽는다. 원본 디렉터리는 검색하거나 수정하지 않는다.
    private static MarketOffer? ImportedCredit(string path, LibraryItem item)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        string name = Path.GetFileName(path);
        ContentUnit.RejectLink(folder);
        if (name.Equals("content.kedpack", StringComparison.OrdinalIgnoreCase))
        {
            string listing = ContentUnit.Resolve(folder, "listing.json");
            string id = Path.GetFileName(folder);
            if (id.Length == 64 && id.All(char.IsAsciiHexDigit))
            {
                if (id != item.Id) throw new InvalidDataException("이전 패키지의 폴더와 내용이 일치하지 않습니다.");
                return new(item, ReadCredit(listing, item.Id));
            }
            if (Path.Exists(listing)) return new(item, ReadCredit(listing, item.Id));
        }
        string receipt = ContentUnit.Resolve(folder, item.Id + ".source.json");
        return Path.Exists(receipt) ? new(item, ReadCredit(receipt, item.Id)) : null;
    }

    private LibraryResult Register(Action<Stream> write, MarketOffer? offer = null, Listing? listing = null, string? importPath = null,
        string? sourceProject = null, StudioPart? expected = null)
    {
        string folder = _paths.LibraryDirectory;
        string temp = Path.Combine(folder, $".{Guid.NewGuid():N}.part");
        try
        {
            if (listing != null) ValidateListing(listing);
            ContentUnit.RejectLink(folder);
            Directory.CreateDirectory(folder);
            var output = File.Open(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            try
            {
                LibraryItem item;
                using (output)
                {
                    write(output);
                    output.Position = 0;
                    item = ContentPackage.Read(output, verify: true, expected: offer?.Item ?? expected?.Item);
                }
                string target = Path.Combine(folder, item.FileName);
                if (listing != null)
                {
                    // 이미 보관한 파일은 출처와 내용을 다시 검사한 뒤 그대로 사용한다.
                    if (Path.Exists(target)) return ListLocally(item, listing);
                    if (File.Exists(Receipt(item.Id))) return new(null, "이전에 마켓에서 받은 콘텐츠는 다시 등록할 수 없습니다.");
                    File.Move(temp, target);
                    var result = ListLocally(item, listing);
                    return result.Problem == null ? result : new(item, $"보관함에 저장했지만 마켓 등록에 실패했습니다. {result.Problem}");
                }
                if (Path.Exists(target)) return new(null, "같은 내용의 패키지가 이미 보관함에 있습니다.");
                if (importPath != null) offer = ImportedCredit(importPath, item);
                if (expected != null && expected.Source != offer?.Info)
                    throw new InvalidDataException("출처가 바뀌었습니다. 패키지를 다시 선택하세요.");
                if (sourceProject != null && SourceFor(sourceProject, item.Unit) is { } info) offer = new(item, info);
                if (offer == null) File.Move(temp, target);
                else SaveCollected(temp, target, offer);
                return new(item, null);
            }
            finally
            {
                File.Delete(temp);
            }
        }
        catch (Exception e) when (ContentError(e)) { return new(null, e.Message); }
    }

    private static void EnsureProject(string project)
    {
        ContentUnit.RejectLink(project);
        if (KedProject.Read(project).Problem is { } problem) throw new InvalidDataException(problem);
    }

    private const string ExistingContent = "같은 이름의 항목이 있어 기존 파일을 보호했습니다.";

    private static string Destination(string project, ContentUnit unit, out bool exists, Ked.AssetKeys.AssetIndex? index = null)
    {
        unit.Validate();
        string target = ContentUnit.Resolve(project, unit.Target);
        exists = Path.Exists(target) || unit.IsStory && Path.Exists(ContentUnit.Resolve(project, KedProject.ScriptFolder));
        if (!exists && !unit.IsFolder && ProjectAssets.Kind(unit.Target) != null)
            exists = (index ?? ProjectAssets.Index(ProjectAssets.Scan(project))).Resolve(ProjectAssets.Key(unit.Target)) != null;
        return target;
    }

    public static (string? Problem, bool Exists) ContentConflict(string project, ContentUnit unit)
    {
        try
        {
            Destination(project, unit, out bool exists);
            return (exists ? ExistingContent : null, exists);
        }
        catch (Exception e) when (ContentError(e)) { return (e.Message, false); }
    }

    private static Listing? SourceFor(string project, ContentUnit unit) =>
        ReadSources(project, out _).FirstOrDefault(s => s.Target.Equals(unit.Target, StringComparison.OrdinalIgnoreCase))?.Source;

    public static (StudioPart? Part, string? Problem) InspectPackage(string path)
    {
        try
        {
            ContentUnit.RejectLink(path);
            using var input = File.OpenRead(path);
            var item = ContentPackage.Read(input, verify: false);
            return (new(item, ImportedCredit(path, item)?.Info), null);
        }
        catch (Exception e) when (ContentError(e)) { return (null, e.Message); }
    }

    // 보관함을 거치지 않는 사본도 같은 패키지 검증과 출처 기록을 거친다.
    public LibraryResult CopyProjectContent(string source, string project, ContentUnit unit) =>
        CopyToProject(project, unit, (batch, stage) =>
        {
            EnsureProject(source);
            if (ReadEditableProject(source).Problem is { } error) throw new InvalidDataException(error);
            return PackCopy(batch, stage, output => ContentPackage.Pack(source, unit, output), SourceFor(source, unit));
        });

    public LibraryResult CopyFileContent(ContentImport file, string project)
    {
        if (file.Problem() is { } error) return new(null, error);
        return CopyToProject(project, file.Unit(), (batch, stage) => PackCopy(batch, stage, file.Pack, null));
    }

    private static StudioPart PackCopy(CastingBatch batch, string stage, Action<Stream> pack, Listing? credit)
    {
        using var stream = File.Create(Path.Combine(batch.Root, "transfer.kedpack"));
        pack(stream);
        stream.Position = 0;
        return new(ContentPackage.Read(stream, verify: true, stage), credit);
    }

    public LibraryResult CopyPackage(string path, string project, StudioPart expected) =>
        CopyToProject(project, expected.Item.Unit, (_, stage) =>
        {
            ContentUnit.RejectLink(path);
            using var input = File.OpenRead(path);
            var item = ContentPackage.Read(input, verify: true, stage, expected.Item);
            if (expected.Source != ImportedCredit(path, item)?.Info)
                throw new InvalidDataException("출처가 바뀌었습니다. 패키지를 다시 선택하세요.");
            return expected;
        });

    private LibraryResult CopyToProject(string project, ContentUnit unit, Func<CastingBatch, string, StudioPart> copy)
    {
        try
        {
            EnsureProject(project);
            if (ReadEditableProject(project).Problem is { } error) throw new InvalidDataException(error);
            string target = Destination(project, unit, out bool exists);
            if (exists) return new(null, ExistingContent);
            using var batch = new CastingBatch(project);
            string stage = Path.Combine(batch.Root, "content");
            var part = copy(batch, stage);
            if (part.Item.Unit != unit) throw new InvalidDataException("자료 경로가 바뀌었습니다.");
            Destination(project, unit, out exists);
            if (exists) return new(null, ExistingContent);
            batch.Add(stage, target);
            TrackImports(project, batch, new Dictionary<string, LibraryItem> { [unit.Target] = part.Item }, part);
            batch.Commit();
            return new(part.Item, null);
        }
        catch (Exception e) when (ContentError(e)) { return new(null, e.Message); }
    }

    // 창고에서 직접 꺼낼 때도 재료와 출처 정보를 함께 확정한다.
    public LibraryResult ApplyContent(string project, LibraryItem item)
    {
        try
        {
            EnsureProject(project);
            using var batch = new CastingBatch(project);
            StageContent(project, item, batch);
            TrackImports(project, batch, new Dictionary<string, LibraryItem> { { item.Unit.Target, item } });
            batch.Commit();
            return new(item, null);
        }
        catch (Exception e) when (ContentError(e)) { return new(null, e.Message); }
    }

    private void StageContent(string project, LibraryItem item, CastingBatch batch)
    {
        string target = Destination(project, item.Unit, out bool exists);
        if (exists) throw new InvalidDataException(ExistingContent);
        ContentUnit.RejectLink(_paths.LibraryDirectory);
        using var input = File.OpenRead(ContentUnit.Resolve(_paths.LibraryDirectory, item.FileName));
        string stage = Path.Combine(batch.Root, Guid.NewGuid().ToString("N"));
        ContentPackage.Read(input, verify: true, stage, item);
        Destination(project, item.Unit, out exists);
        if (exists) throw new InvalidDataException(ExistingContent);
        batch.Add(stage, target);
    }
}
