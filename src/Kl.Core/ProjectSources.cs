using System.Text.Json;
using Manifest = Kl.Core.ContentPackage.Manifest;

namespace Kl.Core;

public sealed record ProjectSource(string Id, string Target, Listing? Source)
{
    public string OriginId { get; init; } = Id;
    internal Manifest? Baseline { get; init; }
    public bool Includes(string path) => path == Target || path.StartsWith(Target + "/", StringComparison.Ordinal);
}

public sealed partial class LauncherSession
{
    private sealed record LegacyEntry(string Id, string Target, Listing? Source);
    private sealed record LegacySources(string Format, LegacyEntry[] Credits);
    private sealed record Entry(string Target, string Id, string OriginId, Listing? Source, Manifest? Baseline);
    private sealed record Sources(string Format, Entry[] Credits);
    private sealed record ReceiptData(string Format, string Id, string OriginId, Listing? Source, Manifest? Baseline);
    private const int MaxSourcesBytes = 8 * 1024 * 1024;
    private const string SourcePath = "ked-sources.json";

    private static string ValidId(string id)
    {
        if (id is not { Length: 64 } || !id.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("출처 기록의 패키지 번호를 확인하세요.");
        return id.ToLowerInvariant();
    }

    private static ProjectSource ValidateEntry(Entry entry)
    {
        var unit = new ContentUnit(entry.Target);
        unit.Validate();
        if (entry.Source != null) ValidateListing(entry.Source);
        var origin = ValidId(entry.OriginId);
        if (entry.Baseline is { } baseline)
        {
            var original = ContentPackage.Validate(baseline);
            if (original.Id != origin || original.Unit.Kind != unit.Kind)
                throw new InvalidDataException($"출처 기준 목차의 번호 또는 종류가 다릅니다 · {entry.Target}");
        }
        return new(ValidId(entry.Id), entry.Target, entry.Source) { OriginId = origin, Baseline = entry.Baseline };
    }

    private static string FormatOf(byte[] bytes)
    {
        using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowDuplicateProperties = false, MaxDepth = 10 });
        if (doc.RootElement.ValueKind != JsonValueKind.Object ||
            !doc.RootElement.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String)
            throw new InvalidDataException("출처 기록의 형식을 확인하세요.");
        return format.GetString()!;
    }

    private static byte[] ReadRecord(string file)
    {
        ContentUnit.RejectLink(file);
        using var input = File.OpenRead(file);
        if (input.Length > MaxSourcesBytes) throw new InvalidDataException($"{Path.GetFileName(file)}이 8 MiB를 넘습니다.");
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    private static ProjectSource[] ReadSources(string root, out string? hash)
    {
        ContentUnit.RejectLink(root);
        var file = ContentUnit.Resolve(root, SourcePath);
        hash = null;
        byte[] bytes;
        try { bytes = ReadRecord(file); }
        catch (FileNotFoundException) { return []; }
        var entries = FormatOf(bytes) switch
        {
            "ked-sources/1" => JsonSerializer.Deserialize<LegacySources>(bytes, MarketJson)!.Credits.Select(c =>
                c == null ? throw new InvalidDataException("빈 출처 항목입니다.") : new Entry(c.Target,c.Id,c.Id,c.Source,null)).ToArray(),
            "ked-sources/2" => JsonSerializer.Deserialize<Sources>(bytes, MarketJson)!.Credits,
            _ => throw new InvalidDataException("ked-sources.json 형식을 확인하세요.")
        };
        var result = entries.Select(e => ValidateEntry(e ?? throw new InvalidDataException("빈 출처 항목입니다."))).ToArray();
        CheckEntries(result);
        hash = CastingFile.Hash(bytes);
        return result;
    }

    private static void CheckEntries(IEnumerable<ProjectSource> entries)
    {
        HashSet<string> targets = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string,(string Origin, Listing? Terms, bool Known)> ids = [];
        foreach (var e in entries)
        {
            if (!targets.Add(e.Target)) throw new InvalidDataException($"중복 출처 경로 · {e.Target}");
            var evidence = (e.OriginId, e.Source, e.Baseline != null);
            if (!ids.TryAdd(e.Id, evidence) && ids[e.Id] != evidence)
                throw new InvalidDataException($"같은 패키지의 출처 기록이 서로 다릅니다 · {e.Target}");
        }
        foreach (var path in targets)
            for (int i = path.IndexOf('/'); i >= 0; i = path.IndexOf('/', i + 1))
                if (targets.Contains(path[..i])) throw new InvalidDataException($"출처 경로가 겹칩니다 · {path}");
    }

    private static byte[] RecordBytes<T>(T value)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, MarketJson);
        if (bytes.Length > MaxSourcesBytes) throw new InvalidDataException("출처 기록이 8 MiB를 넘습니다.");
        return bytes;
    }

    private static byte[] SourceBytes(IEnumerable<ProjectSource> credits)
    {
        var list = credits.ToArray();
        CheckEntries(list);
        return RecordBytes(new Sources("ked-sources/2", list.Select(c =>
            new Entry(c.Target, c.Id, c.OriginId, c.Source, c.Baseline)).ToArray()));
    }

    private static byte[] ReceiptBytes(ProjectSource c) =>
        RecordBytes(new ReceiptData("ked-receipt/2", c.Id, c.OriginId, c.Source, c.Baseline));

    // 이전 장부의 기준 부재(null)와 처음 검증한 패키지를 구분한다.
    private sealed record Evidence(ProjectSource? Prior, Listing? Listing, string? Stamp)
    {
        internal ProjectSource For(ContentPackage.Verified package, string target)
        {
            var item = package.Item;
            if (Prior != null && new ContentUnit(Prior.Target).Kind != item.Unit.Kind)
                throw new InvalidDataException("기록된 자료와 다른 종류로 가져올 수 없습니다.");
            return Prior != null ? Prior with { Id = item.Id, Target = target }
                : new(item.Id, target, Listing) { Baseline = package.Manifest };
        }
        internal StudioPart Part(LibraryItem item) => new(item, Prior?.Source ?? Listing)
        {
            OriginId = Prior?.OriginId ?? item.Id, HasBaseline = Prior?.Baseline != null, EvidenceHash = Stamp
        };
    }

    private static Evidence ReadReceipt(string file, LibraryItem item)
    {
        byte[] bytes;
        try { bytes = ReadRecord(file); }
        catch (FileNotFoundException) { return new(null,null,null); }
        catch (DirectoryNotFoundException) { return new(null,null,null); }
        var hash = CastingFile.Hash(bytes);
        if (FormatOf(bytes) == "ked-listing/1") return new(null, ParseCredit(bytes, item.Id), hash);
        var data = JsonSerializer.Deserialize<ReceiptData>(bytes, MarketJson)!;
        if (data.Format != "ked-receipt/2" || ValidId(data.Id) != item.Id)
            throw new InvalidDataException("출처 영수증과 패키지 번호가 다릅니다.");
        return new(ValidateEntry(new(item.Unit.Target,data.Id,data.OriginId,data.Source,data.Baseline)),null,hash);
    }

    private Evidence LibraryEvidence(LibraryItem item) => ReadReceipt(Receipt(item.Id), item);

    private static void TrackImports(string root, CastingBatch batch, IReadOnlyList<ProjectSource> imports)
    {
        if (imports.Count == 0) return;
        var sources = ReadSources(root, out var hash).ToDictionary(c => c.Target, StringComparer.OrdinalIgnoreCase);
        foreach (var credit in imports)
        {
            if (sources.TryGetValue(credit.Target, out var old) &&
                (old.Target != credit.Target || old.OriginId != credit.OriginId || old.Source != credit.Source ||
                 (old.Baseline == null) != (credit.Baseline == null)))
                throw new InvalidDataException($"기존 출처와 충돌합니다 · {credit.Target}");
            sources[credit.Target] = credit;
        }
        string pending = Path.Combine(batch.Root, SourcePath);
        File.WriteAllBytes(pending, SourceBytes(sources.Values));
        batch.Add(pending, ContentUnit.Resolve(root, SourcePath), hash);
    }
}
