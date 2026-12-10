using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kl.Core;

/// <summary>
/// 툴마다 고른 판과 연 프로젝트 <c>state.json</c>(docs/SPEC.md §2). 없거나 깨졌으면 빈 것으로 본다 —
/// 깔린 것의 진실은 폴더이고, 이 파일은 "어느 판을 열까"와 "어느 프로젝트를 보이고 있었나"만 기억한다.
/// </summary>
public sealed class LauncherState
{
    public const string Format = "ked-launcher-state/1";

    private readonly string _path;
    private readonly Dictionary<string, ToolVersion> _picked = new(StringComparer.Ordinal);
    private readonly List<string> _projects = [];

    /// <summary>기억하는 프로젝트의 수 — 넘으면 오래된 것부터 잊는다.</summary>
    public const int MaxProjects = 8;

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

                // 옛 런처가 쓴 파일에는 이 칸이 없다.
                if (root["projects"] is JsonArray projects)
                {
                    foreach (JsonNode? value in projects)
                    {
                        if (value?.GetValueKind() == JsonValueKind.String && value.GetValue<string>() is { Length: > 0 } folder
                            && state._projects.Count < MaxProjects && !state.Remembers(folder))
                        {
                            state._projects.Add(folder);
                        }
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

    /// <summary>연 프로젝트 폴더 — 마지막에 연 것이 맨 앞이다. 폴더가 지금도 있는지는 보지 않는다.</summary>
    public IReadOnlyList<string> Projects => _projects;

    /// <summary>그 프로젝트를 맨 앞에 둔다 — 열 때마다. 쓰지 못해도 던지지 않는다.</summary>
    public void TouchProject(string folder)
    {
        if (_projects.Count > 0 && Same(_projects[0], folder))
        {
            return;
        }

        _projects.RemoveAll(known => Same(known, folder));
        _projects.Insert(0, folder);

        if (_projects.Count > MaxProjects)
        {
            _projects.RemoveRange(MaxProjects, _projects.Count - MaxProjects);
        }

        Save();
    }

    /// <summary>그 프로젝트를 잊는다 — 폴더는 건드리지 않는다.</summary>
    public void ForgetProject(string folder)
    {
        if (_projects.RemoveAll(known => Same(known, folder)) > 0)
        {
            Save();
        }
    }

    private bool Remembers(string folder) => _projects.Any(known => Same(known, folder));

    // Windows의 경로는 대소문자를 가리지 않는다.
    private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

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

        Save();
    }

    private void Save()
    {
        JsonObject picked = [];

        foreach ((string name, ToolVersion value2) in _picked.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            picked[name] = value2.ToString();
        }

        JsonArray projects = [];

        foreach (string folder in _projects)
        {
            projects.Add(folder);
        }

        JsonObject root = new() { ["format"] = Format, ["picked"] = picked, ["projects"] = projects };

        try
        {
            File.WriteAllText(
                _path,
                root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 쓰지 못해도 던지지 않는다 — 다음에 켤 때 가장 높은 판이 골라지고 프로젝트를 다시 고를 뿐이다.
        }
    }
}
