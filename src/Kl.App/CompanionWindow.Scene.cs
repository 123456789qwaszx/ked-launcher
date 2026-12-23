using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    internal Window? SceneWindow { get; private set; }
    private void ShowScene()
    {
        if (SceneWindow != null) { SceneWindow.Activate(); return; }
        var window = SceneWindow = new Window
        {
            Title = "현재 장면", Width = 500, Height = 580, MinWidth = 390, MinHeight = 335,
            Background = Look.Body, WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        var title = Look.Label("", 16, Look.Text, FontWeight.SemiBold);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var open = Look.Paint(new Button { Content = "이 줄 연출 편집" }, ButtonKind.Primary);
        var feedback = Look.Label("", 13, Look.TodoText);
        feedback.TextWrapping = TextWrapping.Wrap;
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12), Children = { open, title } };
        DockPanel.SetDock(open, Dock.Right);
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(feedback, Dock.Bottom);
        var body = new StackPanel { Spacing = 9 };
        TextBlock Section(string name)
        {
            body.Children.Add(Look.Label(name, 13, Look.LinkText, FontWeight.SemiBold));
            var text = Look.Label("", 14, Look.Text);
            text.TextWrapping = TextWrapping.Wrap;
            text.Margin = new Thickness(0, 0, 0, 9);
            body.Children.Add(text);
            return text;
        }
        var assets = Section("Player 표시 · 배경 / BGM");
        var camera = Section("카메라");
        var slots = Section("슬롯 · 인물 / 스프라이트 / 깊이 / 위치");
        var stats = Section("현재 스탯");
        var conditions = Section("조건");
        var commands = Section("재생 대본 · 현재 줄의 연출 명령");
        window.Content = new DockPanel { Margin = new Thickness(18), Children = { header, feedback, new ScrollViewer { Content = body } } };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        SceneInspection? shown = null;
        bool moving = false;
        void RefreshScene()
        {
            var next = _session.InspectScene();
            if (shown?.Reading.Request != next?.Reading.Request || shown?.Reading.Revision != next?.Reading.Revision)
                feedback.Text = "";
            shown = next;
            open.IsEnabled = !moving && next != null;
            title.Text = next == null ? "표시된 대사 대기 중" : $"{next.Reading.Story} · {next.Reading.Line}";
            commands.Text = next?.Source ?? "현재 작품의 대사 위치를 기다립니다.";
            if (next?.Live is not { } frame)
            {
                assets.Text = next == null ? "—" : "실시간 정보 미수신 · Player의 장면 보고가 필요합니다.";
                camera.Text = slots.Text = stats.Text = conditions.Text = "—";
                return;
            }
            assets.Text = $"{frame.Background ?? "없음"}   /   {frame.Bgm ?? "없음"}";
            camera.Text = frame.Camera is { } c ? $"X {c.X}    Y {c.Y}    확대 {c.Zoom}    회전 {c.Roll}°" : "미수신";
            slots.Text = frame.Slots.Length == 0 ? "없음" : string.Join("\n", frame.Slots.Select(s =>
                $"{s.Place} · {s.Slot}    {s.Character} / {s.Sprite}    depth {s.Depth}    ({s.X}, {s.Y})  ×{s.Scale}  {s.Rotation}°{(s.Visible ? "" : " · 숨김")}"));
            stats.Text = frame.Stats.Count == 0 ? "없음" : string.Join("     ", frame.Stats.Select(p => $"{p.Key}  {p.Value}"));
            conditions.Text = frame.Conditions.Count == 0 ? "없음" : string.Join("\n", frame.Conditions.Select(p => $"{(p.Value ? "달성" : "미달성")}    {p.Key}"));
        }
        open.Click += async (_, _) =>
        {
            if (shown == null || moving) return;
            moving = true;
            open.IsEnabled = false;
            var reading = shown.Reading;
            try
            {
                if (_session.Workbench() is { } bench && await PrepareEditor(bench, ToolsFile.StagerRole, window))
                    feedback.Text = await _session.LocateStage(reading);
                else feedback.Text = _note.Text;
            }
            finally { moving = false; RefreshScene(); }
        };
        timer.Tick += (_, _) => RefreshScene();
        window.Closed += (_, _) => { timer.Stop(); SceneWindow = null; };
        RefreshScene();
        window.Show(this);
        timer.Start();
    }
}
