namespace Kl.Core;

public sealed partial class LauncherSession
{
    // A local title is never part of package identity or attribution.
    private string TitlePath(LibraryItem item)
    {
        ContentUnit.RejectLink(_paths.LibraryDirectory);
        if (!item.Unit.IsStory || item.Id.Length != 64 || !item.Id.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("보관한 원고를 선택하세요.");
        return ContentUnit.Resolve(_paths.LibraryDirectory, "titles/" + item.Id + ".txt");
    }

    public string StoryTitle(StudioPart part)
    {
        try
        {
            string path = TitlePath(part.Item);
            if (File.Exists(path))
            {
                using var file = File.OpenRead(path);
                if (file.Length <= 512)
                {
                    using var reader = new StreamReader(file, new System.Text.UTF8Encoding(false, true));
                    string title = reader.ReadToEnd();
                    if (ContentImport.TitleProblem(title) == null) return title.Trim();
                }
            }
        }
        catch (Exception e) when (ContentError(e)) { /* The package remains usable. */ }
        return part.Source?.Title ?? $"원고 {part.Item.Id[..8]}";
    }

    private LibraryResult SaveStoryTitle(LibraryResult result, string? title)
    {
        if (result.Problem != null || result.Item is not { Unit.IsStory: true } item || title == null) return result;
        var saved = RenameStory(item, title);
        return saved.Problem == null ? result : new(item, $"원고는 보관했지만 표시 이름을 저장하지 못했습니다. {saved.Problem}");
    }

    public LibraryResult RenameStory(LibraryItem item, string title)
    {
        if (ContentImport.TitleProblem(title) is { } problem) return new(null, problem);
        try
        {
            string target = TitlePath(item);
            using var input = File.OpenRead(ContentUnit.Resolve(_paths.LibraryDirectory, item.FileName));
            ContentPackage.Read(input, verify: true, expected: item);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            string temp = target + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                using (var file = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                    file.Write(System.Text.Encoding.UTF8.GetBytes(title.Trim()));
                File.Move(temp, target, overwrite: true);
            }
            finally { File.Delete(temp); }
            return new(item, null);
        }
        catch (Exception e) when (ContentError(e)) { return new(null, e.Message); }
    }
}
