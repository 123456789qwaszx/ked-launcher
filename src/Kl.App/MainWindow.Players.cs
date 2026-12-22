using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal PlayerDialog? Players { get; private set; }

    private async void OpenPlayers(ProjectView project, PlayerTemplate? focus = null)
    {
        if (Players != null || _session == null) return;
        if (_session.SelectedPlayer(project).RequiresTemplate) { ManageTemplates(true); return; }
        Players = new PlayerDialog(_session, project, focus);
        var message = await Players.ShowDialog<string?>(this);
        Players = null;
        if (IsVisible && _screen == Screen.Workbench)
        {
            Rebuild();
            if (message != null) SetStatus(message);
        }
    }

    private async void ConnectTemplate(PlayerTemplate template)
    {
        if (await PlayerDialog.Pick(this, message => SetStatus(message)) is not { } path) return;
        var message = _session!.ConnectPlayer(template, path) ?? $"{template.Label} 연결 완료";
        Rebuild();
        SetStatus(message);
    }
}

internal sealed class PlayerDialog : Window
{
    protected override Type StyleKeyOverride => typeof(Window);
    internal CardView Actions { get; } = new("players");
    internal List<CardView> Rows { get; } = [];
    private readonly StackPanel _list = new() { Spacing = 12 };
    private readonly TextBlock _notice;
    private readonly LauncherSession _session;
    private readonly ProjectView _project;
    private readonly PlayerSelection _current;

    internal static async Task<string?> Pick(Window owner, Action<string> showError)
    {
        try
        {
            if (!owner.StorageProvider.CanOpen) throw new NotSupportedException("실행 파일 선택을 지원하지 않습니다.");
            var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "직접 확인한 Player 실행 파일 연결",
                FileTypeFilter = [new FilePickerFileType("Player") { Patterns = ["*.exe"] }]
            });
            return files.FirstOrDefault()?.TryGetLocalPath();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            showError(e.Message);
            return null;
        }
    }

    internal PlayerDialog(LauncherSession session, ProjectView project, PlayerTemplate? focus = null)
    {
        _session = session;
        _project = project;
        _current = session.SelectedPlayer(project);
        Title = "Player 템플릿";
        Width = 730; Height = 600; MinWidth = 560; MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Look.Body;
        var page = new DockPanel { Margin = new Thickness(22) };
        Content = page;
        var top = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 16) };
        top.Children.Add(Actions.AddLine($"{Title} · {project.Name}", Look.SectionTitle, Look.Text, FontWeight.Bold));
        top.Children.Add(Actions.AddLine("현재 선택   " + (_current.Problem ?? _current.Template?.Label ?? "런처 기본 Player"),
            Look.BodySize, _current.Problem == null ? Look.LinkText : Look.TodoText));
        top.Children.Add(Actions.AddLine("이 작품의 모든 이야기에서 사용할 Player를 고릅니다. 다른 작품의 설정은 유지됩니다.", Look.Detail, Look.Soft));
        DockPanel.SetDock(top, Dock.Top);
        page.Children.Add(top);
        var bottom = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        var close = Actions.AddButton("닫기", () => Close());
        DockPanel.SetDock(close, Dock.Right);
        bottom.Children.Add(close);
        _notice = Actions.AddLine("", Look.Detail, Look.TodoText);
        bottom.Children.Add(_notice);
        DockPanel.SetDock(bottom, Dock.Bottom);
        page.Children.Add(bottom);
        page.Children.Add(new ScrollViewer { Content = _list });
        _list.Children.Add(Actions.AddButton("런처 기본값 사용", () => Choose(null)));
        LoadChoices(focus);
        AddRegistration();
    }

    private void Choose(PlayerTemplate? template)
    {
        if (_session.SelectPlayer(_project, _current, template) is { } error) _notice.Text = error;
        else Close($"{template?.Label ?? "기본 Player"}로 재생합니다.");
    }

    internal static string Features(PlayerTemplate template)
    {
        var status = new PlayerStatus(template, template.Label, null);
        string Info(PlayerFeature feature) => status.Support(feature) switch
        {
            FeatureSupport.Supported => "지원",
            FeatureSupport.Unsupported => "미지원",
            _ => "미확인"
        };
        return $"인물 확인 {Info(PlayerFeature.Stand)}  ·  줄 미리보기 {Info(PlayerFeature.PreviewLine)}";
    }

    private void LoadChoices(PlayerTemplate? focus)
    {
        var choices = _session.ProjectPlayers(_project);
        foreach (var problem in choices.Problems) _list.Children.Add(Actions.AddLine(problem, Look.Detail, Look.TodoText));
        if (choices.Items.Count == 0)
            _list.Children.Add(Actions.AddLine("도구 관리에서 Player를 설치하거나 보관함에서 Player 명세를 작품에 꺼내세요.", Look.Detail, Look.Soft));
        foreach (var (template, problem) in choices.Items.OrderByDescending(item => item.Template == focus))
        {
            var row = new CardView(template.Unit.Target);
            Rows.Add(row);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var line = row.AddLine(problem ?? $"프로젝트 {template.ProjectVersion} 호환", Look.Detail, problem == null ? Look.Soft : Look.TodoText);
            string features = Features(template);
            bool active = _session.PlaybackStatus(_project).Template == template;
            var apply = row.AddButton("사용", () => Choose(template), ButtonKind.Primary);
            apply.IsEnabled = problem == null;
            if (template.Id == PlayerTemplate.BuiltIn)
                buttons.Children.Add(row.AddButton("보관함에 담기", () =>
                    _notice.Text = _session.StorePlayer(template).Problem ?? "Player 명세를 보관함에 담았습니다."));
            else
                buttons.Children.Add(row.AddButton("파일 연결", async () =>
                {
                    if (await Pick(this, message => _notice.Text = message) is not { } path) return;
                    var issue = _session.ConnectPlayer(template, path) ?? _session.PlayerProblem(template, _project.Player);
                    line.Text = issue ?? "연결 완료";
                    apply.IsEnabled = issue == null;
                }));
            buttons.Children.Add(apply);
            DockPanel.SetDock(buttons, Dock.Right);
            row.Root = Look.Frame(new DockPanel
            {
                Margin = new Thickness(12),
                Children = { buttons, new StackPanel { Spacing = 4, Children = {
                    row.AddLine((active ? "선택됨 · " : "") + template.Label, Look.BodySize, Look.Text, FontWeight.SemiBold), line,
                    row.AddLine(features, Look.Detail, Look.Soft) } } }
            }, Look.Panel);
            _list.Children.Add(row.Root);
        }
    }

    private void AddRegistration()
    {
        _list.Children.Add(Actions.AddLine("외부 Player 등록", Look.BodySize, Look.Text, FontWeight.SemiBold));
        _list.Children.Add(Actions.AddLine("KED 실행 규약을 지원하는 신뢰할 수 있는 빌드만 연결하세요. 보관함에는 명세만 저장됩니다. 등록 후 보관함에서 이 작품에 꺼내세요.", Look.Detail, Look.Soft));
        var id = Look.PaintBox(new TextBox { PlaceholderText = "예) studio-player", MaxLength = 48 });
        var version = Look.PaintBox(new TextBox { PlaceholderText = "예) 1.0.0", MaxLength = 32 });
        var api = Look.PaintBox(new TextBox { PlaceholderText = "예) 0.6", MaxLength = 22 });
        foreach (var (label, input) in new[] { ("ID · 영문 소문자, 숫자, - 또는 _", id), ("Player 버전", version), ("지원하는 KED 프로젝트 버전", api) })
        {
            var name = Actions.AddLine(label, Look.Detail, Look.Soft);
            name.Width = 228;
            DockPanel.SetDock(name, Dock.Left);
            _list.Children.Add(new DockPanel { Children = { name, input } });
        }
        _list.Children.Add(Actions.AddButton("실행 파일 선택 후 보관함에 등록…", async () =>
        {
            if (await Pick(this, message => _notice.Text = message) is not { } path) return;
            var result = _session.RegisterPlayer(id.Text?.Trim() ?? "", version.Text?.Trim() ?? "", api.Text?.Trim() ?? "", path);
            _notice.Text = result.Problem ?? "등록 완료 · 보관함에서 사용할 프로젝트로 꺼내세요.";
        }));
    }
}
