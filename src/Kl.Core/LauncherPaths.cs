namespace Kl.Core;

/// <summary>
/// 런처의 폴더(docs/SPEC.md §2). 런처가 쓰는 것은 모두 이 안이다 — 폴더째 옮기면 깐 툴도 함께 간다.
/// </summary>
public sealed class LauncherPaths
{
    public const string PartialSuffix = ".partial";

    public const string DownloadSuffix = ".part";

    public const string ManifestFileName = "release.json";

    public LauncherPaths(string root)
    {
        Root = Path.GetFullPath(root);
    }

    public string Root { get; }

    public string ToolsFile => Path.Combine(Root, "tools.json");

    public string StateFile => Path.Combine(Root, "state.json");

    public string CacheDirectory => Path.Combine(Root, "cache");

    public string DownloadsDirectory => Path.Combine(Root, "downloads");

    public string ToolsDirectory => Path.Combine(Root, "tools");

    public string ToolDirectory(string tool) => Path.Combine(ToolsDirectory, tool);

    public string VersionDirectory(string tool, ToolVersion version) => Path.Combine(ToolDirectory(tool), version.ToString());

    public string CacheFile(string tool) => Path.Combine(CacheDirectory, tool + ".json");

    /// <summary>런처 폴더에 쓸 수 있는가 — 못 쓰면 까닭을 돌려준다(예: Program Files에 풀었다).</summary>
    public string? WriteProblem()
    {
        string probe = Path.Combine(Root, $".write-probe-{Guid.NewGuid():N}");

        try
        {
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return exception.Message;
        }
    }
}
