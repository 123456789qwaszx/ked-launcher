using System.Text.Json;

namespace Kl.Core;

// ClassicArchive, EndingCredits, TitleTheme, ClassicMusic이 대본 밖에서 읽는 자료.
internal static class ClassicDistribution
{
    private const string ArchiveFile = "game/archive.json";
    private const string EndingFile = "game/ending.json";
    private sealed record Card(string? Picture);
    private sealed record Archive(int Version, Dictionary<string, string?>? Album,
        Dictionary<string, Card?>? Scenes, Card?[]? Notes, Card?[]? Epilogues);
    private sealed record Ending(int Version, string? Picture, string? Music);
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true, AllowDuplicateProperties = false,
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
    };

    internal static void Collect(string root, DistributionStory data)
    {
        bool Include(string path, string? reference = null)
        {
            try
            {
                ContentUnit.CheckPath(path);
                if (!data.Media.TryGetValue(path, out string? file))
                {
                    if (reference == null) return false;
                    var missing = new InvalidDataException($"참조한 파일이 없습니다 · {reference} · {path}");
                    missing.Data["MissingAssets"] = new[] { path };
                    throw missing;
                }
                if (data.Files.Add(file))
                    CastingMedia.Check(root, new(file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                        ? CastingKind.Music : CastingKind.Background, file, file));
                return true;
            }
            catch (InvalidDataException e) when (reference != null && !e.Data.Contains("MissingAssets"))
            {
                throw new InvalidDataException($"{reference} · {path} · {e.Message}", e);
            }
        }

        void Picture(string? key, string field)
        {
            if (!string.IsNullOrWhiteSpace(key))
                Include($"assets/backgrounds/{key.Replace('\\', '/')}.png", $"{ArchiveFile} · {field}");
        }

        void Track(string key, string? reference = null)
        {
            if (Include($"assets/audio/{key}.wav", reference))
                Include($"assets/music/{key}.png");
        }

        if (Read<Archive>(root, ArchiveFile, 4 * 1024 * 1024) is { } archive)
        {
            if (archive.Version != 1) throw new InvalidDataException($"{ArchiveFile} · version 1이 필요합니다.");
            data.Files.Add(ArchiveFile);
            foreach (var key in archive.Album?.Keys ?? Enumerable.Empty<string>())
                Picture(key, $"album.{key}");
            foreach (var (id, card) in archive.Scenes ?? [])
                Picture(card?.Picture, $"scenes.{id}.picture");
            foreach (var (section, cards) in new[] { ("notes", archive.Notes), ("epilogues", archive.Epilogues) })
                if (cards != null)
                    for (int i = 0; i < cards.Length; i++)
                        Picture(cards[i]?.Picture, $"{section}[{i}].picture");
        }

        if (Read<Ending>(root, EndingFile, 256 * 1024) is { } ending)
        {
            if (ending.Version != 1) throw new InvalidDataException($"{EndingFile} · version 1이 필요합니다.");
            data.Files.Add(EndingFile);
            foreach (var (field, key) in new[] { ("picture", ending.Picture), ("music", ending.Music) })
            {
                if (string.IsNullOrWhiteSpace(key)) continue;
                string reference = $"{EndingFile} · {field}";
                if (key.IndexOfAny(['/', '\\', ':', '.']) >= 0)
                    throw new InvalidDataException($"{reference} · 폴더와 확장자를 뺀 키가 필요합니다 · {key}");
                if (field == "music") Track(key, reference);
                else Include($"assets/backgrounds/{key}.png", reference);
            }
        }

        Include("assets/title/logo.png");
        Include("assets/backgrounds/cover.png");
        Track("title");
        foreach (string key in data.Music) Track(key);
        bool summerMusic = data.HasNode("summer_frequency_01_booth_01");
        if (data.Chapters.Contains("summer_frequency_01") || summerMusic) Track("shore");
        if (summerMusic)
        {
            Track("reply");
            Include("assets/backgrounds/booth_listen.png");
            Include("assets/backgrounds/booth.png");
        }
    }

    private static T? Read<T>(string root, string relative, int limit) where T : class
    {
        string file = ContentUnit.Resolve(root, relative);
        if (!File.Exists(file)) return null;
        using var stream = File.OpenRead(file);
        if (stream.Length > limit) throw new InvalidDataException($"{relative} · {limit}바이트를 초과했습니다.");
        try
        {
            return JsonSerializer.Deserialize<T>(stream, Json) ?? throw new JsonException();
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{relative} · {e.Path} · JSON 형식을 확인하세요.", e);
        }
    }
}
