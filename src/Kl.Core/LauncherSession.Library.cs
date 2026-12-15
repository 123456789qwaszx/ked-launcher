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

    public LibraryResult StoreContent(string project, ContentUnit unit) => Register(output =>
    {
        EnsureProject(project);
        ContentPackage.Pack(project, unit, output);
    });

    public LibraryResult ImportPackage(string path) => Register(output =>
    {
        ContentUnit.RejectLink(path);
        using var input = File.OpenRead(path);
        if (input.Length > ContentPackage.MaxArchive) throw new InvalidDataException("패키지가 너무 큽니다.");
        input.CopyTo(output);
    });

    private LibraryResult Register(Action<Stream> write, MarketOffer? offer = null)
    {
        string folder = _paths.LibraryDirectory;
        string temp = Path.Combine(folder, $".{Guid.NewGuid():N}.part");
        try
        {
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
                    item = ContentPackage.Read(output, verify: true, expected: offer?.Item);
                }
                string target = Path.Combine(folder, item.FileName);
                if (Path.Exists(target)) return new(null, "같은 내용의 패키지가 이미 창고에 있습니다.");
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

    private static string Destination(string project, ContentUnit unit, out bool exists)
    {
        unit.Validate();
        string target = ContentUnit.Resolve(project, unit.Target);
        exists = Path.Exists(target) || unit.IsStory && Path.Exists(ContentUnit.Resolve(project, $"game/story/{unit.Name}"));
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

    // 같은 볼륨의 임시 자리에 전부 검증한 뒤 한 번만 옮긴다. 기존 폴더와 섞지 않는다.
    public LibraryResult ApplyContent(string project, LibraryItem item)
    {
        try
        {
            EnsureProject(project);
            string target = Destination(project, item.Unit, out bool exists);
            if (exists) return new(null, ExistingContent);
            string parent = Path.GetDirectoryName(target)!;
            ContentUnit.RejectLink(_paths.LibraryDirectory);
            string package = ContentUnit.Resolve(_paths.LibraryDirectory, item.FileName);
            using var input = File.OpenRead(package);
            Directory.CreateDirectory(parent);
            string stage = Path.Combine(parent, $".ked-{Guid.NewGuid():N}");
            try
            {
                ContentPackage.Read(input, verify: true, stage, item);
                Destination(project, item.Unit, out exists);
                if (exists) return new(null, ExistingContent);
                if (item.Unit.IsFolder) Directory.Move(stage, target);
                else File.Move(stage, target);
                return new(item, null);
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
                else File.Delete(stage);
            }
        }
        catch (Exception e) when (ContentError(e)) { return new(null, e.Message); }
    }
}
