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

    private Control BuildTemplates()
    {
        var session = _session!;
        var head = TemplateHead = new("templates");
        TemplateRows.Clear();
        var page = new StackPanel { Spacing = 16, Margin = new Thickness(20, 16) };
        var actions = Across(8);
        actions.Children.Add(head.AddButton("설치 관리", () => ManageTemplates()));
        actions.Children.Add(head.AddButton("템플릿 설치…", () => ManageTemplates(install: true)));
        page.Children.Add(ActionBar(head.AddLine("설치한 템플릿", 18, Look.Text, FontWeight.SemiBold), actions));
        var rows = new StackPanel();
        foreach (var entry in session.TemplateList(refresh: false))
        {
            var row = new CardView(entry.Id + "/" + entry.Version);
            TemplateRows.Add(row);
            var title = new StackPanel { Spacing = 4 };
            var commands = Across(6);
            if (entry.Package is { } game)
            {
                title.Children.Add(row.AddLine($"{TemplateLabel.Family(entry.Id)}　{entry.Version}", 15, Look.Text, FontWeight.SemiBold));
                title.Children.Add(Trim(row.AddLine($"견본　{game.Manifest.Name}", Look.Detail, Look.Dim)));
                commands.Children.Add(row.AddButton("견본 실행", async () =>
                {
                    if (_startingSample) return;
                    _startingSample = true;
                    SetStatus("견본을 준비하고 있습니다…");
                    try
                    {
                        var play = await Task.Run(() => session.PlayTemplateSample(game));
                        if (IsVisible) SetStatus(play.Ok ? "견본 실행 중 · 최근 프로젝트는 유지됩니다." : play.Message);
                    }
                    finally { _startingSample = false; }
                }));
                commands.Children.Add(row.AddButton("새 프로젝트…", () => ManageTemplates(create: true, game: game)));
                commands.Children.Add(row.AddButton("버전 관리…", () => ManageTemplates(game: game)));
            }
            else
            {
                title.Children.Add(row.AddLine($"{entry.Id}　{entry.Version} · 설치 확인 필요", 14, Look.TodoText));
                title.Children.Add(Trim(row.AddLine(entry.Problem ?? "", Look.Detail, Look.Soft)));
                commands.Children.Add(row.AddButton("설치 관리", () => ManageTemplates()));
            }
            row.Root = new Border { Child = ActionBar(title, commands), Padding = new Thickness(16, 12),
                BorderBrush = Look.Line, BorderThickness = new Thickness(0, rows.Children.Count == 0 ? 0 : 1, 0, 0) };
            rows.Children.Add(row.Root);
        }
        if (rows.Children.Count == 0)
            rows.Children.Add(new Border { Padding = new Thickness(18), Child = head.AddLine("설치한 템플릿이 없습니다. 폴더 또는 ZIP 파일을 선택하세요.", 14, Look.Soft) });
        page.Children.Add(Look.Frame(rows, Look.Panel));
        return new ScrollViewer { Content = page };
    }

    private bool _startingSample;

    internal async void ManageTemplates(bool forCurrent = false, bool create = false, InstalledTemplate? game = null, bool install = false)
    {
        if (_session == null || Templates != null || !CanChangeProject()) return;
        var dialog = Templates = new TemplateWindow(_session, forCurrent, create);
        if (game != null && create) dialog.Creation(game);
        else if (game != null) dialog.Versions(game);
        else if (install) dialog.InstallPage();
        await dialog.ShowDialog(this);
        Templates = null;
        if (!IsVisible) return;
        if (dialog.Created is not { } created)
        {
            Rebuild();
            return;
        }
        var read = _session.OpenProject(created.Folder);
        PlayResult? launch = null;
        if (read.Project != null)
        {
            bool selected = _session.SelectStory(created.Folder, created.Story);
            if (selected && created.Play) launch = _session.StartGame(created.Folder, created.Story);
        }
        ShowProject(read, "새 작품을 만들었습니다.");
        if (launch is { Ok: false }) SetStatus(launch.Message);
    }

    private Control BoundGame(WorkbenchView bench, PlayerSelection choice)
    {
        var session = _session!;
        var folder = bench.Project.Folder;
        var head = _workbenchHead;
        var actions = Across(8);
        var detail = new StackPanel { Spacing = 4 };
        string name = choice.Package?.Label ?? (choice.Binding is { } pin ? pin.Version + " · 설치 확인 필요" : "선택 정보 확인 필요");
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
        actions.Children.Add(head.AddButton(repair ? plan.Command : "버전 관리", () => ManageTemplates(true)));
        _configure = head.AddButton("화면 설정", () => OpenEditor(bench.Project, choice));
        actions.Children.Add(_configure);
        var panel = ActionBar(detail, actions);
        panel.Margin = new Thickness(16, 12);
        var card = Look.Frame(panel, repair ? Look.TodoPanel : Look.Panel);
        if (choice.Package is not { } game) return card;

        var open = Look.Paint(new Button { Content = "게임 열기", MinWidth = 100 }, ButtonKind.Primary);
        bool ready = bench.Current is { HasGame: true } story && story.Name == game.Manifest.Story;
        bool returning = false;
        head.Track("게임 열기", open, () =>
        {
            if (session.Project()?.Project?.Folder != folder) return;
            var result = session.EnterGame(returnTo: returning ? folder : null);
            SetStatus(result.State == GameState.Starting ? "" : result.Note);
            Refresh();
        });
        actions.Children.Add(open);
        void Refresh()
        {
            var state = session.InspectGame(folder);
            returning = state != GameState.Closed;
            open.Content = returning ? "게임으로" : "게임 열기";
            open.IsEnabled = state == GameState.Running || state == GameState.Closed && ready;
            note.Text = state != GameState.Closed ? session.PositionLabel(state).Label :
                ready ? TemplateLabel.Description(game) : $"‘{game.Manifest.Story}’ 이야기와 재생 데이터를 확인하세요.";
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
        var open = Look.Paint(new Button { Content = "게임 템플릿" }, ButtonKind.Outline);
        open.Click += (_, _) => ManageTemplates();
        var label = Look.Label("게임을 가져오거나 설치한 게임의 견본을 체험할 수 있습니다.", Look.Detail, Look.Soft);
        label.TextWrapping = TextWrapping.Wrap;
        return ActionBar(label, open);
    }
}

// 설치 목록에서는 현재 작품을 바꾸지 않는다. 새 사본 만들기, 버전 전환, 제거는 별도 단계다.
internal sealed partial class TemplateWindow : Window
{
    protected override Type StyleKeyOverride => typeof(Window);
    private readonly LauncherSession _session;
    private readonly ProjectView? _project;
    private readonly StackPanel _body = new() { Spacing = 16 };
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _status = Line("", Look.Soft);
    private readonly Button _cancel = Command("설치 취소");
    private readonly Button _close = Command("닫기");
    private readonly TextBox _name = Look.PaintBox(new TextBox { Name = "WorkName", PlaceholderText = "작품 이름", MaxLength = 80 });
    private readonly TextBox _parent = Look.PaintBox(new TextBox { Name = "ParentFolder", PlaceholderText = "저장할 상위 폴더" });
    private readonly StackPanel _form = new() { Spacing = 10 };
    private readonly CheckBox _play = new() { Content = "만든 뒤 게임 열기", Foreground = Look.Text, IsChecked = true };
    private readonly DispatcherTimer _sampleTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private CancellationTokenSource? _install;
    private bool _busy, _detail, _browse;
    private string? _focus;
    private string? _repair;
    private readonly bool _create;
    internal (string Folder, string Story, bool Play)? Created { get; private set; }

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

    internal TemplateWindow(LauncherSession session, bool forCurrent = false, bool create = false)
    {
        _session = session;
        _create = create;
        _project = forCurrent ? session.Project()?.Project : null;
        Title = "게임 템플릿";
        Width = 760; Height = 656; MinWidth = 400; MinHeight = 420;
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
        _form.Children.Add(_play);
        _cancel.IsVisible = false;
        _cancel.Click += (_, _) => _install?.Cancel();
        _close.Click += (_, _) => Back();
        Closing += (_, e) => e.Cancel = _busy;
        Closed += (_, _) => _sampleTimer.Stop();
        _sampleTimer.Tick += (_, _) => ShowSampleStatus();
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || e.Handled) return;
            e.Handled = true;
            if (_busy) _install?.Cancel();
            else Back();
        };
        var buttons = Row(_cancel, _close);
        DockPanel.SetDock(buttons, Dock.Right);
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.MaxLines = 3;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0), Children = { buttons, _status } };
        DockPanel.SetDock(footer, Dock.Bottom);
        _scroll = new ScrollViewer { Content = _body };
        Content = new DockPanel { Margin = new Thickness(22), Children = { footer, _scroll } };
        Library();
    }

    private void Back()
    {
        if (_detail) Library();
        else if (_browse) { _browse = false; _focus = null; Library(); }
        else Close();
    }

    private void Page(string title, bool detail)
    {
        _sampleTimer.Stop();
        _detail = detail;
        _close.Content = detail ? "목록으로" : _browse ? "버전 관리로" : "닫기";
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
        var current = _browse ? null : _project;
        var selection = current == null ? null : _session.SelectedPlayer(current);
        var pin = selection?.Binding;
        bool repairing = selection?.Problem != null;
        var entries = _session.TemplateList(refresh: false).Where(e => pin == null || e.Id.Length == 0 ||
            e.Id == pin.TemplateId && (!repairing || e.Version == pin.Version)).ToList();
        var library = StartPlan.ForLibrary(entries);
        string title = library.Action == StartAction.ChooseSample && _create ? "새 작품에 사용할 게임 선택" : library.Title;
        Page(current == null ? title : selection?.Problem != null ? "설치 복구" : "버전 관리", false);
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
        if (current == null) add.Children.Add(Line("게임 가져오기", Look.Text, 15, FontWeight.SemiBold));
        add.Children.Add(Row(folder, zip));
        add.Children.Add(Line(_repair == null ? "신뢰하는 제작자가 제공한 게임만 설치하세요." :
            "복구 중에는 같은 게임의 원래 버전만 설치할 수 있습니다.", Look.Dim));
        Control? focus = _repair == null ? null : folder;
        if (_repair != null) _body.Children.Add(add);
        if (entries.Count > 0)
        {
            var list = new StackPanel { Spacing = 10 };
            list.Children.Add(Line(pin == null ? "설치한 게임" : "설치한 버전", Look.Soft, 13, FontWeight.SemiBold));
            foreach (var entry in entries.OrderByDescending(e => pin != null && pin.Version == e.Version)
                .ThenByDescending(e => e.Package != null))
            {
                list.Children.Add(GameCard(entry, selection, ref focus));
            }
            _body.Children.Add(list);
        }
        if (_repair == null) _body.Children.Add(add);
        if (current == null && !_create) _body.Children.Add(Examples());
        else if (current != null && _repair == null)
            _body.Children.Add(Command("모든 게임 보기 · 새 작품 만들기", ButtonKind.Link,
                () => { _browse = true; _focus = null; Library(); }));
        string hint = current == null ? "견본은 임시 사본으로 열며 최근 작품을 바꾸지 않습니다." :
            "버전을 바꾸려면 게임과 편집기를 먼저 닫으세요.";
        Report(message ?? (current == null && library.Action != StartAction.ChooseSample ? library.Reason : hint), error);
        FocusOn(focus ?? folder);
    }

    private Control GameCard(TemplateEntry entry, PlayerSelection? selection, ref Control? focus)
    {
        var pin = selection?.Binding;
        var game = entry.Package;
        bool active = selection?.Package != null && selection.Package.Fingerprint == game?.Fingerprint;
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
        if (game != null && selection?.Problem == null)
        {
            var sample = Command("견본 플레이", pin == null && !_create ? ButtonKind.Primary : ButtonKind.Outline);
            sample.Click += async (_, _) => await Sample(game);
            AutomationProperties.SetName(sample, label + " 견본 플레이");
            actions.Children.Add(sample);
            bool highlight = _focus == game.Fingerprint || _focus == null && focus == null;
            if (highlight)
                focus = sample;
            if (pin == null)
            {
                var create = Command("이 템플릿으로 만들기", _create ? ButtonKind.Primary : ButtonKind.Outline, () => Creation(game));
                AutomationProperties.SetName(create, label + " 이 템플릿으로 만들기");
                actions.Children.Add(create);
                if (_create && highlight) focus = create;
            }
            else if (pin.Version != entry.Version)
                actions.Children.Add(Command("현재 작품에 이 버전 적용", ButtonKind.Outline, () =>
                    Confirm("버전 변경", $"‘{_project!.Name}’에 사용할 버전을 변경합니다.\n{pin.Version} → {game.Label}\n다른 작품은 그대로 유지됩니다.",
                        "버전 변경 확인", () => _session.ChangeTemplateVersion(_project, selection!, game), game.Fingerprint)));
        }
        if (entry.Id.Length > 0)
        {
            var remove = Command("설치 제거", ButtonKind.Text, () =>
                Confirm("설치 제거", $"{label} 설치를 제거합니다. 이 버전을 쓰는 모든 작품은 다시 설치할 때까지 실행할 수 없습니다. 작품 파일은 유지됩니다.",
                    "제거 확인", () => _session.RemoveTemplate(entry.Id, entry.Version), game?.Fingerprint, ButtonKind.Danger));
            AutomationProperties.SetName(remove, label + " 설치 제거");
            actions.Children.Add(remove);
        }
        card.Children.Add(actions);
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
            if (problem == null) _focus = null;
            Library(problem ?? $"{title} 완료", problem != null);
        });
        _body.Children.Add(confirm);
        FocusOn(_close);
    }

    internal void InstallPage()
    {
        Page("템플릿 설치", true);
        _body.Children.Add(Line("신뢰하는 제작자가 제공한 템플릿을 선택하세요.", Look.Soft));
        var folder = Command("폴더 가져오기");
        var zip = Command("ZIP 가져오기");
        folder.Click += async (_, _) => await Pick(true);
        zip.Click += async (_, _) => await Pick(false);
        _body.Children.Add(Row(folder, zip));
    }

    internal void Versions(InstalledTemplate game)
    {
        Page(TemplateLabel.Family(game.Manifest.TemplateId) + " · 설치한 버전", true);
        Control? focus = null;
        foreach (var entry in _session.TemplateList(refresh: false).Where(e => e.Id == game.Manifest.TemplateId))
            _body.Children.Add(GameCard(entry, null, ref focus));
        _body.Children.Add(Command("다른 버전 설치…", action: InstallPage));
        Report("프로젝트에 적용할 버전은 프로젝트의 버전 관리에서 변경하세요.");
    }

    internal void Creation(InstalledTemplate game)
    {
        _focus = game.Fingerprint;
        Page("작품 만들기", true);
        _body.Children.Add(Line(game.Label, Look.LinkText, 17, FontWeight.SemiBold));
        _body.Children.Add(_form);
        _body.Children.Add(Line("새 작품은 시작 자료를, 견본 사본은 체험한 예제의 원본을 복사합니다. 두 대본이 같을 수도 있습니다.", Look.Soft));
        var create = Command("새 작품 만들기", ButtonKind.Primary);
        var copy = Command("견본 사본 만들기");
        create.Click += async (_, _) => await Create(game, false);
        copy.Click += async (_, _) => await Create(game, true);
        _body.Children.Add(Row(create, copy));
        Report("기존 작품은 그대로 두고 새 폴더에 저장합니다.");
        FocusOn(_name);
    }

    private async Task Sample(InstalledTemplate game)
    {
        if (_busy) return;
        Busy(true);
        Report($"{game.Label} · 임시 사본을 준비하고 있습니다…");
        PlayResult result;
        try { result = await Task.Run(() => _session.PlayTemplateSample(game)); }
        finally { Busy(false); }
        if (!result.Ok) { Library(result.Message, true); return; }
        _sampleTimer.Start();
        ShowSampleStatus();
    }

    private void ShowSampleStatus()
    {
        var status = _session.TemplateSampleStatus();
        Report((status ?? "견본 종료") + " · 최근 작품은 그대로 유지됩니다.");
        if (status == null) _sampleTimer.Stop();
    }

    private void Busy(bool busy)
    {
        if (busy) _sampleTimer.Stop();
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
        { Report(e.Message, true); }
    }

    internal async Task Import(string path)
    {
        if (_busy) return;
        using var cancel = _install = new CancellationTokenSource();
        Busy(true);
        Report("게임 파일과 견본을 확인하고 있습니다…");
        try
        {
            var result = await Task.Run(() => _session.InstallTemplate(path, _repair, cancel.Token));
            _focus = result.Package?.Fingerprint;
            if (_project != null && !_browse && result.Package is { } installed &&
                _session.SelectedPlayer(_project).Binding?.TemplateId != installed.Manifest.TemplateId) _browse = true;
            string operation = _repair == null ? "설치" : "복구";
            Library(result.Problem ?? $"{result.Package!.Label} {operation} 완료", result.Problem != null);
        }
        finally { _install = null; Busy(false); }
    }

    private async Task Create(InstalledTemplate game, bool fromSample)
    {
        if (_busy) return;
        string parent = _parent.Text?.Trim() ?? "", name = _name.Text?.Trim() ?? "";
        if (name.Length == 0 || parent.Length == 0)
        {
            Report(name.Length == 0 ? "작품 이름을 입력하세요." : "저장 위치를 선택하세요.", true);
            FocusOn(name.Length == 0 ? _name : _parent);
            return;
        }
        if (_session.Project()?.Project is { } current && _session.WorkspaceInUse(current.Folder))
        {
            Report("작업 중인 게임과 편집기를 닫은 뒤 새 작품을 만드세요.", true);
            return;
        }
        Busy(true);
        Report("작품 사본을 확인하고 있습니다…");
        ProjectRead read;
        try { read = await Task.Run(() => _session.CreateTemplateProject(game, parent, name, fromSample)); }
        finally { Busy(false); }
        if (read.Project == null) { Report(read.Problem!, true); FocusOn(_name); return; }
        Created = (read.Project.Folder, game.Manifest.Story, _play.IsChecked == true);
        Close();
    }
}

internal static class TemplateLabel
{
    public static string Family(string id) => id == "ked-template-cycle" ? "Cycle" : "Classic";
    public static string Missing(TemplateBinding binding) => Family(binding.TemplateId) + " " + binding.Version;

    public static string Description(InstalledTemplate game) => game.Manifest.Features.Contains("schedule")
        ? "장소와 일정을 고르고 인물과의 관계를 쌓아 갑니다." : "대사와 선택지를 따라 챕터별로 이야기를 진행합니다.";
}
