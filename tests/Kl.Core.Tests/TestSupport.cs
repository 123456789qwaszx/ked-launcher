using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Kl.Core.Tests;

/// <summary>시험마다 쓰고 버리는 폴더.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Root = Path.Combine(Path.GetTempPath(), "kl-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string Sub(string name)
    {
        string path = Path.Combine(Root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // 임시 폴더다 — 남아도 시험의 결과와 상관없다.
        }
    }
}

/// <summary>
/// 지어낸 릴리스를 폴더에 짓는다 — <see cref="FolderReleaseSource"/>가 읽는 꼴(docs/SPEC.md §4.3).
/// 툴의 이름 · 판 · 짝은 모두 지어낸 것이다.
/// </summary>
internal static class Fake
{
    public const string Tool = "ked-fake-tool";

    public const string Run = "Fake.exe";

    public static string Manifest(
        string tool,
        string version,
        string name = "Fake Tool",
        string? commit = "aaaaaaa1",
        string part = "presentation-core",
        string? sha256 = null,
        string platform = ToolInstaller.Platform,
        string format = "ked-release/1",
        string run = Run)
    {
        string pins = commit is null ? string.Empty : $$""", "pins": [ { "repo": "ked-presentation-runtime", "part": "{{part}}", "commit": "{{commit}}" } ]""";
        string hash = sha256 is null ? string.Empty : $$""", "sha256": "{{sha256}}" """;

        return $$"""
            {
              "format": "{{format}}",
              "tool": "{{tool}}",
              "name": "{{name}}",
              "summary": "지어낸 툴",
              "version": "{{version}}",
              "packages": { "{{platform}}": { "asset": "{{tool}}-v{{version}}.zip", "run": "{{run}}"{{hash}} } }{{pins}},
              "formats": { "reads": ["fake/1"], "writes": ["fake-out/1"] }
            }
            """;
    }

    /// <summary>릴리스 하나를 짓는다 — <c>release.json</c>과 zip. zip에는 여는 파일과 <paramref name="extraEntries"/>가 든다.</summary>
    public static string Release(
        string sourceRoot,
        string tool,
        string version,
        string? manifestJson = null,
        bool withHash = false,
        bool withRunFile = true,
        string? commit = "aaaaaaa1",
        string part = "presentation-core",
        string name = "Fake Tool",
        params string[] extraEntries)
    {
        string directory = Path.Combine(sourceRoot, tool, "v" + version);
        Directory.CreateDirectory(directory);

        string zipPath = Path.Combine(directory, $"{tool}-v{version}.zip");

        using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            if (withRunFile)
            {
                Write(archive, Run, $"fake {version}");
            }

            Write(archive, "data/readme.txt", "곁의 파일");

            foreach (string entry in extraEntries)
            {
                Write(archive, entry, "x");
            }
        }

        string? hash = withHash ? Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(zipPath))) : null;
        File.WriteAllText(
            Path.Combine(directory, LauncherPaths.ManifestFileName),
            manifestJson ?? Manifest(tool, version, name, commit, part, hash));

        return directory;
    }

    public static ToolsFile Tools(params string[] tools) => new("fake-owner", tools.Length == 0 ? [Tool] : tools);

    private static void Write(ZipArchive archive, string name, string text)
    {
        using Stream stream = archive.CreateEntry(name).Open();
        stream.Write(Encoding.UTF8.GetBytes(text));
    }
}

internal sealed class FakeStarter : IProcessStarter
{
    public List<(string File, string Directory)> Started { get; } = [];

    public List<string> Opened { get; } = [];

    public string? Start(string fileName, string workingDirectory)
    {
        Started.Add((fileName, workingDirectory));
        return null;
    }

    public string? Open(string url)
    {
        Opened.Add(url);
        return null;
    }
}
