using System.Text.Json;

namespace Kl.Core;

/// <summary>런처가 아는 툴의 목록 <c>tools.json</c>(docs/SPEC.md §2) — 카드의 차례는 이 목록의 차례다.</summary>
public sealed record ToolsFile(string Owner, IReadOnlyList<string> Tools)
{
    public const string Format = "ked-launcher-tools/1";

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

            return new ToolsFile(owner.GetString()!, names);
        }
        catch (JsonException exception)
        {
            throw new LauncherConfigException($"tools.json이 JSON이 아니다 — {exception.Message}");
        }
    }

    internal static bool IsName(string? name)
        => name is { Length: > 0 and <= 100 }
            && name is not ("." or "..")
            && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}

public sealed class LauncherConfigException(string message) : Exception(message);
