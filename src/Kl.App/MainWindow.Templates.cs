using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal TemplateWindow? Templates { get; private set; }

    internal CardView TemplateHead { get; private set; } = new("templates");
    internal List<CardView> TemplateRows { get; } = [];

    internal async void ManageTemplates(bool forCurrent = false, InstalledTemplate? create = null,
        bool install = false, string? family = null, UserRelease? release = null, bool newProject = false)
    {
        if (_session == null || Templates != null || !CanChangeProject()) return;
        var dialog = Templates = new TemplateWindow(_session, forCurrent, create, install, family, release, newProject);
        await dialog.ShowDialog(this);
        Templates = null;
        if (!IsVisible) return;
        if (dialog.BrowseCatalog)
        {
            ShowTemplateList(false);
            return;
        }
        if (dialog.Installed is { } installed)
        {
            SelectTemplate(installed.Manifest.TemplateId, installed.Fingerprint);
            SetStatus($"{installed.Label} 설치 완료");
            return;
        }
        if (dialog.Created is not { } created)
        {
            Rebuild();
            return;
        }
        var read = _session.OpenProject(created);
        if (_launcher && read.Project is { } project)
        {
            _search.Text = "";
            _selectedFolder = project.Folder;
            Navigate(Screen.Projects);
            _selectedRow?.Root.BringIntoView();
            SetStatus($"{project.Name} 프로젝트를 만들었습니다.");
            return;
        }
        ShowProject(read, "새 프로젝트를 만들었습니다.");
    }

    private Control BoundGame(WorkbenchView bench, PlayerSelection choice)
    {
        var session = _session!;
        var folder = bench.Project.Folder;
        var head = _workbenchHead;
        var actions = Across(8);
        var detail = new StackPanel { Spacing = 4 };
        string name = choice.Package?.Label ?? (choice.Binding is { } pin ? pin.Version + " · 설치 확인 필요" : "선택 정보 확인 필요");
        if (LauncherSession.SelectedLayout(folder) is { } applied) name += " · " + applied.Label;
        var title = new DockPanel();
        if (choice.Binding is { } binding)
        {
            var badge = Look.Badge(TemplateLabel.Family(binding.TemplateId));
            DockPanel.SetDock(badge, Dock.Left);
            badge.Margin = new Thickness(0, 0, 10, 0);
            title.Children.Add(badge);
        }
        title.Children.Add(head.AddLine(name, 17, Look.Text, FontWeight.SemiBold));
        detail.Children.Add(title);
        var plan = StartPlan.ForProject(bench.Project, choice);
        bool repair = plan.Action == StartAction.RepairProject;
        var note = head.AddLine(choice.Problem ?? "", Look.Detail, repair ? Look.TodoText : Look.Soft);
        detail.Children.Add(note);
        actions.Children.Add(head.AddButton(repair ? plan.Command : "템플릿 변경", () => ManageTemplates(true)));
        var panel = ActionBar(detail, actions);
        panel.Margin = new Thickness(16, 12);
        var card = Look.Frame(panel, repair ? Look.TodoPanel : Look.Panel);
        if (choice.Package is not { } game) return card;

        var open = Look.Paint(new Button { Content = "게임 열기", MinWidth = 100 }, ButtonKind.Primary);
        bool ready = bench.Current is { HasGame: true };
        bool returning = false;
        head.Track("게임 열기", open, () =>
        {
            if (session.Project()?.Project?.Folder != folder) return;
            if (Remote?.Root == folder) { GameRemote(returning ? folder : null); return; }
            var result = session.EnterGame(returnTo: returning ? folder : null);
            SetStatus(result.State == GameState.Starting ? "" : result.Note);
            Refresh();
        });
        actions.Children.Add(open);
        void Refresh()
        {
            var state = Remote?.Root == folder && Enum.TryParse<GameState>(Remote.Game,out var remoteState)
                ? remoteState : session.InspectGame(folder);
            returning = state != GameState.Closed;
            open.Content = returning ? "게임으로" : "게임 열기";
            open.IsEnabled = state == GameState.Running || state == GameState.Closed && ready;
            note.Text = state != GameState.Closed ? session.PositionLabel(state).Label :
                ready ? TemplateLabel.Description(game) : "재생 데이터를 확인하세요.";
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) => Refresh();
        card.Loaded += (_, _) => timer.Start();
        card.Unloaded += (_, _) => timer.Stop();
        Refresh();
        return card;
    }

    private Control TemplateOffer()
    {
        var open = Look.Paint(new Button { Content = "템플릿 보기" }, ButtonKind.Outline);
        open.Click += (_, _) => Navigate(Screen.Templates);
        var label = Look.Label("템플릿을 둘러보고 사용할 템플릿을 추가할 수 있습니다.", Look.Detail, Look.Soft);
        label.TextWrapping = TextWrapping.Wrap;
        return ActionBar(label, open);
    }
}

// 설치 목록에서는 현재 작품을 바꾸지 않는다. 새 사본 만들기, 버전 전환, 제거는 별도 단계다.
internal sealed partial class TemplateWindow : Window
{
    protected override Type StyleKeyOverride => typeof(Window);
    private readonly LauncherSession _session;
    private ProjectView? _project;
    private readonly StackPanel _body = new() { Spacing = 16 };
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _status = Line("", Look.Soft);
    private readonly Button _cancel = Command("설치 취소");
    private readonly Button _close = Command("닫기");
    private readonly TextBox _name = Look.PaintBox(new TextBox { Name = "WorkName", PlaceholderText = "작품 이름", MaxLength = 80 });
    private readonly TextBox _parent = Look.PaintBox(new TextBox { Name = "ParentFolder", PlaceholderText = "저장할 상위 폴더" });
    private readonly StackPanel _form = new() { Spacing = 10 };
    private CancellationTokenSource? _install;
    private bool _busy, _detail;
    private readonly string? _family;
    internal bool BrowseCatalog { get; private set; }
    private readonly Button _submit = Command("만들기", ButtonKind.Primary);
    private UserRelease? _applied;
    private readonly bool _installOnly;
    internal InstalledTemplate? Installed { get; private set; }
    private string? _focus;
    private string? _repair;
    internal string? Created { get; private set; }

    private static TextBlock Line(string text, IBrush brush, double size = Look.Detail, FontWeight weight = FontWeight.Normal)
    {
        var line = Look.Label(text, size, brush, weight);
        line.TextWrapping = TextWrapping.Wrap;
        return line;
    }

    private static Button Command(string label, ButtonKind kind = ButtonKind.Outline, Action? action = null)
    {
        var button = Look.Paint(new Button { Content = label, Margin = new Thickness(0, 0, 8, 4) }, kind);
        if (action != null) button.Click += (_, _) => action();
        return button;
    }

    private static WrapPanel Row(params Control[] items)
    {
        var row = new WrapPanel();
        foreach (var item in items) row.Children.Add(item);
        return row;
    }

    internal TemplateWindow(LauncherSession session, bool forCurrent = false, InstalledTemplate? create = null,
        bool install = false, string? family = null, UserRelease? release = null, bool newProject = false)
    {
        _session = session;
        _family = family;
        newProject |= create != null;
        _installOnly = install;
        _project = forCurrent ? session.Project()?.Project : null;
        Title = newProject ? "새 프로젝트" : install ? "템플릿 가져오기" : "템플릿 관리";
        Width = install ? 510 : newProject ? 590 : 760;
        Height = install ? 280 : newProject ? 540 : 656;
        MinWidth = 400; MinHeight = install ? 245 : 420;
        Background = Look.Body;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _parent.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        AutomationProperties.SetName(_name, "작품 이름");
        AutomationProperties.SetName(_parent, "저장할 상위 폴더");
        _form.Children.Add(Line("작품 이름", Look.Text, Look.BodySize, FontWeight.SemiBold));
        _form.Children.Add(_name);
        var browse = Command("찾아보기");
        DockPanel.SetDock(browse, Dock.Right);
        browse.Margin = new Thickness(8, 0, 0, 0);
        browse.Click += async (_, _) => await Pick(true, true);
        _form.Children.Add(Line("저장 위치", Look.Text, Look.BodySize, FontWeight.SemiBold));
        _form.Children.Add(new DockPanel { Children = { browse, _parent } });
        _cancel.IsVisible = false;
        _cancel.Click += (_, _) => _install?.Cancel();
        _close.Click += (_, _) => Back();
        Closing += (_, e) => e.Cancel = _busy;
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || e.Handled) return;
            e.Handled = true;
            if (_busy) _install?.Cancel();
            else Back();
        };
        _submit.IsVisible = false;
        var buttons = Row(_cancel, _submit, _close);
        DockPanel.SetDock(buttons, Dock.Right);
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.MaxLines = 3;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0), Children = { buttons, _status } };
        DockPanel.SetDock(footer, Dock.Bottom);
        _scroll = new ScrollViewer { Content = _body };
        Content = new DockPanel { Margin = new Thickness(22), Children = { footer, _scroll } };
        if (newProject) Creation(create, release);
        else if (install) InstallPage();
        else Library();
    }

    private void Back()
    {
        if (_detail) Library();
        else Close();
    }

    private void Page(string title, bool detail)
    {
        _detail = detail;
        _close.Content = detail ? "목록으로" : "닫기";
        _body.Children.Clear();
        _scroll.Offset = default;
        Report("");
        _body.Children.Add(Line(title, Look.Text, 23, FontWeight.Bold));
    }

    private void Report(string text, bool error = false)
    {
        _status.Text = text;
        _status.Foreground = error ? Look.Blocked : Look.Soft;
        ToolTip.SetTip(_status, text);
    }

    private void FocusOn(Control control) => Dispatcher.UIThread.Post(() =>
    {
        if (!IsVisible || !control.IsEffectivelyEnabled) return;
        control.Focus();
        control.BringIntoView();
    }, DispatcherPriority.Loaded);

    private void Library(string? message = null, bool error = false)
    {
        var current = _project;
        var selection = current == null ? null : _session.SelectedPlayer(current);
        var pin = selection?.Binding;
        _applied = current == null ? null : LauncherSession.SelectedLayout(current.Folder);
        bool repairing = selection?.Problem != null;
        var entries = _session.TemplateList(refresh: false).Where(e =>
            (_family == null || e.Id == _family) && (pin == null || e.Id.Length == 0 ||
            e.Id == pin.TemplateId && (!repairing || e.Version == pin.Version))).ToList();
        Page(repairing ? "설치 복구" : current != null ? "템플릿 변경" : "설치 관리", false);
        _repair = null;
        if (current != null && selection?.RequiresTemplate == true)
        {
            _body.Children.Add(Line($"현재 작품 · {current.Name}", Look.Soft, 15));
            if (selection.Problem != null)
            {
                var summary = new StackPanel { Margin = new Thickness(14, 10), Spacing = 6 };
                summary.Children.Add(Line(pin == null ? "작품 백업에서 선택 정보 복구" : TemplateLabel.Missing(pin) + " · 설치 확인 필요",
                    Look.TodoText, 16, FontWeight.SemiBold));
                if (pin != null)
                {
                    _repair = pin.Fingerprint;
                    summary.Children.Add(Line("원래 설치 폴더나 ZIP을 가져오세요. 작품에 기록된 지문과 대조합니다.", Look.Text));
                }
                else summary.Children.Add(Line(selection.Problem, Look.Text));
                summary.Children.Add(Line("작품 폴더에서 원고를 읽기 전용으로 확인할 수 있습니다.", Look.Soft));
                _body.Children.Add(Look.Frame(summary, Look.TodoPanel));
                if (pin == null)
                {
                    Report("작품을 복구한 뒤 다시 열어 주세요.");
                    FocusOn(_close);
                    return;
                }
            }
        }

        var folder = Command(_repair == null ? "폴더 가져오기" : "폴더로 복구");
        var zip = Command(_repair == null ? "ZIP 가져오기" : "ZIP으로 복구");
        folder.Click += async (_, _) => await Pick(true);
        zip.Click += async (_, _) => await Pick(false);
        var add = new StackPanel { Spacing = 4 };
        if (current == null) add.Children.Add(Line("템플릿 가져오기", Look.Text, 15, FontWeight.SemiBold));
        add.Children.Add(Row(folder, zip));
        add.Children.Add(Line(_repair == null ? "신뢰하는 제작자가 제공한 템플릿만 설치하세요." :
            "복구 중에는 같은 게임의 원래 버전만 설치할 수 있습니다.", Look.Dim));
        Control? focus = _repair == null ? null : folder;
        if (_repair != null && current != null && _session.CanRestoreBundled(current.Template))
        {
            var restore = Command("동봉본으로 복구", ButtonKind.Primary);
            restore.Click += async (_, _) => await InstallAsync(token => _session.RestoreBundledAsync(current.Template, token));
            add.Children.Insert(0, restore);
            focus = restore;
        }
        if (_repair != null) _body.Children.Add(add);
        if (entries.Count > 0)
        {
            var list = new StackPanel { Spacing = 10 };
            list.Children.Add(Line("설치한 버전", Look.Soft, 13, FontWeight.SemiBold));
            foreach (var entry in entries.OrderByDescending(e => pin != null && pin.Version == e.Version)
                .ThenByDescending(e => e.Package != null))
            {
                list.Children.Add(GameCard(entry, selection, ref focus));
            }
            _body.Children.Add(list);
        }
        if (_repair == null && current == null) _body.Children.Add(add);
        Report(message ?? (current == null ? "버전을 제거하려면 게임과 편집기를 먼저 닫으세요." :
            "선택한 버전은 이 작품에만 적용됩니다."), error);
        FocusOn(focus ?? (current == null ? folder : _close));
    }

    private Control GameCard(TemplateEntry entry, PlayerSelection? selection, ref Control? focus)
    {
        var pin = selection?.Binding;
        var game = entry.Package;
        bool active = _applied == null && selection?.Package != null && selection.Package.Fingerprint == game?.Fingerprint;
        var card = new StackPanel { Margin = new Thickness(15, 12), Spacing = 9 };
        string label = game?.Label ?? $"{entry.Id} {entry.Version} · 설치 확인 필요";
        var title = new DockPanel();
        if (entry.Id.Length > 0)
        {
            var badge = Look.Badge(TemplateLabel.Family(entry.Id));
            DockPanel.SetDock(badge, Dock.Left);
            badge.Margin = new Thickness(0, 0, 10, 0);
            title.Children.Add(badge);
        }
        title.Children.Add(Line(label, Look.Text, 17, FontWeight.SemiBold));
        card.Children.Add(title);
        if (active) card.Children.Add(Line("이 작품에 적용 중", Look.OkText, 13, FontWeight.SemiBold));
        if (game == null) card.Children.Add(Line(entry.Problem!, Look.TodoText));
        else if (pin == null) card.Children.Add(Line(TemplateLabel.Description(game), Look.Soft));
        else if (pin.Version == entry.Version && pin.Fingerprint != game.Fingerprint)
            card.Children.Add(Line("작품에 기록된 지문과 다릅니다. 이 버전을 제거한 뒤 원래 설치본으로 복구하세요.", Look.TodoText));

        var actions = Row();
        if (game != null && selection?.Problem == null && pin != null && (pin.Version != entry.Version || _applied != null))
        {
            actions.Children.Add(Command(_applied != null && pin.Version == entry.Version ? "원본으로 복원" : "현재 작품에 이 버전 적용", ButtonKind.Outline, () =>
                Confirm("버전 변경", $"‘{_project!.Name}’에 사용할 버전을 변경합니다.\n{_applied?.Label ?? pin.Version} → {game.Label} 원본\n다른 작품은 그대로 유지됩니다.",
                    "버전 변경 확인", () => _session.ChangeTemplateVersion(_project, selection!, game), game.Fingerprint)));
        }
        if (_project == null && entry.Id.Length > 0)
        {
            var remove = Command("설치 제거", ButtonKind.Text, () =>
                Confirm("설치 제거", $"{label} 설치를 제거합니다. 이 버전을 쓰는 모든 작품은 다시 설치할 때까지 실행할 수 없습니다. 작품 파일은 유지됩니다.",
                    "제거 확인", () => _session.RemoveTemplate(entry.Id, entry.Version), game?.Fingerprint, ButtonKind.Danger));
            AutomationProperties.SetName(remove, label + " 설치 제거");
            actions.Children.Add(remove);
            if (_focus != null && _focus == game?.Fingerprint) focus = remove;
        }
        card.Children.Add(actions);
        if (game != null && selection is { Problem: null, Binding: not null } && _project != null)
        {
            foreach (var item in _session.UserTemplates().Where(t => t.Uses(game)))
            foreach (var release in _session.Releases(item))
            {
                if (_applied == release)
                    card.Children.Add(Line(release.Label + " · 이 작품에 적용 중", Look.OkText));
                else
                    card.Children.Add(Command(release.Label + " 적용…", ButtonKind.Outline, () =>
                        Confirm("템플릿 변경", $"{_project.Name}에 {release.Label} 화면을 적용합니다. 다른 작품은 그대로 유지됩니다.",
                            "적용 확인", () => _session.ChangeTemplateVersion(_project, selection, game, release), game.Fingerprint)));
            }
        }
        return Look.Frame(card, active ? Look.Selected : Look.Panel);
    }

    private void Confirm(string title, string detail, string label, Func<string?> apply, string? fingerprint,
        ButtonKind kind = ButtonKind.Primary)
    {
        _focus = fingerprint;
        Page(title, true);
        _body.Children.Add(Line(detail, Look.Text, 15));
        var confirm = Command(label, kind, () =>
        {
            string? problem = apply();
            if (problem == null)
            {
                _focus = null;
                if (_project != null) _project = KedProject.Read(_project.Folder).Project ?? _project;
            }
            Library(problem ?? $"{title} 완료", problem != null);
        });
        _body.Children.Add(confirm);
        FocusOn(_close);
    }

    private void InstallPage()
    {
        Page(_family == null ? "템플릿 가져오기" : TemplateLabel.Family(_family) + " 가져오기", false);
        _body.Children.Add(Line("신뢰하는 제작자의 ZIP이나 폴더를 선택하세요. 런처의 templates 폴더에 복사합니다.", Look.Soft));
        var folder = Command("폴더 가져오기");
        var zip = Command("ZIP 가져오기");
        folder.Click += async (_, _) => await Pick(true);
        zip.Click += async (_, _) => await Pick(false);
        _body.Children.Add(Row(folder, zip));
        FocusOn(folder);
    }

    private void Busy(bool busy)
    {
        _busy = busy;
        _body.IsEnabled = _submit.IsEnabled = _close.IsEnabled = !busy;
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
                    { Title = "템플릿 ZIP", FileTypeFilter = [new FilePickerFileType("ZIP") { Patterns = ["*.zip"] }] })).FirstOrDefault()?.TryGetLocalPath();
            if (source == null) return;
            if (destination) _parent.Text = source;
            else await Import(source);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        { Report(e.Message, true); }
    }

    internal Task Import(string path)
    {
        var id = _family ?? _project?.Template.Id;
        var fingerprint = _repair;
        var version = fingerprint == null ? null : _project?.Template.Version;
        return InstallAsync(token => Task.FromResult(_session.InstallTemplate(path, fingerprint, token, id, version)));
    }

    private async Task InstallAsync(Func<CancellationToken, Task<(InstalledTemplate? Package, string? Problem)>> install)
    {
        if (_busy) return;
        using var cancel = _install = new CancellationTokenSource();
        Busy(true);
        Report("템플릿을 확인하고 있습니다…");
        try
        {
            var result = await Task.Run(() => install(cancel.Token));
            if (_installOnly)
            {
                if (result.Package == null) Report(result.Problem!, true);
                else Installed = result.Package;
                return;
            }
            _focus = result.Package?.Fingerprint;
            string operation = _repair == null ? "설치" : "복구";
            Library(result.Problem ?? $"{result.Package!.Label} {operation} 완료", result.Problem != null);
        }
        finally
        {
            _install = null;
            Busy(false);
            if (Installed != null) Close();
        }
    }

    private async Task Create(InstalledTemplate game, bool fromSample, UserRelease? release)
    {
        if (_busy) return;
        string parent = _parent.Text?.Trim() ?? "", name = _name.Text?.Trim() ?? "";
        if (name.Length == 0 || parent.Length == 0)
        {
            Report(name.Length == 0 ? "작품 이름을 입력하세요." : "저장 위치를 선택하세요.", true);
            FocusOn(name.Length == 0 ? _name : _parent);
            return;
        }
        if (_session.WorkspaceFolder != null || _session.Project()?.Project is { } current && _session.WorkspaceInUse(current.Folder))
        {
            Report("작업 공간과 게임, 편집기를 닫은 뒤 새 작품을 만드세요.", true);
            return;
        }
        Busy(true);
        Report("작품 사본을 확인하고 있습니다…");
        ProjectRead read;
        try { read = await Task.Run(() => _session.CreateTemplateProject(game, parent, name, fromSample, release)); }
        finally { Busy(false); }
        if (read.Project == null) { Report(read.Problem!, true); FocusOn(_name); return; }
        Created = read.Project.Folder;
        Close();
    }
}

internal static class TemplateLabel
{
    public static string Family(string id) => CatalogTemplate.Family(id);
    public static string Missing(TemplateBinding binding) => Family(binding.TemplateId) + " " + binding.Version;

    public static string Description(InstalledTemplate game) => CatalogTemplate.Describe(game).Purpose;
}
