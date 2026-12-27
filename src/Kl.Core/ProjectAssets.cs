using Ked.AssetKeys;

namespace Kl.Core;

internal static class ProjectAssets
{
    internal static AssetKind? Kind(string path) => path.Split('/') switch
    {
        ["assets", "audio", ..] when path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) => AssetKind.Audio,
        ["assets", var dir, ..] when path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) => dir switch
        {
            "backgrounds" => AssetKind.Background,
            "cutin-panels" => AssetKind.CutInPanel,
            "popups" => AssetKind.Popup,
            "emojis" => AssetKind.EmojiImage,
            "portraits" => AssetKind.Portrait,
            _ => null
        },
        _ => null
    };

    internal static AssetKey Key(string path)
    {
        try { return AssetKey.FromProjectPath(Kind(path) ?? throw new InvalidDataException(path), path); }
        catch (FormatException e) { throw new InvalidDataException($"{path} · {e.Message}", e); }
    }

    internal static AssetKey Parse(AssetKind kind, string value)
    {
        try { return AssetKey.Parse(kind, value); }
        catch (FormatException e) { throw new InvalidDataException($"{value} · {e.Message}", e); }
    }

    internal static AssetIndex Index(IEnumerable<string> files)
    {
        try
        {
            return new(Entries(files));
        }
        catch (FormatException e) { throw new InvalidDataException(e.Message, e); }
    }

    private static IEnumerable<(AssetKind Kind, string Path)> Entries(IEnumerable<string> files)
    {
        foreach (var file in files)
            if (Kind(file) is { } kind) yield return (kind, file);
    }

    internal static string Actor(string value) => Parse(AssetKind.Portrait, $"{value}/a/01").Value.Split('/')[0];

    internal static string[] Scan(string root)
    {
        ContentUnit.RejectLink(root);
        return DistributionStory.Walk(root, "assets")
            .Where(f => Kind(f) != null || f.Split('/') is ["assets", "portraits", _, "character.json"]).ToArray();
    }
}
