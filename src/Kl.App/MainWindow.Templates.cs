using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal TemplateWindow? Templates { get; private set; }

    internal async void ManageTemplates()
    {
        if (_session == null || Templates != null || !CanChangeProject()) return;
        var dialog = Templates = new TemplateWindow(_session);
        await dialog.ShowDialog(this);
        Templates = null;
        if (!IsVisible) return;
        Rebuild();
        if (dialog.UseLegacy) { NewLegacyProject(); return; }
        if (dialog.Created is not { } created) return;
        var read = _session.OpenProject(created.Folder);
        if (read.Project != null) _session.SelectStory(created.Folder, created.Story);
        ShowProject(read, "새 작품을 만들었습니다.");
        if (read.Project != null && created.Play)
            SetStatus(_session.StartGame(created.Folder, created.Story).Message);
    }

    private Control TemplateOffer()
    {
        var open = Look.Paint(new Button { Content = "게임 템플릿" }, ButtonKind.Outline);
        open.Click += (_, _) => ManageTemplates();
        var label = Look.Label("설치한 게임의 견본을 열거나 새 작품을 만듭니다.", Look.Detail, Look.Soft);
        label.TextWrapping = TextWrapping.Wrap;
        return ActionBar(label, open);
    }
}

internal sealed class TemplateWindow : Window
{
    protected override Type StyleKeyOverride => typeof(Window);
    private readonly LauncherSession _session;
    private readonly StackPanel _body = new() { Spacing = 16 };
    private readonly TextBlock _status = Look.Label("", Look.Detail, Look.Soft);
    private readonly TextBlock _description = Look.Label("", Look.Detail, Look.Soft);
    private readonly TextBox _name = Look.PaintBox(new TextBox { Name = "WorkName", PlaceholderText = "새 작품 이름", MaxLength = 80 });
    private readonly TextBox _parent = Look.PaintBox(new TextBox { Name = "ParentFolder", PlaceholderText = "저장할 상위 폴더" });
    private readonly ComboBox _games = Look.PaintCombo(new ComboBox { Name = "Games", HorizontalAlignment = HorizontalAlignment.Stretch });
    private readonly CheckBox _play = new() { Content = "만든 뒤 게임 열기", Foreground = Look.Text, IsChecked = true };
    private readonly Button _sample = Command("견본 플레이");
    private readonly Button _remove = Command("설치 제거", ButtonKind.Text);
    private readonly Button _switch = Command("현재 작품에 이 버전 적용");
    private readonly Button _copy = Command("견본 사본 만들기");
    private readonly Button _create = Command("새 작품 만들기", ButtonKind.Primary);
    private readonly Button _cancel = Command("설치 취소");
    private readonly Button _close = Command("닫기");
    private IReadOnlyList<TemplateEntry> _entries = [];
    private TemplateEntry? Chosen => _games.SelectedIndex is var i && i >= 0 && i < _entries.Count ? _entries[i] : null;
    private CancellationTokenSource? _install;
    private bool _busy;
    internal bool UseLegacy { get; private set; }
    internal (string Folder, string Story, bool Play)? Created { get; private set; }

    private static Button Command(string label, ButtonKind kind = ButtonKind.Outline) =>
        Look.Paint(new Button { Content = label, Margin = new Thickness(0, 0, 8, 4) }, kind);

    private static WrapPanel Row(params Control[] items)
    {
        var row = new WrapPanel();
        foreach (var item in items) row.Children.Add(item);
        return row;
    }

    internal TemplateWindow(LauncherSession session)
    {
        _session = session;
        Title = "게임 템플릿";
        Width = 640; Height = 690; MinWidth = 400; MinHeight = 420;
        Background = Look.Body;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _status.TextWrapping = _description.TextWrapping = TextWrapping.Wrap;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _cancel.IsVisible = false;
        _cancel.Click += (_, _) => _install?.Cancel();
        _close.Click += (_, _) => Close();
        _close.IsCancel = true;
        Closing += (_, e) => e.Cancel = _busy;
        var buttons = Row(_cancel, _close);
        DockPanel.SetDock(buttons, Dock.Right);
        var footer = new DockPanel { Margin = new Thickness(0, 16, 0, 0), Children = { buttons, _status } };
        DockPanel.SetDock(footer, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(24), Children = { footer, new ScrollViewer { Content = _body } } };

        _body.Children.Add(Look.Label(Title, 24, Look.Text, FontWeight.Bold));
        var addFolder = Command("폴더 가져오기");
        var addZip = Command("ZIP 가져오기");
        addFolder.Click += async (_, _) => await Pick(true);
        addZip.Click += async (_, _) => await Pick(false);
        var legacy = Command("기존 Player로 만들기", ButtonKind.Text);
        legacy.Click += (_, _) => { UseLegacy = true; Close(); };
        _body.Children.Add(Row(addFolder, addZip, legacy));
        var trust = Look.Label("직접 신뢰하는 제작자의 게임만 설치하세요. 설치할 때 파일과 버전을 확인합니다.", Look.Detail, Look.Dim);
        trust.TextWrapping = TextWrapping.Wrap;
        _body.Children.Add(trust);

        var form = new StackPanel { Spacing = 10, Margin = new Thickness(16) };
        form.Children.Add(Look.Label("작품 이름", Look.BodySize, Look.Text, FontWeight.SemiBold));
        form.Children.Add(_name);
        form.Children.Add(Look.Label("게임과 버전", Look.BodySize, Look.Text, FontWeight.SemiBold));
        form.Children.Add(_games);
        form.Children.Add(_description);
        form.Children.Add(Row(_sample, _switch, _remove));
        var browse = Command("찾아보기");
        DockPanel.SetDock(browse, Dock.Right);
        browse.Margin = new Thickness(8, 0, 0, 0);
        browse.Click += async (_, _) => await Pick(true, true);
        form.Children.Add(Look.Label("저장 위치", Look.BodySize, Look.Text, FontWeight.SemiBold));
        form.Children.Add(new DockPanel { Children = { browse, _parent } });
        form.Children.Add(_play);
        form.Children.Add(Row(_create, _copy));
        _body.Children.Add(Look.Frame(form, Look.Panel));
        _parent.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        _games.SelectionChanged += (_, _) => Explain();
        _create.Click += async (_, _) => await Create(false);
        _copy.Click += async (_, _) => await Create(true);
        _sample.Click += (_, _) =>
        {
            if (Chosen?.Package is { } game) _status.Text = session.PlayTemplateSample(game).Message;
        };
        _switch.Click += (_, _) =>
        {
            if (session.Project()?.Project is not { } project || Chosen?.Package is not { } game) return;
            _status.Text = session.ChangeTemplateVersion(project, session.SelectedPlayer(project), game) ?? "이 작품의 버전을 변경했습니다.";
            Explain();
        };
        _remove.Click += (_, _) =>
        {
            if (Chosen is not { } item) return;
            if (_remove.Content is not "제거 확인")
            {
                _remove.Content = "제거 확인";
                _status.Text = "이 판을 쓰는 작품은 다시 설치할 때까지 실행할 수 없습니다. 작품 파일은 유지됩니다.";
                return;
            }
            _status.Text = session.RemoveTemplate(item.Id, item.Version) ?? "설치한 판을 제거했습니다.";
            Reload();
        };
        Reload();
    }

    private void Reload(string? fingerprint = null)
    {
        _entries = _session.TemplateList();
        _games.ItemsSource = _entries.Select(e => e.Package?.Label ?? $"{e.Id} {e.Version} · 확인 필요").ToArray();
        if (fingerprint == null && _session.Project()?.Project is { } current)
            fingerprint = _session.SelectedPlayer(current).Binding?.Fingerprint;
        _games.SelectedIndex = _entries.Count == 0 ? -1 :
            Math.Max(0, _entries.ToList().FindIndex(e => e.Package?.Fingerprint == fingerprint));
        Explain();
    }

    private void Explain()
    {
        var item = Chosen;
        var game = item?.Package;
        var project = _session.Project()?.Project;
        var pin = project == null ? null : _session.SelectedPlayer(project);
        _remove.Content = "설치 제거";
        _games.IsEnabled = item != null;
        _sample.IsEnabled = _copy.IsEnabled = _create.IsEnabled = game != null;
        _remove.IsVisible = item is { Id.Length: > 0 };
        _switch.IsVisible = game != null && pin?.Binding is { } b && b.TemplateId == item?.Id && b.Version != item.Version;
        string info = game == null ? item?.Problem ?? "먼저 게임 폴더나 ZIP을 가져오세요." :
            game.Manifest.Features.Contains("schedule") ? "장소와 일정을 선택해 하루를 보냅니다." : "대사와 선택지로 이야기를 진행합니다.";
        if (pin?.Binding != null || pin?.Problem != null)
            info += $"\n현재 작품 · {project!.Name}  /  " + (pin.Package?.Label ?? pin.Problem);
        if (pin?.Problem != null)
            info += "\n작품 폴더에서 원고를 읽기 전용으로 확인할 수 있습니다.";
        if (pin?.Binding != null && item != null && pin.Binding.TemplateId != item.Id)
            info += "\n게임 규칙이 다릅니다. 아래에서 별도 작품을 만드세요.";
        _description.Text = info;
    }

    private void Busy(bool busy)
    {
        _busy = busy;
        _body.IsEnabled = _close.IsEnabled = !busy;
        _cancel.IsVisible = busy && _install != null;
    }

    private async Task Pick(bool folder, bool destination = false)
    {
        try
        {
            string? source = folder
                ? (await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                    { Title = destination ? "작품을 저장할 상위 폴더" : "ked-template.json이 있는 폴더" })).FirstOrDefault()?.TryGetLocalPath()
                : (await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    { Title = "게임 ZIP", FileTypeFilter = [new FilePickerFileType("ZIP") { Patterns = ["*.zip"] }] })).FirstOrDefault()?.TryGetLocalPath();
            if (source == null) return;
            if (destination) _parent.Text = source;
            else await Import(source);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        { _status.Text = e.Message; }
    }

    internal async Task Import(string path)
    {
        if (_busy) return;
        using var cancel = _install = new CancellationTokenSource();
        Busy(true);
        _status.Text = "게임 파일과 견본을 확인하고 있습니다…";
        try
        {
            var result = await Task.Run(() => _session.InstallTemplate(path, cancellation: cancel.Token));
            _status.Text = result.Problem ?? $"{result.Package!.Label} 설치 완료";
            Reload(result.Package?.Fingerprint);
        }
        finally { _install = null; Busy(false); }
    }

    private async Task Create(bool fromSample)
    {
        if (_busy || Chosen?.Package is not { } game) return;
        if (_session.Project()?.Project is { } current && _session.WorkspaceInUse(current.Folder))
        {
            _status.Text = "작업 중인 게임과 편집기를 닫은 뒤 새 작품을 만드세요.";
            return;
        }
        string parent = _parent.Text?.Trim() ?? "", name = _name.Text?.Trim() ?? "";
        Busy(true);
        _status.Text = "작품 사본을 확인하고 있습니다…";
        ProjectRead read;
        try { read = await Task.Run(() => _session.CreateTemplateProject(game, parent, name, fromSample)); }
        finally { Busy(false); }
        if (read.Project == null) { _status.Text = read.Problem; return; }
        Created = (read.Project.Folder, game.Manifest.Story, _play.IsChecked == true);
        Close();
    }
}
