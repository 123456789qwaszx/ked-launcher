using Avalonia.Controls;
using Kl.Core;
using static Kl.Core.WindowPlan;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    private bool _arranging;
    private Dictionary<string, (IStartedProcess Process, Frame Frame)> _before = [];
    private readonly ContextMenu _plans = new();

    private void PlanOption(string label, Action action)
    {
        var item = new MenuItem { Header = label };
        item.Click += (_, _) => action();
        _plans.Items.Add(item);
    }

    private void ConfigurePlans()
    {
        var button = Add("배치 ˅", () => { });
        BindShortcut(button, "배치");
        button.Click += (_, _) => { LoadPlans(); _plans.Open(button); };
        _plans.Opened += (_, _) => _menuOpen = true;
        _plans.Closed += (_, _) => { _menuOpen = false; _lastHover = Environment.TickCount64; };
        PlanOption("게임 앞으로", () => ArrangeTools(Game));
        PlanOption("집필 · 스토리와 게임", () => ArrangeTools(Write));
        PlanOption("연출 · 게임과 연출", () => ArrangeTools(Stage));
        PlanOption("이전 배치로", () => ArrangeTools(null));
    }

    private WorkArea[] Areas() => Screens.All.OrderByDescending(s => s.IsPrimary).Select(s =>
    {
        var r = s.WorkingArea;
        return new WorkArea(new(r.X, r.Y, r.Width, r.Height), s.Scaling);
    }).ToArray();

    private IStartedProcess? Child(string role) => role == Game
        ? _folder == null ? null : _session.OwnedGame(_folder)
        : _session.OwnedEditor(role);

    private async Task<bool> EnsureTool(string role)
    {
        if (role == Game) return Child(role) != null;
        if (_session.Workbench() is not { } bench || bench.Project.Folder != _folder) return false;
        if (Child(role) == null && !_session.OpenTool(role, expected: bench).Ok) return false;
        return await _session.ContactEditor(role, "hello") == "completed";
    }

    private async void ArrangeTools(string? role)
    {
        if (_arranging) return;
        _arranging = true;
        try
        {
            if (role == Game) { Play(); return; }
            var screens = Areas();
            if (screens.Length == 0 || !OperatingSystem.IsWindows()) { Note("창을 직접 배치하세요."); return; }
            if (role == null)
            {
                if (_before.Count == 0) { Note("되돌릴 배치가 없습니다."); return; }
                await Place(_before.Where(p => p.Value.Process == Child(p.Key))
                    .ToDictionary(p => p.Key, p => p.Value.Frame), false);
                return;
            }
            if (Child(Game) == null) { Note("게임을 먼저 열어 주세요."); return; }
            Note("창 확인 중");
            if (!await EnsureTool(role) || !IsVisible) { Note("연결되지 않은 도구는 직접 배치하세요."); return; }
            var plan = WindowPlan.Arrange(role, screens[0], screens.ElementAtOrDefault(1));
            if (plan.SwitchOnly) Note("화면이 좁습니다. 게임과 도구 버튼으로 전환하세요.");
            else await Place(plan.Windows, true);
            await _session.ContactEditor(role, "focus");
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { Note("창 상태가 변경되었습니다. 이전 배치로 돌아갈 수 있습니다."); }
        finally { _arranging = false; }
    }

    private async Task Place(Dictionary<string, Frame> targets, bool remember)
    {
        var sent = new Dictionary<string, IStartedProcess>();
        var before = new Dictionary<string, (IStartedProcess, Frame)>();
        var screens = Areas();
        foreach (var (role, frame) in targets.ToArray())
        {
            var target = RelativeFrame.Capture(frame, screens).Resolve(role,screens);
            targets[role] = target;
            if (Child(role) is not { } child || WorkspaceWindows.Read(child) is not { } old) continue;
            if (!WorkspaceWindows.Move(child, target)) continue;
            before.Add(role, (child, old));
            sent.Add(role, child);
        }
        if (remember && before.Count > 0) _before = before;
        await Task.Delay(480);
        Note(targets.Count == 0 ? "이전 창이 닫혔습니다." : string.Join(" · ", targets.Select(p =>
            (p.Key switch { Game => "게임", Write => "스토리", Stage => "연출", _ => "리소스" }) +
            (sent.TryGetValue(p.Key, out var child) && child == Child(p.Key) &&
            WorkspaceWindows.Reached(WorkspaceWindows.Read(child), p.Value) ? " 배치됨" : " 직접 확인"))));
    }
}
