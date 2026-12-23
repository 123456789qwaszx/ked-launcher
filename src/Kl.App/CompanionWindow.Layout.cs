using Avalonia;
using Kl.Core;
using static Kl.Core.WindowPlan;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    private bool _arranging;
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
        if (Child(role) == null && (!await PrepareEditor(bench, role) || !_session.OpenTool(role, expected: bench).Ok)) return false;
        return await _session.ContactEditor(role, "hello") == "completed";
    }

    private enum LayoutMode { Vertical, Horizontal, Dual }

    private WorkArea[] GameAreas()
    {
        var screens = Areas();
        if (screens.Length > 1 && Child(Game) is { } game && WorkspaceWindows.Read(game) is { } frame)
        {
            int active = RelativeFrame.Capture(frame, screens).Screen;
            (screens[0], screens[active]) = (screens[active], screens[0]);
        }
        return screens;
    }

    private WindowPlan Plan(string role, LayoutMode mode, WorkArea[] screens)
    {
        var screen = screens[0];
        if (mode == LayoutMode.Horizontal) return WindowPlan.Arrange(role, screen);
        if (mode == LayoutMode.Dual)
        {
            var (width, height) = Minimum(role);
            if (screens.Length < 2 || !screen.Fits(800, 450) || !screens[1].Fits(width, height))
                return new([], role, true);
            // 집필은 두 번째 인수의 화면에 게임을 두므로 순서를 맞춘다.
            return role == Write ? WindowPlan.Arrange(role, screens[1], screen)
                : WindowPlan.Arrange(role, screen, screens[1]);
        }
        var plan = WindowPlan.Stacked(role, screen);
        if (plan.Windows.TryGetValue(Game, out var game) && ToolbarFits(screen, game))
            plan.Windows[Game] = game with { X = Math.Max(game.X, screen.Area.X + screen.Px(Bounds.Width) + screen.Px(8)) };
        return plan;
    }

    private bool ToolbarFits(WorkArea screen, Frame game) =>
        screen.Px(Bounds.Height) <= game.Height &&
        screen.Px(Bounds.Width) + screen.Px(8) + game.Width <= screen.Area.Width;

    private async Task ArrangeTools(string role, LayoutMode mode)
    {
        if (_arranging) return;
        _arranging = true;
        try
        {
            if (!OperatingSystem.IsWindows()) { Note("창 배치는 Windows에서 사용할 수 있습니다."); return; }
            var game = Child(Game);
            if (game == null) { Note("게임을 먼저 열어 주세요."); return; }
            if (WorkspaceWindows.Read(game) == null) { Note("게임을 일반 창으로 전환한 뒤 배치하세요."); return; }
            var folder = _folder;
            var screens = GameAreas();
            if (screens.Length == 0 || Plan(role, mode, screens).SwitchOnly)
            { Note("화면이 좁습니다. 설정에서 다른 배치를 선택하세요."); return; }
            Note("창 확인 중");
            if (!await EnsureTool(role) || !IsVisible || _folder != folder || game != Child(Game))
            { Note("게임과 편집기의 연결을 확인하세요."); return; }
            if (Child(role) is not { } editor || WorkspaceWindows.Read(editor) == null ||
                WorkspaceWindows.Read(game) == null)
            { Note("게임과 편집기를 일반 창으로 전환한 뒤 배치하세요."); return; }
            if (!screens.SequenceEqual(GameAreas()))
            { Note("화면 구성이 변경되었습니다. 배치를 다시 선택하세요."); return; }
            var plan = Plan(role, mode, screens);
            if (mode == LayoutMode.Vertical && ToolbarFits(screens[0], plan.Windows[Game]))
                Position = new PixelPoint(screens[0].Area.X, screens[0].Area.Y);
            await Place(plan.Windows);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { Note("창 상태가 변경되었습니다. 배치할 창을 확인하세요."); }
        finally { _arranging = false; }
    }

    private async Task ResetLayout()
    {
        if (_arranging) return;
        _arranging = true;
        try
        {
            var screens = Areas();
            if (screens.Length == 0) { Note("모니터를 확인하세요."); return; }
            var targets = new Dictionary<string, Frame>();
            foreach (var role in Roles)
            {
                if (Child(role) is not { } child || WorkspaceWindows.Read(child) is not { } frame) continue;
                var area = screens[RelativeFrame.Capture(frame, screens).Screen];
                targets[role] = ResetFrame(role, area);
            }
            if (targets.Count == 0)
            {
                Note("복구할 창이 없습니다. 런처에서 연 창을 일반 창으로 전환해 주세요.");
                return;
            }
            await Place(targets, reset: true);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { Note("창 상태가 변경되었습니다. 초기화를 다시 시도하세요."); }
        finally { _arranging = false; }
    }

    private async Task Place(Dictionary<string, Frame> targets, bool reset = false)
    {
        var sent = new Dictionary<string, IStartedProcess>();
        var screens = Areas();
        foreach (var (role, frame) in targets.ToArray())
        {
            var target = reset ? frame : RelativeFrame.Capture(frame, screens).Resolve(role,screens);
            targets[role] = target;
            if (Child(role) is not { } child || WorkspaceWindows.Read(child) == null) continue;
            if (!WorkspaceWindows.Move(child, target)) continue;
            sent.Add(role, child);
        }
        await Task.Delay(480);
        Note(targets.Count == 0 ? "배치할 창이 없습니다." : string.Join(" · ", targets.Select(p =>
            (p.Key switch { Game => "게임", Write => "스토리", Stage => "연출", _ => "리소스" }) +
            (sent.TryGetValue(p.Key, out var child) && child == Child(p.Key) &&
            WorkspaceWindows.Reached(WorkspaceWindows.Read(child), p.Value) ? " 배치됨" : " 직접 확인"))));
    }
}
