namespace Kl.Core;

/// <summary>미리보기 전용 정보. 개인 폴더의 파일 이름과 하위 경로는 프로젝트의 배정이나 종류를 결정하지 않는다.</summary>
public sealed record MaterialPreview(string Path, string Category, string Name, string Tags, string? Set,
    TimeSpan? Duration, string Size);

public static class MaterialFolder
{
    public static string BundledPath => Path.Combine(AppContext.BaseDirectory, "BasicMaterials");
    public static IReadOnlyList<string> PersonalCategories { get; } = ["이미지", "소리"];

    internal static string? Normalize(string path)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)) return null;
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            return Directory.GetParent(full) == null ? null : full;
        }
        catch (Exception e) when (e is IOException or ArgumentException or NotSupportedException) { return null; }
    }

    public static LibraryList<MaterialPreview> Read(string? root, CancellationToken token)
    {
        if (root == null)
        {
            var bundle = BasicMaterial.ReadCatalog();
            return new(bundle.Items.Select(i => new MaterialPreview(i.File.FilePath, i.Category, i.Name, i.Tags,
                i.Set, i.Duration, i.Size)).ToArray(), bundle.Problems);
        }

        var items = new List<MaterialPreview>();
        var problems = new List<string>();
        if (Normalize(root) is not { } folder || !Directory.Exists(folder))
            return new(items, ["폴더를 찾을 수 없습니다. 위치를 확인하거나 다른 폴더를 연결하세요."]);

        // 연결한 폴더만 읽는다. 큰 상위 폴더를 잘못 골라도 전체 디스크를 훑지 않는다.
        var pending = new Queue<string>();
        pending.Enqueue(folder);
        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System |
            FileAttributes.ReparsePoint, IgnoreInaccessible = false };
        const int limit = 20000;
        int seen = 0;
        while (pending.TryDequeue(out var directory))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                ContentUnit.RejectLink(directory);
                foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos("*", options))
                {
                    token.ThrowIfCancellationRequested();
                    if (++seen > limit)
                    {
                        problems.Add("항목이 많아 일부만 표시합니다. 하위 폴더를 따로 연결해 주세요.");
                        pending.Clear();
                        break;
                    }
                    if (entry is DirectoryInfo child) { pending.Enqueue(child.FullName); continue; }
                    var file = (FileInfo)entry;
                    var extension = file.Extension.ToLowerInvariant();
                    if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".wav")) continue;
                    string group = Path.GetRelativePath(folder, directory);
                    string tags = group == "." ? file.Name : Path.Combine(group, file.Name);
                    TimeSpan? duration = null;
                    if (extension == ".wav")
                    {
                        try
                        {
                            using var input = file.Open(FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                            duration = BasicMaterial.WaveDuration(input);
                        }
                        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
                        {
                            problems.Add($"{tags} · WAV 파일을 읽지 못했습니다.");
                            continue;
                        }
                    }
                    items.Add(new(file.FullName, duration == null ? "이미지" : "소리",
                        Path.GetFileNameWithoutExtension(file.Name), tags, null, duration,
                        file.Length < 1048576 ? $"{Math.Ceiling(file.Length / 1024d):N0} KB" : $"{file.Length / 1048576d:0.#} MB"));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                problems.Add($"{Path.GetFileName(directory)} · 폴더를 읽지 못했습니다.");
            }
        }
        items.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Tags, b.Tags));
        return new(items, problems);
    }
}

public sealed partial class LauncherSession
{
    public IReadOnlyList<string> MaterialFolders => _state.MaterialFolders;

    public (string? Folder, string? Problem) ConnectMaterialFolder(string path)
    {
        if (MaterialFolder.Normalize(path) is not { } folder || !Directory.Exists(folder))
            return (null, "이 PC에서 소재가 들어 있는 폴더를 선택하세요.");
        try { ContentUnit.RejectLink(folder); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        { return (null, e.Message); }
        if (string.Equals(folder, MaterialFolder.BundledPath, StringComparison.OrdinalIgnoreCase))
            return (null, null);
        var existing = MaterialFolders.FirstOrDefault(item => string.Equals(item, folder, StringComparison.OrdinalIgnoreCase));
        if (existing != null) return (existing, null);
        return _state.SetMaterialFolder(folder, true) ? (folder, null) : (null, "소재 폴더 목록을 저장하지 못했습니다.");
    }

    public bool DisconnectMaterialFolder(string path) => _state.SetMaterialFolder(path, false);
}
