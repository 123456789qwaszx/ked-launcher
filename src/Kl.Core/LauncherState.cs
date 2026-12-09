using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kl.Core;

/// <summary>
/// 툴마다 고른 판 <c>state.json</c>(docs/SPEC.md §2). 없거나 깨졌으면 빈 것으로 본다 —
/// 깔린 것의 진실은 폴더이고, 이 파일은 "어느 판을 열까"만 기억한다.
/// </summary>
public sealed class LauncherState
{
    public const string Format = "ked-launcher-state/1";

    private readonly string _path;
    private readonly Dictionary<string, ToolVersion> _picked = new(StringComparer.Ordinal);

    private LauncherState(string path)
    {
        _path = path;
    }

    public static LauncherState Load(string path)
    {
        LauncherState state = new(path);

        try
        {
            if (JsonNode.Parse(File.ReadAllText(path)) is JsonObject root
                && root["format"]?.GetValueKind() == JsonValueKind.String
                && root["format"]!.GetValue<string>() == Format
                && root["picked"] is JsonObject picked)
            {
                foreach ((string tool, JsonNode? value) in picked)
                {
                    if (value?.GetValueKind() == JsonValueKind.String && ToolVersion.TryParse(value.GetValue<string>(), out ToolVersion version))
                    {
                        state._picked[tool] = version;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // 없거나 깨졌다 — 빈 것으로 시작한다.
        }

        return state;
    }

    public ToolVersion? Picked(string tool) => _picked.TryGetValue(tool, out ToolVersion version) ? version : null;

    /// <summary>고른 판을 적고 파일에 쓴다. <c>null</c>이면 잊는다. 쓰지 못해도 던지지 않는다 — 다음에 켤 때 가장 높은 판이 골라질 뿐이다.</summary>
    public void Pick(string tool, ToolVersion? version)
    {
        if (version is { } value)
        {
            if (_picked.TryGetValue(tool, out ToolVersion current) && current == value)
            {
                return;
            }

            _picked[tool] = value;
        }
        else if (!_picked.Remove(tool))
        {
            return;
        }

        JsonObject picked = [];

        foreach ((string name, ToolVersion value2) in _picked.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            picked[name] = value2.ToString();
        }

        JsonObject root = new() { ["format"] = Format, ["picked"] = picked };

        try
        {
            File.WriteAllText(_path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 위의 요약 그대로.
        }
    }
}
