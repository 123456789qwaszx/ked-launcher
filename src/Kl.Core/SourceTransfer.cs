using System.Security.Cryptography;
using Verified = Kl.Core.ContentPackage.Verified;

namespace Kl.Core;

public sealed partial class LauncherSession
{
    private sealed record Incoming(Verified Package, ProjectSource Credit, Action Check)
    {
        internal string[] Warnings => HistoryWarnings(Credit, Package.Manifest);
    }

    private static Evidence ProjectEvidence(string root, string relative)
    {
        var sources = ReadSources(root, out var stamp);
        var prior = sources.SingleOrDefault(c => c.Includes(relative));
        if (prior == null && sources.Any(c => relative.Equals(c.Target,StringComparison.OrdinalIgnoreCase)
            || relative.StartsWith(c.Target + "/",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("출처 기록과 경로의 대소문자가 다릅니다.");
        return new(prior,null,stamp);
    }

    private static Evidence LooseEvidence(ContentImport file)
    {
        var path = Path.GetFullPath(file.FilePath);
        var folder = Path.GetDirectoryName(path)!;
        for (string? parent = folder; parent != null; parent = Path.GetDirectoryName(parent))
        {
            ContentUnit.RejectLink(parent);
            if (!File.Exists(Path.Combine(parent,KedProject.FileName)) && !Path.Exists(Path.Combine(parent,SourcePath))) continue;
            var relative = Path.GetRelativePath(parent,path).Replace('\\','/');
            ContentUnit.Resolve(parent,relative);
            var evidence = ProjectEvidence(parent,relative);
            if (evidence.Prior is { } prior && prior.Target != relative)
            {
                string main = prior.Target + (file.Kind == "원고" ? "/" + KedProject.ManuscriptFile : "/a/01.png");
                if (relative != main)
                    throw new InvalidDataException("원본 경로를 대응할 수 없습니다. 작품에서 단위 전체를 복사하세요.");
            }
            return evidence;
        }
        return new(null,null,null);
    }

    private static void CheckBytes(string file, ContentPackage.Part expected)
    {
        ContentUnit.RejectLink(file);
        using var stream = File.OpenRead(file);
        if (stream.Length != expected.Size ||
            !Convert.ToHexStringLower(SHA256.HashData(stream)).Equals(expected.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"작업 중 파일이 바뀌었습니다 · {expected.Path}");
    }

    private static void CheckOriginal(Verified package, string? project, ContentImport? loose)
    {
        var unit = package.Item.Unit;
        if (project != null)
        {
            var paths = unit.SourceFiles(project).Order(StringComparer.Ordinal);
            if (!paths.SequenceEqual(package.Manifest.Files.Select(p => p.Path)))
                throw new InvalidDataException("작업 중 원본 파일 구성이 바뀌었습니다.");
            foreach (var part in package.Manifest.Files) CheckBytes(ContentUnit.Resolve(project,part.Path),part);
        }
        if (loose != null)
        {
            var path = Path.GetFullPath(loose.FilePath);
            foreach (var part in package.Manifest.Files)
                CheckBytes(unit.IsStory && part.Path != "story/" + KedProject.ManuscriptFile
                    ? ContentUnit.Resolve(Path.GetDirectoryName(path)!,part.Path["story/".Length..]) : path, part);
        }
    }

    private static void CheckStaged(string stage, Verified package)
    {
        var unit = package.Item.Unit;
        if (unit.IsFolder && DistributionStory.Walk(Path.GetDirectoryName(stage)!,Path.GetFileName(stage)).Count() != package.Item.Count)
            throw new InvalidDataException("복사 중 파일 구성이 바뀌었습니다.");
        foreach (var part in package.Manifest.Files)
            CheckBytes(unit.IsFolder ? ContentUnit.Resolve(stage,part.Path[(unit.Target.Length + 1)..]) : stage,part);
    }

    private static void CheckPackage(string path, LibraryItem item)
    {
        ContentUnit.RejectLink(Path.GetDirectoryName(Path.GetFullPath(path))!);
        ContentUnit.RejectLink(path);
        using var input = File.OpenRead(path);
        ContentPackage.Verify(input, expected:item);
    }

    private Incoming FromLibrary(LibraryItem item, string target, string stage, StudioPart? expected = null)
    {
        var evidence = LibraryEvidence(item);
        if (expected != null && evidence.Part(item) != expected)
            throw new InvalidDataException("보관함 출처가 바뀌었습니다. 다시 선택하세요.");
        ContentUnit.RejectLink(_paths.LibraryDirectory);
        string file = ContentUnit.Resolve(_paths.LibraryDirectory,item.FileName);
        using var input = File.OpenRead(file);
        var verified = ContentPackage.Verify(input,stage,item);
        return new(verified,evidence.For(verified,target),() =>
        {
            CheckStaged(stage, verified);
            CheckPackage(file,item);
            if (LibraryEvidence(item).Stamp != evidence.Stamp)
                throw new InvalidDataException("보관함 출처가 바뀌었습니다. 다시 선택하세요.");
        });
    }

    private static string? LedgerStamp(string root)
    {
        ReadSources(root,out var stamp);
        return stamp;
    }
}
