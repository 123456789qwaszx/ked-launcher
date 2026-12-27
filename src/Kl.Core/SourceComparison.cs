using System.Security.Cryptography;
using Manifest = Kl.Core.ContentPackage.Manifest;

namespace Kl.Core;

public enum SourceRecord { Recorded, NoTerms, Absent, Invalid }
public enum SourceState { Same, Changed, Added, Missing, Unknown }
public enum SourceRole { Media, Settings, Story }
public sealed record SourceFile(string Path, SourceRole Role, SourceState State, string? Problem = null)
{
    internal bool Declared { get; init; }
    public string Description => State switch
    {
        SourceState.Same => "원본 일치",
        SourceState.Changed => "변경 · 현재 이용 조건 미확정",
        SourceState.Added => "추가 · 현재 이용 조건 미확정",
        SourceState.Missing => "누락",
        _ => Problem ?? "원본 비교 불가"
    };
}
public sealed record SourceComparison(string Target, SourceRecord Record, ProjectSource? History,
    IReadOnlyList<SourceFile> Files, string? Problem = null)
{
    public IEnumerable<SourceFile> Media => Files.Where(f => f.Role == SourceRole.Media);
    public IEnumerable<SourceFile> Settings => Files.Where(f => f.Role == SourceRole.Settings);
    public string Summary => string.Join(" · ", Files.GroupBy(f => (f.Role,f.State)).Select(group =>
    {
        var role = group.Key.Role switch { SourceRole.Story => "원고", SourceRole.Settings => "설정", _ => "자료" };
        var state = group.Key.State switch
        {
            SourceState.Same => "일치", SourceState.Changed => "변경", SourceState.Added => "추가",
            SourceState.Missing => "누락", _ => "비교 불가"
        };
        return $"{role} {group.Count()}개 {state}";
    }));
}

public sealed partial class LauncherSession
{
    public static SourceComparison CompareSource(string root, ContentUnit unit)
    {
        try { return CompareFiles(root,unit,ReadSources(root,out _).FirstOrDefault(s => s.Target == unit.Target)); }
        catch (Exception e) when (ContentError(e))
        {
            return new(unit.Target, SourceRecord.Invalid, null,
                [new(unit.Target, Role(unit,unit.Target), SourceState.Unknown, e.Message)], e.Message);
        }
    }

    private static SourceRole Role(ContentUnit unit, string path) => unit.IsStory ? SourceRole.Story :
        unit.IsPortrait && path.EndsWith("/character.json", StringComparison.Ordinal) ? SourceRole.Settings : SourceRole.Media;

    private static string Map(Manifest manifest, string target, string path) =>
        target + path[manifest.Target.Length..];

    private static SourceComparison CompareFiles(string root, ContentUnit unit, ProjectSource? history,
        IReadOnlyDictionary<string,ExportFile>? included = null)
    {
        var record = history == null ? SourceRecord.Absent :
            history.Source == null ? SourceRecord.NoTerms : SourceRecord.Recorded;
        var basis = history?.Baseline;
        var expected = basis?.Files.ToDictionary(f => Map(basis, unit.Target, f.Path), StringComparer.Ordinal) ?? [];
        HashSet<string> current = new(StringComparer.Ordinal);
        string? problem = null;
        try
        {
            foreach (var path in unit.SourceFiles(root))
            {
                if (!current.Add(path)) throw new InvalidDataException($"중복 자료 경로 · {path}");
            }
            if (current.Count > 0) unit.CheckFiles(current);
        }
        catch (Exception e) when (ContentError(e)) { problem = e.Message; }

        var rows = new List<SourceFile>();
        var names = current.Union(expected.Keys).Order(StringComparer.Ordinal).ToArray();
        if (names.Length == 0) names = [unit.Target];
        foreach (string path in names)
        {
            var role = Role(unit,path);
            var part = expected.GetValueOrDefault(path);
            try
            {
                if (problem != null && !current.Contains(path) && part == null)
                {
                    rows.Add(new(path,role,SourceState.Unknown,problem));
                    continue;
                }
                if (problem == null && part != null && !current.Contains(path))
                {
                    rows.Add(new(path,role,SourceState.Missing));
                    continue;
                }
                long size;
                string hash;
                if (included != null && included.TryGetValue("Content/" + path,out var snapshot))
                {
                    size = snapshot.Size;
                    hash = snapshot.Hash;
                }
                else
                {
                    using var file = File.OpenRead(ContentUnit.Resolve(root,path));
                    size = file.Length;
                    hash = Convert.ToHexStringLower(SHA256.HashData(file));
                }
                var state = basis == null ? SourceState.Unknown :
                    part == null ? SourceState.Added :
                    size == part.Size && hash.Equals(part.Sha256,StringComparison.OrdinalIgnoreCase)
                        ? SourceState.Same : SourceState.Changed;
                rows.Add(new(path,role,state));
            }
            catch (Exception e) when (ContentError(e))
            {
                bool missing = e is FileNotFoundException or DirectoryNotFoundException && part != null && problem == null;
                rows.Add(new(path,role,missing ? SourceState.Missing : SourceState.Unknown, missing ? null : e.Message)
                    { Declared = current.Contains(path) });
            }
        }
        return new(unit.Target,record,history,rows,problem);
    }

    private static string[] HistoryWarnings(ProjectSource credit, Manifest current)
    {
        var warnings = new List<string>();
        if (credit.Source == null) warnings.Add($"출처 미기록 · {credit.Target}");
        if (credit.Baseline is not { } basis) warnings.Add($"원본 비교 불가 · {credit.Target}");
        else
        {
            var original = basis.Files.ToDictionary(f => Map(basis,credit.Target,f.Path));
            foreach (var f in current.Files)
            {
                var path = Map(current,credit.Target,f.Path);
                if (!original.Remove(path,out var old)) warnings.Add($"추가 · {path}");
                else if (f.Size != old.Size || !f.Sha256.Equals(old.Sha256,StringComparison.OrdinalIgnoreCase)) warnings.Add($"변경 · {path}");
            }
            foreach (var path in original.Keys) warnings.Add($"기준 파일 없음 · {path}");
        }
        return [.. warnings];
    }
}
