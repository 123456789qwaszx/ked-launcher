using System.Text.Json;

namespace Kl.Core;

/// <summary>
/// 런처가 아는 툴의 목록 <c>tools.json</c>(docs/SPEC.md §2) — 카드의 차례는 이 목록의 차례다.
/// <paramref name="Guide"/>는 처음 쓰는 사람의 안내(머리의 「처음이면 읽기」), <paramref name="Guides"/>는 툴마다의 설명서(카드의 「쓰는 법」) — 둘 다 없어도 된다.
/// </summary>
public sealed record ToolsFile(string Owner, IReadOnlyList<string> Tools, string? Guide = null, IReadOnlyDictionary<string, string>? Guides = null)
{
    public const string Format = "ked-launcher-tools/1";

    /// <summary>그 툴의 설명서 주소 — 없으면 <c>null</c>.</summary>
    public string? GuideOf(string tool) => Guides is not null && Guides.TryGetValue(tool, out string? url) ? url : null;

    /// <summary>못 읽으면 까닭과 함께 던진다 — 이 파일 없이는 런처가 할 일이 없다.</summary>
    public static ToolsFile Read(string path)
    {
        string json;

        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new LauncherConfigException($"tools.json을 읽지 못했다 — {exception.Message}");
        }

        return Parse(json);
    }

    public static ToolsFile Parse(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("format", out JsonElement format) || format.ValueKind != JsonValueKind.String
                || format.GetString() != Format)
            {
                throw new LauncherConfigException($"tools.json의 format이 {Format}이 아니다");
            }

            if (!root.TryGetProperty("owner", out JsonElement owner) || owner.ValueKind != JsonValueKind.String
                || !IsName(owner.GetString()))
            {
                throw new LauncherConfigException("tools.json의 owner가 없다");
            }

            if (!root.TryGetProperty("tools", out JsonElement tools) || tools.ValueKind != JsonValueKind.Array)
            {
                throw new LauncherConfigException("tools.json의 tools가 없다");
            }

            List<string> names = [];

            foreach (JsonElement tool in tools.EnumerateArray())
            {
                string? name = tool.ValueKind == JsonValueKind.String ? tool.GetString() : null;

                // 저장소의 이름은 폴더 이름과 주소의 조각으로 쓰인다 — 그 밖의 글자는 받지 않는다.
                if (!IsName(name) || names.Contains(name!))
                {
                    throw new LauncherConfigException($"tools.json의 tools에 쓸 수 없는 이름이 있다: {name}");
                }

                names.Add(name!);
            }

            string? guide = root.TryGetProperty("guide", out JsonElement guideElement) ? Https(guideElement, "guide") : null;
            Dictionary<string, string> guides = new(StringComparer.Ordinal);

            if (root.TryGetProperty("guides", out JsonElement guidesElement))
            {
                if (guidesElement.ValueKind != JsonValueKind.Object)
                {
                    throw new LauncherConfigException("tools.json의 guides가 툴 이름과 주소의 묶음이 아니다");
                }

                foreach (JsonProperty entry in guidesElement.EnumerateObject())
                {
                    if (!names.Contains(entry.Name))
                    {
                        throw new LauncherConfigException($"tools.json의 guides에 tools에 없는 툴이 있다: {entry.Name}");
                    }

                    guides[entry.Name] = Https(entry.Value, $"guides의 {entry.Name}");
                }
            }

            return new ToolsFile(owner.GetString()!, names, guide, guides);
        }
        catch (JsonException exception)
        {
            throw new LauncherConfigException($"tools.json이 JSON이 아니다 — {exception.Message}");
        }
    }

    /// <summary>브라우저로 여는 주소 — https만 받는다(다른 것은 설정의 잘못이다).</summary>
    private static string Https(JsonElement element, string what)
        => element.ValueKind == JsonValueKind.String
            && element.GetString() is { } url
            && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps
                ? url
                : throw new LauncherConfigException($"tools.json의 {what}가 https 주소가 아니다");

    internal static bool IsName(string? name)
        => name is { Length: > 0 and <= 100 }
            && name is not ("." or "..")
            && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}

public sealed class LauncherConfigException(string message) : Exception(message);
