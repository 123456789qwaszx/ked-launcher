namespace Kl.Core;

public sealed record LibraryResult(LibraryItem? Item, string? Problem)
{
    public bool Skipped { get; init; }
    public string[] Warnings { get; init; } = [];
    public string WarningText => Warnings.Length == 0 ? "" : " · " + string.Join(" · ",Warnings.Take(3)) +
        (Warnings.Length > 3 ? $" 외 {Warnings.Length-3}건" : "");
}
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
    }, sourceProject: project, unit: unit), unit.IsStory ? KedProject.Read(project).Project?.Name : null);

    public LibraryResult ImportPackage(string path, StudioPart? expected = null) => Register(output =>
    {
        ContentUnit.RejectLink(path);
        using var input = File.OpenRead(path);
        if (input.Length > ContentPackage.MaxArchive) throw new InvalidDataException("패키지가 너무 큽니다.");
        input.CopyTo(output);
    }, importPath: path, expected: expected);

    // 사용자가 직접 고른 옛 패키지 곁의 출처만 읽는다. 원본 디렉터리는 검색하거나 수정하지 않는다.
    private static Evidence ImportedCredit(string path, LibraryItem item)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        ContentUnit.RejectLink(folder);
        if (Path.GetFileName(path).Equals("content.kedpack", StringComparison.OrdinalIgnoreCase))
        {
            string listing = ContentUnit.Resolve(folder, "listing.json");
            string id = Path.GetFileName(folder);
            bool market = id.Length == 64 && id.All(char.IsAsciiHexDigit);
            if (market && ValidId(id) != item.Id) throw new InvalidDataException("이전 패키지의 폴더와 내용이 일치하지 않습니다.");
            if (market || Path.Exists(listing))
            {
                if (Path.Exists(ContentUnit.Resolve(folder,item.Id + ".source.json")))
                    throw new InvalidDataException("출처 영수증과 마켓 정보가 함께 있습니다.");
                var bytes = ReadRecord(listing);
                return new(null, ParseCredit(bytes,item.Id), CastingFile.Hash(bytes));
            }
        }
        return ReadReceipt(ContentUnit.Resolve(folder,item.Id + ".source.json"),item);
    }

    private LibraryResult Register(Action<Stream> write, MarketOffer? offer = null, Listing? listing = null, string? importPath = null,
        string? sourceProject = null, StudioPart? expected = null, ContentUnit? unit = null, ContentImport? loose = null,
        bool confirmed = false)
    {
        string folder = _paths.LibraryDirectory;
        string temp = Path.Combine(folder, $".{Guid.NewGuid():N}.part");
        try
        {
            if (listing != null)
            {
                ValidateListing(listing);
                if (!confirmed) throw new InvalidDataException("등록 권한과 이용 조건을 직접 확인하세요.");
            }
            Evidence Capture() => sourceProject != null ? ProjectEvidence(sourceProject,unit!.Target) :
                loose != null ? LooseEvidence(loose) : new(null,offer?.Info,null);
            var evidence = Capture();
            if (listing != null && evidence.Prior?.Source != null)
                throw new InvalidDataException("마켓에서 받은 자료는 다시 등록할 수 없습니다.");
            ContentUnit.RejectLink(folder);
            Directory.CreateDirectory(folder);
            try
            {
                ContentPackage.Verified verified;
                using (var output = File.Open(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    write(output);
                    output.Position = 0;
                    verified = ContentPackage.Verify(output, expected: offer?.Item ?? expected?.Item);
                }
                var item = verified.Item;
                string target = Path.Combine(folder, item.FileName);
                if (importPath != null) evidence = ImportedCredit(importPath,item);
                if (expected != null && expected != evidence.Part(item))
                    throw new InvalidDataException("출처가 바뀌었습니다. 패키지를 다시 선택하세요.");
                var credit = evidence.For(verified,item.Unit.Target);
                loose?.CheckReview(verified, evidence.Stamp);
                CheckOriginal(verified,sourceProject,loose);
                if (importPath != null)
                {
                    CheckPackage(importPath,item);
                    if (ImportedCredit(importPath,item).Stamp != evidence.Stamp)
                        throw new InvalidDataException("패키지 출처가 바뀌었습니다.");
                }
                else if (Capture().Stamp != evidence.Stamp) throw new InvalidDataException("작품 출처가 바뀌었습니다.");
                if (offer != null)
                {
                    var path = ContentUnit.Resolve(Market, item.Id + "/content.kedpack");
                    CheckPackage(path,item);
                    if (ImportedCredit(path,item).Listing != offer.Info) throw new InvalidDataException("마켓 정보가 바뀌었습니다.");
                }
                CheckPackage(temp,item);
                if (Path.Exists(target))
                {
                    var old = LibraryEvidence(item).For(verified,item.Unit.Target);
                    if (!ReceiptBytes(old).SequenceEqual(ReceiptBytes(credit)))
                        throw new InvalidDataException("같은 패키지 ID에 다른 출처가 있습니다. 기존 기록을 보존했습니다.");
                    if (listing != null) return ListLocally(item, listing, confirmed);
                    return new(null,"같은 내용의 패키지가 이미 보관함에 있습니다.") { Skipped = true };
                }
                if (Path.Exists(Receipt(item.Id))) throw new InvalidDataException("기존 출처 정보를 확인하세요.");
                if (evidence.Prior != null || evidence.Listing != null) SaveCollected(temp,target,credit);
                else File.Move(temp,target);
                if (listing != null)
                {
                    var result = ListLocally(item,listing,confirmed);
                    if (result.Problem != null) return new(item,$"보관함에 저장했지만 마켓 등록에 실패했습니다. {result.Problem}");
                }
                return new(item,null) { Warnings = HistoryWarnings(credit,verified.Manifest) };
            }
            finally { File.Delete(temp); }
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

    // 화면에 표시하는 동안만 재사용한다. 실제 복사 전에는 항상 새로 검사한다.
    public static Func<ContentUnit, (string? Problem, bool Exists)> ReviewDestinations(string project)
    {
        try
        {
            var index = ProjectAssets.Index(ProjectAssets.Scan(project));
            return unit => ContentConflict(project, unit, index);
        }
        catch (Exception e) when (ContentError(e)) { return _ => (e.Message, false); }
    }

    public static (string? Problem, bool Exists) ContentConflict(string project, ContentUnit unit)
        => ContentConflict(project, unit, null);

    private static (string? Problem, bool Exists) ContentConflict(string project, ContentUnit unit, Ked.AssetKeys.AssetIndex? index)
    {
        try
        {
            Destination(project, unit, out bool exists, index);
            return (exists ? ExistingContent : null, exists);
        }
        catch (Exception e) when (ContentError(e)) { return (e.Message, false); }
    }

    public static (StudioPart? Part, string? Problem) InspectPackage(string path)
    {
        try
        {
            ContentUnit.RejectLink(path);
            using var input = File.OpenRead(path);
            var item = ContentPackage.Read(input,verify:false);
            return (ImportedCredit(path,item).Part(item),null);
        }
        catch (Exception e) when (ContentError(e)) { return (null,e.Message); }
    }

    public LibraryResult CopyProjectContent(string source, string project, ContentUnit unit) =>
        CopyToProject(project,unit,(batch,stage) =>
        {
            EnsureProject(source);
            if (ReadEditableProject(source).Problem is { } error) throw new InvalidDataException(error);
            return PackCopy(batch,stage,unit,output => ContentPackage.Pack(source,unit,output),source,null);
        });

    public LibraryResult CopyFileContent(ContentImport file, string project) => CopyFile(file,project,null);

    public LibraryResult CopyReviewedFile(ContentImport file, ProjectView project) => CopyFile(file,project.Folder,project);

    private LibraryResult CopyFile(ContentImport file, string project, ProjectView? expected)
    {
        if (file.Problem() is { } error) return new(null,error);
        var unit = file.Unit();
        return CopyToProject(project,unit,(batch,stage) => PackCopy(batch,stage,unit,file.Pack,null,file),expected);
    }

    private static Incoming PackCopy(CastingBatch batch, string stage, ContentUnit unit, Action<Stream> pack,
        string? project, ContentImport? loose)
    {
        Evidence Capture() => project == null ? LooseEvidence(loose!) : ProjectEvidence(project,unit.Target);
        var evidence = Capture();
        using var stream = File.Create(Path.Combine(batch.Root,"transfer.kedpack"));
        pack(stream);
        stream.Position = 0;
        var verified = ContentPackage.Verify(stream,stage);
        loose?.CheckReview(verified, evidence.Stamp);
        return new(verified,evidence.For(verified,unit.Target),() =>
        {
            CheckStaged(stage,verified);
            CheckOriginal(verified,project,loose);
            if (Capture().Stamp != evidence.Stamp) throw new InvalidDataException("작품 출처가 바뀌었습니다.");
        });
    }

    public LibraryResult CopyPackage(string path, string project, StudioPart expected) =>
        CopyToProject(project,expected.Item.Unit,(_,stage) =>
        {
            ContentUnit.RejectLink(path);
            using var input = File.OpenRead(path);
            var verified = ContentPackage.Verify(input,stage,expected.Item);
            var evidence = ImportedCredit(path,verified.Item);
            if (expected != evidence.Part(verified.Item)) throw new InvalidDataException("출처가 바뀌었습니다. 패키지를 다시 선택하세요.");
            return new(verified,evidence.For(verified,verified.Item.Unit.Target),() =>
            {
                CheckStaged(stage,verified);
                CheckPackage(path,verified.Item);
                if (ImportedCredit(path,verified.Item).Stamp != evidence.Stamp)
                    throw new InvalidDataException("출처가 바뀌었습니다. 패키지를 다시 선택하세요.");
            });
        });

    private LibraryResult CopyToProject(string project, ContentUnit unit, Func<CastingBatch,string,Incoming> copy,
        ProjectView? expectedProject = null)
    {
        try
        {
            if (expectedProject != null) CheckDestination(expectedProject);
            EnsureProject(project);
            if (ReadEditableProject(project).Problem is { } error) throw new InvalidDataException(error);
            var before = LedgerStamp(project);
            string target = Destination(project,unit,out bool exists);
            if (exists) return new(null,ExistingContent) { Skipped = true };
            using var batch = new CastingBatch(project);
            string stage = Path.Combine(batch.Root,"content");
            var part = copy(batch,stage);
            if (part.Package.Item.Unit != unit) throw new InvalidDataException("자료 경로가 바뀌었습니다.");
            Destination(project,unit,out exists);
            if (exists) return new(null,ExistingContent) { Skipped = true };
            batch.Add(stage,target);
            TrackImports(project,batch,[part.Credit]);
            part.Check();
            if (LedgerStamp(project) != before) throw new InvalidDataException("대상 작품의 출처가 바뀌었습니다.");
            if (expectedProject != null) CheckDestination(expectedProject);
            batch.Commit();
            return new(part.Package.Item,null) { Warnings = part.Warnings };
        }
        catch (Exception e) when (ContentError(e)) { return new(null,e.Message); }
    }

    private void CheckDestination(ProjectView expected)
    {
        if (Saving || Project()?.Project is not { } current || current.Folder != expected.Folder ||
            current.Manifest != expected.Manifest)
            throw new InvalidDataException("작업 대상이나 저장 상태가 바뀌었습니다. 작품을 다시 확인하세요.");
    }

    public LibraryResult ApplyReviewedContent(ProjectView project, StudioPart selected) =>
        CopyToProject(project.Folder,selected.Item.Unit,(_,stage) =>
            FromLibrary(selected.Item,selected.Item.Unit.Target,stage,selected), project);

    public LibraryResult ApplyContent(string project, LibraryItem item) =>
        CopyToProject(project,item.Unit,(_,stage) => FromLibrary(item,item.Unit.Target,stage));

    private Incoming StageContent(string project, LibraryItem item, CastingBatch batch)
    {
        string target = Destination(project,item.Unit,out bool exists);
        if (exists) throw new InvalidDataException(ExistingContent);
        string stage = Path.Combine(batch.Root,Guid.NewGuid().ToString("N"));
        var part = FromLibrary(item,item.Unit.Target,stage);
        Destination(project,item.Unit,out exists);
        if (exists) throw new InvalidDataException(ExistingContent);
        batch.Add(stage,target);
        return part;
    }
}
