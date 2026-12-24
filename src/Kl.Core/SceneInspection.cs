using System.Text;
using System.Text.RegularExpressions;

namespace Kl.Core;

// 같은 대사에서도 카메라와 슬롯은 계속 변한다. 대사 revision과 별도로 표본 순서를 비교한다.
public sealed record SceneSlot(string Slot, string Character, string Sprite, double Depth, double X, double Y,
    string Place, double Scale = 1, double Rotation = 0, bool Visible = true);
public sealed record SceneCamera(double X, double Y, double Zoom, double Roll);
public sealed record SceneFrame(long Sequence, string? Background, string? Bgm, SceneCamera? Camera,
    SceneSlot[] Slots, Dictionary<string, double> Stats, Dictionary<string, bool> Conditions)
{
    internal bool Valid()
    {
        static bool Key(string? s) => s is { Length: > 0 and <= 256 } && !s.Any(char.IsControl);
        return Sequence > 0 && (Background == null || Key(Background)) && (Bgm == null || Key(Bgm)) &&
            Slots is { Length: <= 64 } && Slots.All(s => s != null && Key(s.Place) && Key(s.Slot) && Key(s.Character) && Key(s.Sprite)) &&
            Slots.Select(s => s.Slot).Distinct().Count() == Slots.Length &&
            Stats is { Count: <= 256 } && Stats.Keys.All(Key) && Conditions is { Count: <= 256 } && Conditions.Keys.All(Key);
    }
}

public sealed record SceneInspection(PlayerReading Reading, SceneFrame? Live, string Source);

public sealed partial class LauncherSession
{
    private (string Request, long Revision, string Source)? _sceneText;

    public SceneInspection? InspectScene()
    {
        if (CurrentReading() is not { Line: not null } reading || _player.Channel is not { } channel) return null;
        var state = channel.Read();
        if (state.Request.Id != reading.Request || state.Report?.Revision != reading.Revision ||
            state.Report.Line != "line:" + reading.Line) return null;
        if (_sceneText is not { } saved || saved.Request != reading.Request || saved.Revision != reading.Revision)
        {
            try { _sceneText = (reading.Request, reading.Revision, CommandsAt(channel.Folder, reading.Story, reading.Line)); }
            catch (Exception e) when (ContentError(e)) { return null; }
        }
        return new(reading, state.Report.Scene, _sceneText.Value.Source);
    }

    // 분기나 애니메이션의 실제 결과를 추정하지 않는다. 같은 노드 내에서 해당 줄에 붙은 명령만 보인다.
    internal static string CommandsAt(string folder, string story, string id)
    {
        foreach (var path in DistributionStory.Walk(folder, "game/story/" + story).Where(p => p.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase)))
        {
            var block = new StringBuilder();
            int row = 0;
            foreach (string raw in File.ReadLines(ContentUnit.Resolve(folder, path)))
            {
                row++;
                string line = raw.Trim();
                if (line.StartsWith("//", StringComparison.Ordinal)) continue;
                if (line.StartsWith("<<", StringComparison.Ordinal) && line.EndsWith(">>", StringComparison.Ordinal))
                {
                    if (block.Length < 8192) block.AppendLine(line[2..^2]);
                    continue;
                }
                if (Regex.Match(line, @"(?:^|\s)#line:([^\s]+)").Groups[1].Value == id)
                    return $"{Path.GetFileName(path)} · {row}행\n" + (block.Length > 0 ? block.ToString().TrimEnd() : "이 줄에 추가한 명령 없음");
                if (line.Length != 0) block.Clear();
            }
        }
        return "해당 대사의 재생본 위치를 찾을 수 없습니다.";
    }

    public async Task<string> LocateStage(PlayerReading reading)
    {
        const string role = ToolsFile.StagerRole;
        if (!Workspace || !Verified(reading) || Workbench() is not { } bench || bench.Current?.Name != reading.Story)
            return "대사 위치가 바뀌었습니다. 현재 대사를 다시 확인하세요.";
        if (OwnedEditor(role) == null)
        {
            var tool = bench.Tools.FirstOrDefault(t => t.Role == role);
            if (tool?.Path == null || tool.Problem != null) return tool?.Problem ?? "연출할 이야기를 찾을 수 없습니다.";
            var result = LaunchEditor(bench, tool, tool.Path, reading);
            return result.Ok ? $"연출 열기 요청 · {reading.Line}" : result.Reason ?? "연출을 열 수 없습니다.";
        }
        string reply = await ContactEditor(role, "locate", reading);
        if (!Verified(reading)) return "대사 위치가 바뀌었습니다. 다시 확인하세요.";
        if (reply == "completed") return "연출 이동 확인 · " + reading.Line;
        if (reply == "preparing") return "연출 창에서 프로젝트를 확인하고 ‘연출 시작’을 누르세요.";
        if (reply == "busy") return "연출 창에서 입력이나 실시간 미리보기를 마치고 다시 시도하세요.";
        if (reply == "unsupported")
        {
            OwnedEditor(role)?.ShowWindow();
            return $"열린 연출 도구는 줄 이동을 지원하지 않습니다. {reading.Line} 검색 또는 저장 후 닫고 다시 이동하세요.";
        }
        return "연출 이동 미확인 · " + reading.Line;
    }
}
