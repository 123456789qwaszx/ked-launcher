using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Kl.Core;
using static Kl.Core.WindowPlan;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    private static string LayoutFile => Path.Combine(WorkspaceStart.Local, "layouts.json");
    private string? _restoreFolder;
    private string _lastRole = Game;
    private static readonly string[] Roles = [Game, Write, Stage, ToolsFile.AssetsRole];

    private void TrackFocus(nint foreground)
    {
        if (foreground != 0)
            foreach (var role in Roles)
                if (Child(role)?.Handle == foreground) _lastRole = role;
        if (_restoreFolder == null) return;
        if (_folder != _restoreFolder || _state is GameState.Closed or GameState.Unknown)
        { _restoreFolder = null; return; }
        if (_state != GameState.Running || Child(Game)?.Handle is null or 0) return;
        _restoreFolder = null;
        ReadBook(book =>
        {
            if (book.Startup.TryGetValue(LayoutBook.Project(_folder!), out var name) &&
                book.Presets.TryGetValue(name, out var preset)) _ = RestorePreset(preset);
        });
    }

    private void ReadBook(Action<LayoutBook> run)
    {
        try { run(LayoutBook.Load(LayoutFile)); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or
            System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException)
        { Note("PC 배치를 확인하세요. 설정 파일을 변경하지 않았습니다."); }
    }

    private async void ConfirmPresetChange(string name, bool delete)
    {
        var prompt = new Window { Title = "작업 공간", Width = 360, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, CanResize = false };
        var cancel = new Button { Content = "취소", IsCancel = true };
        var yes = new Button { Content = delete ? "삭제" : "덮어쓰기" };
        cancel.Click += (_, _) => prompt.Close(false);
        yes.Click += (_, _) => prompt.Close(true);
        prompt.Content = new StackPanel { Margin = new Thickness(20), Spacing = 12, Children =
        {
            new TextBlock { Text = $"‘{name}’ 배치를 " + (delete ? "삭제할까요?" : "현재 창 위치로 덮어쓸까요?"),
                TextWrapping = Avalonia.Media.TextWrapping.Wrap },
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { cancel, yes } }
        } };
        if (!await prompt.ShowDialog<bool>(this)) return;
        if (delete) ReadBook(b => { b.Rename(name, null); b.Save(LayoutFile); Note("배치 삭제 · " + name); });
        else SavePreset(name, true);
    }

    private async void NamePreset(string? old)
    {
        var name = new TextBox { MaxLength = 32, Text = old ?? "", PlaceholderText = "이 PC에서 사용할 배치 이름" };
        var ok = new Button { Content = "저장", IsDefault = true };
        var prompt = new Window { Title = "작업 공간", Width = 320, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false,
            Content = new StackPanel { Margin = new Thickness(16), Spacing = 10, Children = { name, ok } } };
        ok.Click += (_, _) => prompt.Close(name.Text?.Trim());
        prompt.Opened += (_, _) => { name.Focus(); name.SelectAll(); };
        var value = await prompt.ShowDialog<string?>(this);
        if (string.IsNullOrWhiteSpace(value)) return;
        if (old == null) SavePreset(value,false);
        else ReadBook(b => { b.Rename(old,value); b.Save(LayoutFile); Note("이름 변경 · " + value); });
    }

    private void SavePreset(string name, bool replace) => ReadBook(b =>
    {
        if (!replace && b.Presets.ContainsKey(name)) { Note("이미 사용 중인 배치 이름입니다."); return; }
        var screens = Areas();
        if (screens.Length == 0) return;
        var windows = new Dictionary<string,RelativeFrame>();
        foreach (var role in Roles)
            if (Child(role) is { } child && WorkspaceWindows.Read(child) is { } frame)
                windows[role] = RelativeFrame.Capture(frame,screens);
        if (windows.Count == 0) { Note("저장할 일반 창이 없습니다."); return; }
        var size = PixelSize.FromSize(Bounds.Size,RenderScaling);
        var bar = RelativeFrame.Capture(new(Position.X,Position.Y,size.Width,size.Height),screens);
        b.Presets[name] = new(windows,windows.ContainsKey(_lastRole) ? _lastRole : windows.Keys.First(),
            _pin.ToString(),_commands.Orientation == Orientation.Vertical,false,bar);
        b.Save(LayoutFile);
        Note($"PC 배치 저장 · {name} · 일반 창 {windows.Count}개");
    });

    private async Task RestorePreset(LayoutPreset preset)
    {
        if (_arranging || !OperatingSystem.IsWindows()) return;
        _arranging = true;
        try
        {
            var folder = _folder;
            var targets = new Dictionary<string,Frame>();
            var skipped = new List<string>();
            foreach (var role in preset.Windows.Keys)
            {
                if (!await EnsureTool(role)) skipped.Add(role);
                if (!IsVisible || _folder != folder) return;
            }
            var areas = Areas();
            if (areas.Length == 0) return;
            foreach (var (role,frame) in preset.Windows)
                if (!skipped.Contains(role)) targets[role] = frame.Resolve(role,areas);
            if (Enum.TryParse<Pin>(preset.Pin,out var pin)) _pin = pin;
            // 이전 프리셋의 AutoFold 필드는 호환을 위해 읽되 적용하지 않는다.
            if (preset.Vertical != (_commands.Orientation == Orientation.Vertical)) Flip();
            var bar = preset.Bar.Resolve("bar",areas);
            Position = new PixelPoint(bar.X,bar.Y);
            Dispatcher.UIThread.Post(() => PositionBar(false));
            await Place(targets);
            if (skipped.Count > 0) Note(_note.Text + " · 연결 확인 " + string.Join(", ",skipped));
            if (SettingsWindow == null && targets.ContainsKey(preset.Focus))
            {
                if (preset.Focus == Game && folder != null) _session.ShowGame(folder);
                else await _session.ContactEditor(preset.Focus,"focus");
            }
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { Note("배치가 중단되었습니다. 창 상태를 확인하세요."); }
        finally { _arranging = false; }
    }
}
