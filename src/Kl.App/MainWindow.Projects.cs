using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Automation;
using Avalonia.VisualTree;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

// 선택은 정보만 갱신한다. 기본 런처에서 두 번 누르기와 Enter는 같은 작업 공간을 연다.
// 견본은 목록의 한 줄이다 — 새 견본이 있으면 그 줄 아래에 알림 줄과 「견본 새로 받기」. 주된 동작은 「새 프로젝트」.
public sealed partial class MainWindow
{
    private readonly List<CardView> _projectRows = [];
    private readonly TextBox _search = Look.PaintBox(new TextBox
    {
        Width = 240,
        Height = Look.CommandHeight,
        FontSize = 13,
        VerticalContentAlignment = VerticalAlignment.Center,
        InnerLeftContent = new Border { Padding = new Thickness(10, 0, 0, 0), Child = Look.Icon(Look.SearchIcon, Look.Faint, 16, 2) },
    });

    private CardView _projectsHead = new(string.Empty);
    private bool _choosingTemplate;
    private readonly List<Button> _templateChoices = [];
    internal CardView? DownloadedTemplates { get; private set; }
    private CardView? _selectedRow;
    private StackPanel? _rowsHost;
    private IReadOnlyList<ProjectRow> _rows = [];
    private bool _searchWired;
    private Border? _properties;
    private string? _selectedFolder;
    private string? _managementFolder;
    private enum ProjectSort { Name, Template, Recent }
    private ProjectSort _sort = ProjectSort.Recent;
    private bool _descending = true;
    private TextBlock? _projectCount;
    internal CardView ProjectDetails { get; private set; } = new("properties");

    /// <summary>목록의 머리와 최근 작품 복구 안내.</summary>
    internal CardView ProjectsHead => _projectsHead;

    /// <summary>목록의 줄 — 마지막에 연 차례, 찾기 칸에 맞는 것만. <see cref="CardView.Tool"/>이 프로젝트 폴더다.</summary>
    internal IReadOnlyList<CardView> ProjectRows => _projectRows;

    /// <summary>찾기 칸 — 이름이나 자리로 줄을 거른다.</summary>
    internal TextBox ProjectSearch => _search;

    private void ClearProjectHandles()
    {
        _projectRows.Clear();
        _projectsHead = new CardView(string.Empty);
        DownloadedTemplates = null;
        _templateChoices.Clear();
        _selectedRow = null;
        _rowsHost = null;
        _properties = null;
        _projectCount = null;
    }

    private Control BuildProjects()
    {
        Control content = BuildProjectList();
        DragDrop.SetAllowDrop(content, true);
        DragDrop.AddDragOverHandler(content, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        DragDrop.AddDropHandler(content, (_, e) =>
        {
            var folders = e.DataTransfer.TryGetFiles()?.OfType<IStorageFolder>()
                .Select(folder => folder.TryGetLocalPath()).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            e.Handled = true;
            e.DragEffects = DropProjectFolders(folders ?? []) ? DragDropEffects.Copy : DragDropEffects.None;
        });
        return content;
    }

    internal bool DropProjectFolders(IReadOnlyList<string> folders)
    {
        if (_session is null || _screen != Screen.Projects || folders.Count == 0)
        {
            SetStatus("프로젝트 폴더를 끌어 놓으세요.");
            return false;
        }

        if (_launcher) return RegisterFolders(folders);
        if (folders.Count == 1)
        {
            OpenProjectFolder(folders[0]);
            return _screen == Screen.Workbench || _session.WorkspaceFolder is { } opened && opened == KedProject.Find(folders[0]);
        }

        if (!CanChangeProject()) return false;
        int count = 0;
        string? problem = null;
        foreach (string folder in folders.Reverse())
        {
            ProjectRead read = _session.OpenProject(folder);
            if (read.Project is not null)
            {
                count++;
            }
            else
            {
                problem ??= read.Problem;
            }
        }
        _search.Text = string.Empty;
        Rebuild();
        SetStatus($"폴더 {folders.Count}개 중 {count}개 확인" + (problem is null ? "" : $" · {problem}"));
        return count > 0;
    }

    private bool RegisterFolders(IReadOnlyList<string> folders)
    {
        if (_session == null || !CanChangeProject()) return false;
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? selected = null, error = null;
        foreach (var folder in folders.Reverse())
        {
            var read = _session.RegisterProject(folder);
            if (read.Project is { } project)
            {
                found.Add(project.Folder);
                selected = project.Folder;
            }
            else error ??= read.Problem;
        }
        if (selected != null)
        {
            _selectedFolder = selected;
            _search.Text = "";
            _choosingTemplate = false;
            Navigate(Screen.Projects);
            _selectedRow?.Root?.BringIntoView();
        }
        int count = _session.RecentProjects.Count(found.Contains);
        SetStatus(count == 0 ? error ?? "등록할 프로젝트가 없습니다." :
            $"목록에서 프로젝트 {count}개 확인" +
            (count < found.Count ? $" · 고정하지 않은 프로젝트는 {LauncherState.MaxProjects}개까지 표시합니다." : "") +
            (error == null ? "" : $" · {error}"));
        return count > 0;
    }

    private Control BuildProjectList()
    {
        _rows = _session!.ProjectRows();
        _managementFolder = _session.Project()?.Project?.Folder;

        CardView head = _projectsHead;
        StackPanel page = new() { Spacing = 10, Margin = new Thickness(18, 14) };

        if (!_searchWired)
        {
            // 찾기 칸은 화면을 다시 지어도 같은 것이다 — 치던 글과 자리를 잃지 않는다.
            _search.TextChanged += (_, _) => FillProjectRows();
            _searchWired = true;
        }

        (_search.Parent as Panel)?.Children.Remove(_search);

        // 목록에서 작품을 고르는 동안 현재 작업 대상은 그대로 둔다.
        DockPanel header = new();
        StackPanel actions = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        _search.Width = _narrow ? 204 : 268;
        _search.PlaceholderText = _narrow ? "프로젝트 검색" : "이름 · 템플릿 · 이야기 · 경로 검색";
        if (_managementFolder == null)
            actions.Children.Add(head.AddButton("자료 가져오기…", () => Navigate(Screen.Library), ButtonKind.Text));
        actions.Children.Add(_search);
        actions.Children.Add(head.AddButton("폴더 추가", AddFolder));
        actions.Children.Add(head.AddButton("새 프로젝트", PickNewProject, ButtonKind.Primary));
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        var heading = Across(10);
        heading.Children.Add(head.AddLine(_launcher ? "프로젝트" : "최근 프로젝트", 18, Look.Text, FontWeight.SemiBold));
        _projectCount = Look.Label("", Look.Detail, Look.Dim);
        heading.Children.Add(_projectCount);
        header.Children.Add(heading);
        page.Children.Add(header);
        if (_choosingTemplate) page.Children.Add(BuildDownloadedTemplates());
        var plan = _session.Startup();
        if (plan.Action == StartAction.FindProject)
        {
            var missing = _session.RecentProjects[0];
            var reason = head.AddLine(plan.Title + " · " + missing, Look.Detail, Look.TodoText);
            reason.TextWrapping = TextWrapping.Wrap;
            page.Children.Add(ActionBar(reason, head.AddButton(plan.Command, () => OpenStartAction(plan))));
        }
        else if (plan.Action is StartAction.RepairProject or StartAction.RepairInstall or StartAction.RecoverState or StartAction.ShowSample)
            page.Children.Add(ActionBar(head.AddLine(plan.Title, Look.Detail, Look.TodoText),
                head.AddButton(plan.Command, () => OpenStartAction(plan))));
        _rowsHost = new StackPanel();
        _properties = new Border { Background = Look.Panel, BorderBrush = Look.Line, BorderThickness = new Thickness(1, 0, 0, 0) };
        Grid.SetColumn(_properties, 1);
        var list = new DockPanel();
        var columns = TableHead();
        DockPanel.SetDock(columns, Dock.Top);
        list.Children.Add(columns);
        if (_rows.Count == 0)
        {
            var empty = head.AddLine("등록된 프로젝트가 없습니다.", 14, Look.Dim);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.VerticalAlignment = VerticalAlignment.Center;
            list.Children.Add(empty);
        }
        else list.Children.Add(new ScrollViewer { Content = _rowsHost });
        var split = new Grid
        {
            ColumnDefinitions = new(_rows.Count == 0 ? "*,0" : _narrow ? "*,285" : "*,350"), Children = { list, _properties },
        };
        FillProjectRows();
        DockPanel.SetDock(page, Dock.Top);
        return new DockPanel { Children = { page, split } };
    }

    /// <summary>목록의 줄을 찾기 칸에 맞춰 다시 채운다 — 머리와 찾기 칸은 그대로.</summary>
    private void FillProjectRows()
    {
        if (_rowsHost is not { } host)
        {
            return;
        }

        host.Children.Clear();
        _projectRows.Clear();
        _selectedRow = null;
        if (_properties != null) _properties.Child = null;

        var query = _search.Text?.Trim() ?? "";
        var matches = _rows.Where(row => row.Matches(query) || row.Binding is { } b &&
            TemplateLabel.Missing(b).Contains(query, StringComparison.OrdinalIgnoreCase));
        var pinned = matches.OrderByDescending(row => row.IsPinned);
        var ordered = _sort switch
        {
            ProjectSort.Name => _descending ? pinned.ThenByDescending(r => r.Name) : pinned.ThenBy(r => r.Name),
            ProjectSort.Template => _descending ? pinned.ThenByDescending(TemplateKey) : pinned.ThenBy(TemplateKey),
            _ => _descending ? pinned.ThenByDescending(r => r.LastUsed) :
                pinned.ThenBy(r => r.LastUsed == null).ThenBy(r => r.LastUsed)
        };
        static string TemplateKey(ProjectRow row) => row.Binding is { } b ? TemplateLabel.Family(b.TemplateId) : "";
        foreach (ProjectRow row in ordered)
        {
            CardView view = BuildProjectRow(row);
            _projectRows.Add(view);
            host.Children.Add(view.Root);

            if (row.NewerSample is { } newer)
            {
                host.Children.Add(RenewLine(view, newer));
            }
        }

        if (_projectCount != null) _projectCount.Text = query.Length == 0 ? $"{_rows.Count}개" : $"{_projectRows.Count} / {_rows.Count}개";
        var chosen = _projectRows.FirstOrDefault(r => r.Tool == _selectedFolder)
            ?? _projectRows.FirstOrDefault(r => r.Tool == _managementFolder) ?? _projectRows.FirstOrDefault();
        if (chosen != null) SelectRow(chosen, focus: false);
        else
        {
            ProjectDetails = new("properties");
            if (_rows.Count == 0) return;
            host.Children.Add(new Border
            {
                Padding = new Thickness(16, 16),
                BorderBrush = Look.Line,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = Look.Label("검색 결과가 없습니다.", 13, Look.Dim),
            });
        }
    }

    internal void RefreshStart()
    {
        if (_screen == Screen.Projects && Templates == null && Signature() != _signature)
            Rebuild();
    }

    internal void OpenStartAction(StartPlan plan)
    {
        if (_session == null) return;
        switch (plan.Action)
        {
            case StartAction.FindProject:
                Navigate(Screen.Projects);
                if (_session.RecentProjects.FirstOrDefault() is { } missing)
                    PickAndRun("옮긴 작품 폴더를 고르세요.", folder => RelocateProject(missing, folder));
                break;
            case StartAction.RecoverState: AddFolder(); break;
            case StartAction.NewProject: PickNewProject(); break;
            case StartAction.ShowSample: SetStatus(_session.ShowSample()); break;
            default: ManageTemplates(plan.Action == StartAction.RepairProject); break;
        }
    }

    private Control TableHead()
    {
        Grid grid = RowGrid();
        string[] labels = [_launcher ? "이름" : "프로젝트", "템플릿", "최근 작업"];
        var headers = new List<(TextBlock Text, ProjectSort Sort)>();
        void RefreshArrows()
        {
            foreach (var (text, sort) in headers)
            {
                text.Text = labels[(int)sort] + (sort != _sort ? "" : _descending ? " ↓" : " ↑");
                text.Foreground = sort == _sort ? Look.LinkText : Look.Dim;
            }
        }
        for (int i = 0; i < labels.Length; i++)
        {
            TextBlock label = Look.Label(labels[i], Look.Caption, Look.Dim, FontWeight.Medium);
            if (i == 0)
            {
                label.Margin = new Thickness(40, 0, 0, 0);
            }
            if (!_launcher) { grid.Children.Add(Cell(label, i)); continue; }
            var sort = (ProjectSort)i;
            headers.Add((label, sort));
            var button = Look.Paint(new Button { Content = label, Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Left }, ButtonKind.Text);
            AutomationProperties.SetName(button, labels[i] + " 정렬");
            button.Click += (_, _) =>
            {
                _descending = sort == _sort ? !_descending : sort == ProjectSort.Recent;
                _sort = sort;
                RefreshArrows();
                FillProjectRows();
            };
            grid.Children.Add(Cell(button, i));
        }
        RefreshArrows();
        return Look.TableHeading(grid);
    }

    private Grid RowGrid() => new()
    {
        ColumnDefinitions = new(_narrow ? "*,6,90,6,80,6,32" : "*,10,118,10,92,8,32"),
    };

    private static Control Cell(Control control, int column)
    {
        Grid.SetColumn(control, column * 2);
        return control;
    }

    private CardView BuildProjectRow(ProjectRow row)
    {
        CardView view = new(row.Folder);
        IBrush main = row.CanOpen ? Look.Text : Look.Faint;

        // 이름(크게) · 견본 딱지, 그 아래 자리(흐리게 · 고정폭 · 가운데를 줄인다).
        DockPanel name = new() { HorizontalAlignment = HorizontalAlignment.Left };
        TextBlock title = Trim(view.AddLine(row.Name, Look.BodySize, main, FontWeight.SemiBold));
        if (row.IsSample)
        {
            Border badge = view.AddBadge("견본", Look.Caption);
            DockPanel.SetDock(badge, Dock.Right);
            badge.Margin = new Thickness(8, 0, 0, 0);
            name.Children.Add(badge);
        }
        if (row.Folder == _session!.WorkspaceFolder)
        {
            var active = view.AddLine("실행 중", Look.Caption, Look.LinkText);
            DockPanel.SetDock(active, Dock.Right);
            active.Margin = new Thickness(8, 0, 0, 0);
            name.Children.Add(active);
        }
        name.Children.Add(title);

        TextBlock path = view.AddLine(ProjectRow.ShortPath(row.Folder, _narrow ? 22 : 40), 12, row.CanOpen ? Look.Dim : Look.Faint);
        path.FontFamily = Look.Mono;
        path.TextWrapping = TextWrapping.NoWrap;
        path.TextTrimming = TextTrimming.CharacterEllipsis;
        ToolTip.SetTip(path, row.Folder);

        StackPanel first = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        first.Children.Add(name);
        first.Children.Add(path);

        // 플레이어 — 맞음(초록) · 새 판이 필요하다(주황) · 못 읽음(빨강).
        Control player;

        if (row.Problem is { } problem)
        {
            TextBlock reason = view.AddLine(problem, 13, Look.Blocked);
            reason.TextTrimming = TextTrimming.CharacterEllipsis;
            reason.TextWrapping = TextWrapping.NoWrap;
            ToolTip.SetTip(reason, problem);
            player = reason;
        }
        else if (row.Binding is { } binding)
        {
            var warning = row.Player?.Ok == false;
            var family = Trim(view.AddLine(TemplateLabel.Family(binding.TemplateId), Look.Detail, Look.Soft),
                TemplateLabel.Missing(binding));
            var version = Trim(view.AddLine(warning ? "설치 확인 필요" : binding.Version,
                Look.Caption, warning ? Look.TodoText : Look.Dim), warning ? row.Player?.Line : TemplateLabel.Missing(binding));
            player = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { family, version } };
        }
        else if (row.Player is { } match)
        {
            DockPanel line = new();
            Control dot = Look.Dot(match.Ok ? Look.Ok : Look.Todo, 6);
            dot.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(dot, Dock.Left);
            line.Children.Add(dot);
            line.Children.Add(Trim(view.AddLine(_narrow ? match.Compact : match.Brief, Look.Detail, match.Ok ? Look.Soft : Look.TodoText), match.Line));
            ToolTip.SetTip(line, match.Line);
            player = line;
        }
        else
        {
            player = view.AddLine("—", 13, Look.Faint);
        }

        TextBlock when = view.AddLine(ProjectRow.When(row.LastUsed, _session!.Now), Look.Detail, row.CanOpen ? Look.Soft : Look.Faint);
        if (row.LastUsed is { } used)
        {
            ToolTip.SetTip(when, $"런처에서 마지막으로 사용한 시각 · {used.ToLocalTime():yyyy-MM-dd HH:mm:ss}");
        }
        string pinLabel = row.IsPinned ? "고정 해제" : "상단에 고정";
        void TogglePin()
        {
            _session.PinProject(row.Folder, !row.IsPinned);
            Rebuild();
            SetStatus($"{row.Name} · {(row.IsPinned ? "고정 해제" : "상단에 고정")}");
        }
        Button pin = Look.Paint(new Button
        {
            Content = Look.Icon("M12 3L14.8 8.8L21 9.7L16.5 14.1L17.6 20.4L12 17.4L6.4 20.4L7.5 14.1L3 9.7L9.2 8.8Z",
                row.IsPinned ? Look.Accent : Look.Dim, 17, fill: row.IsPinned),
            Width = Look.RowButton, Height = Look.RowButton, Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
        }, ButtonKind.Text);
        pin.Click += (_, _) => TogglePin();
        ToolTip.SetTip(pin, pinLabel);
        AutomationProperties.SetName(pin, $"{row.Name} · {pinLabel}");
        DockPanel project = new() { Children = { pin, first } };

        // ⋯ — (폴더가 없으면) 다시 찾기… · 탐색기에서 보기 · 목록에서 빼기.
        (Button more, MenuFlyout menu) = CardView.MoreButton("이 프로젝트의 일");

        if (_launcher && row.CanOpen) view.AddMenuItem(menu, WorkspaceCommand(row), () => OpenRecent(row));
        view.AddMenuItem(menu, pinLabel, TogglePin);
        view.AddMenuItem(menu, "경로 복사", () => _ = CopyProjectPathAsync(row.Folder));
        if (row.IsMissing)
        {
            view.AddMenuItem(menu, "다시 찾기…", () => PickAndRun("옮긴 프로젝트 폴더를 고른다", folder => RelocateProject(row.Folder, folder)));
        }

        view.AddMenuItem(menu, "탐색기에서 보기", () => ShowFolder(row.Folder)).IsEnabled = !row.IsMissing;
        view.AddMenuItem(menu, "목록에서 빼기 (폴더는 그대로)", () => ForgetProject(row.Folder), Look.Blocked);

        Grid grid = RowGrid();
        grid.Children.Add(Cell(project, 0));
        grid.Children.Add(Cell(player, 1));
        grid.Children.Add(Cell(when, 2));
        grid.Children.Add(Cell(more, 3));

        Border root = new()
        {
            Padding = Look.RowPadding,
            Background = Look.Transparent,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            ContextFlyout = menu,
            Focusable = true,
            Cursor = row.CanOpen ? new Cursor(StandardCursorType.Hand) : Cursor.Default,
            Child = grid,
        };

        static bool OnButton(object? source) => source is Visual visual && visual.GetSelfAndVisualAncestors().OfType<Button>().Any();
        root.Tapped += (_, e) => { if (!OnButton(e.Source)) SelectRow(view); };
        if (row.CanOpen)
        {
            view.Primary = () => OpenRecent(row);
            root.DoubleTapped += (_, e) => { if (!OnButton(e.Source)) view.Open(); };
            root.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter && !OnButton(e.Source))
                {
                    e.Handled = true;
                    view.Open();
                }
            };
            root.PointerEntered += (_, _) => { if (_selectedRow != view) root.Background = Look.Panel; };
            root.PointerExited += (_, _) => { if (_selectedRow != view) root.Background = Look.Transparent; };
            ToolTip.SetTip(root, _launcher ? "두 번 클릭해 " + WorkspaceCommand(row) : "두 번 클릭해 프로젝트 열기");
        }

        view.Root = root;
        return view;
    }

    /// <summary>줄 하나를 고른다 — 고른 줄은 바탕이 서고 Enter를 받는다.</summary>
    private void SelectRow(CardView view, bool focus = true)
    {
        if (_selectedRow?.Root is Border previous)
        {
            previous.Background = Look.Transparent;
        }

        _selectedRow = view;
        if (focus) _selectedFolder = view.Tool;
        if (_properties != null) _properties.Child = ProjectInspector(_rows.First(row => row.Folder == view.Tool));

        if (view.Root is Border root)
        {
            root.Background = Look.Selected;
            if (focus)
            {
                root.Focus();
                root.BringIntoView();
            }
        }
    }

    private Control ProjectInspector(ProjectRow row)
    {
        var head = ProjectDetails = new CardView(row.Folder);
        bool managed = row.Folder == _managementFolder;
        var body = new StackPanel { Spacing = 14, Margin = new Thickness(16) };
        Control headingAction = _launcher && row.CanOpen
            ? head.AddButton(WorkspaceCommand(row), () => OpenRecent(row), ButtonKind.Primary)
            : managed
                ? head.AddButton("작업 공간 열기", () => Navigate(Screen.Workbench), ButtonKind.Link)
                : head.AddLine("선택한 프로젝트", Look.Caption, Look.Dim);
        body.Children.Add(ActionBar(Trim(head.AddLine(row.Name, 16, Look.Text, FontWeight.SemiBold), row.Name), headingAction));
        DockPanel Detail(string key, string text, IBrush? color = null)
        {
            var label = head.AddLine(key, Look.Detail, Look.Dim);
            label.TextWrapping = TextWrapping.NoWrap;
            label.Width = 68;
            label.VerticalAlignment = VerticalAlignment.Top;
            var value = head.AddLine(text, Look.Detail, color ?? Look.Text);
            value.TextWrapping = TextWrapping.Wrap;
            if (key == "폴더") ToolTip.SetTip(value, row.Folder);
            var line = new DockPanel { Children = { label, value } };
            body.Children.Add(line);
            return line;
        }
        var bench = managed ? _session!.Workbench() : null;
        DockPanel? templateLine = null;
        if (_launcher) body.Children.Add(new Border { Height = 1, Background = Look.Line });
        if (row.CanOpen)
        {
            templateLine = Detail("템플릿", row.Binding is { } b ? TemplateLabel.Missing(b) : row.Player?.Brief ?? "—");
            if (LauncherSession.SelectedLayout(row.Folder) is { } applied) Detail("사용자 템플릿", applied.Label);
            var story = bench?.Current?.Name ?? row.Story ?? row.Binding?.Story ?? "—";
            Detail("이야기", story, row.StoryMissing ? Look.TodoText : Look.Text);
        }
        Detail("폴더", ProjectRow.ShortPath(row.Folder, _narrow ? 24 : 32), Look.Soft);
        if (_launcher && row.LastUsed is { } used)
            Detail("최근 작업", used.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), Look.Soft);
        var actions = new WrapPanel();
        void Command(string label, Action action, ButtonKind kind = ButtonKind.Outline, bool enabled = true)
        {
            var button = head.AddButton(label, action, kind);
            button.IsEnabled = enabled;
            button.Padding = new Thickness(9, 5);
            button.Margin = new Thickness(0, 0, 6, 6);
            actions.Children.Add(button);
        }
        if (row.Problem != null)
        {
            Detail("상태", row.Problem, Look.TodoText);
            if (row.IsMissing) Command("다시 찾기…", () => PickAndRun("프로젝트 폴더 선택", folder => RelocateProject(row.Folder, folder)));
            Command("목록에서 빼기", () => ForgetProject(row.Folder));
        }
        else if (_launcher)
        {
            // 행 선택은 읽기 전용이다. 관리 명령을 실행할 때만 해당 작품으로 전환한다.
            bool blocked = !managed && (Remote != null ||
                _managementFolder != null && _session!.WorkspaceInUse(_managementFolder));
            void Manage(Action<WorkbenchView> action)
            {
                if (_startingRemote || _switching || !CanChangeProject(row.Folder)) return;
                if (_session!.Project()?.Project?.Folder != row.Folder)
                {
                    if (Remote != null || _managementFolder != null && _session.WorkspaceInUse(_managementFolder))
                    {
                        SetStatus("기존 작업 공간과 게임을 먼저 닫아 주세요.");
                        return;
                    }
                    var read = _session.OpenProject(row.Folder);
                    if (read.Project == null) { SetStatus(read.Problem ?? "프로젝트를 열 수 없습니다."); return; }
                    _selectedFolder = row.Folder;
                    Rebuild();
                }
                if (_session.Workbench() is { } current && current.Project.Folder == row.Folder)
                    action(current);
                else SetStatus("프로젝트 폴더를 다시 확인하세요.");
            }
            if (blocked) Detail("전환", "다른 프로젝트를 관리하려면 기존 작업 공간과 게임을 닫아 주세요.", Look.TodoText);
            var choice = bench == null ? null : _session!.SelectedPlayer(bench.Project);
            if (choice?.Problem != null) Detail("상태", choice.Problem, Look.TodoText);
            body.Children.Add(new Border { Height = 1, Background = Look.Line });
            Command("프로젝트 도구", () => Manage(_ => Navigate(Screen.Workbench)), enabled: !blocked);
            if (templateLine != null && (choice?.RequiresTemplate == true || !managed && row.Binding != null))
            {
                var change = head.AddButton(choice?.Problem != null || row.Player?.Ok == false ? "설치 복구…" : "템플릿 변경…",
                    () => Manage(_ => ManageTemplates(true)), ButtonKind.Link);
                change.Padding = new Thickness(4, 0);
                change.IsEnabled = !blocked;
                DockPanel.SetDock(change, Dock.Right);
                templateLine.Children.Insert(0, change);
            }
            Command("자료 가져오기…", () => Manage(_ => Navigate(Screen.Library)), enabled: !blocked);
            body.Children.Add(actions);
            actions = new WrapPanel();
            Command("프로젝트 검사", () => Manage(current =>
            {
                if (current.Current?.Manuscript != null) OpenProduction(current);
                else SetStatus("프로젝트 도구에서 검사할 원고를 선택하세요.");
            }), enabled: !blocked && (!managed || bench?.Current?.Manuscript != null));
            Command("내보내기…", () => Manage(current =>
            {
                if (current.Current != null) OpenDistribution(current);
                else SetStatus("프로젝트 도구에서 내보낼 이야기를 선택하세요.");
            }), enabled: !blocked && (!managed || bench?.Current != null));
        }
        else if (bench == null)
        {
            Command("이 프로젝트 열기", () => OpenRecent(row), ButtonKind.Primary);
            if (_managementFolder != null && _session!.WorkspaceInUse(_managementFolder))
                Detail("전환", _session.ActiveEditors || _session.Saving ? "저장 후 편집기를 먼저 닫으세요." :
                    "전환하기 전에 현재 게임을 종료해야 합니다.", Look.TodoText);
        }
        else
        {
            var choice = _session!.SelectedPlayer(bench.Project);
            if (choice.Problem != null) Detail("상태", choice.Problem, Look.TodoText);
            if (choice.RequiresTemplate)
                Command(choice.Problem == null ? "템플릿 변경…" : "설치 복구…", () => ManageTemplates(true));
            Command("자료 가져오기…", () => Navigate(Screen.Library));
            body.Children.Add(actions);
            body.Children.Add(new Border { Height = 1, Background = Look.Line });
            actions = new WrapPanel();
            Command("프로젝트 검사", () => OpenProduction(bench), enabled: bench.Current?.Manuscript != null);
            Command("내보내기…", () => OpenDistribution(bench), enabled: bench.Current != null);
        }
        body.Children.Add(actions);
        return new ScrollViewer { Content = body };
    }

    /// <summary>견본 줄 아래의 알림 줄 — 새 견본이 있다 · 「견본 새로 받기」(옛것은 이름만 바꿔 남긴다).</summary>
    private Control RenewLine(CardView view, ToolVersion newer)
    {
        DockPanel line = new();
        Button renew = view.AddButton("견본 새로 받기", RenewSample, ButtonKind.Link, 12);
        renew.BorderBrush = Look.InfoLine;
        renew.BorderThickness = new Thickness(1);
        DockPanel.SetDock(renew, Dock.Right);
        line.Children.Add(renew);

        StackPanel text = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        text.Children.Add(Look.Icon(Look.InfoIcon, Look.LinkText, 16, 2));
        text.Children.Add(view.AddLine($"새 견본이 있다 — 플레이어 {newer}의 것. 지금 견본은 지우지 않고 「옛것」으로 남긴다", 13, Look.InfoText));
        line.Children.Add(text);

        return new Border
        {
            Padding = new Thickness(32, 8, 16, 8),
            Background = Look.InfoPanel,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = line,
        };
    }

    // ── 누른 뒤의 일 ────────────────────────────────────────────────────────

    /// <summary>폴더를 고르게 하고 고른 것으로 일을 한다 — 고르지 않았으면 아무 일도 없다.</summary>
    private async void PickAndRun(string title, Action<string> action, Window? owner = null)
    {
        try
        {
            IReadOnlyList<IStorageFolder> picked = await (owner ?? this).StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions { Title = title, AllowMultiple = false });

            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } folder)
            {
                action(folder);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            SetStatus($"폴더를 고르지 못했다 — {exception.Message}");
        }
    }

    private void AddFolder() => PickAndRun("프로젝트 폴더 선택", folder =>
    {
        if (_launcher) RegisterFolders([folder]);
        else OpenProjectFolder(folder);
    });

    private void PickNewProject()
    {
        if (_session == null || Templates != null || !CanChangeProject()) return;
        _choosingTemplate = true;
        Navigate(Screen.Projects);
    }

    private Control BuildDownloadedTemplates()
    {
        var view = DownloadedTemplates = new CardView("downloaded");
        var rows = new StackPanel();
        var browse = view.AddButton("템플릿 둘러보기", () => Navigate(Screen.Templates), ButtonKind.Link);
        var header = ActionBar(view.AddLine("내 템플릿", 14, Look.Text, FontWeight.SemiBold), browse);
        header.Margin = new Thickness(14, 4, 0, 4);
        var catalog = CatalogTemplate.From(_session!.TemplateList(refresh: false));
        foreach (var item in catalog)
        {
            // 같은 템플릿의 이전 버전은 카탈로그 상세 화면에서 선택한다.
            if (item.Versions.FirstOrDefault() is not { } game) continue;
            var name = view.AddLine(item.Info.Name, 14, Look.Text, FontWeight.SemiBold);
            var purpose = view.AddLine(item.Info.Purpose, 13, Look.Soft);
            name.TextWrapping = purpose.TextWrapping = TextWrapping.NoWrap;
            name.TextTrimming = purpose.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(purpose, 1);
            var row = Look.Paint(new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(14, 10), CornerRadius = default,
                Content = new Grid { ColumnDefinitions = new("1*,3*"), ColumnSpacing = 12, Children = { name, purpose } }
            }, ButtonKind.Text);
            AutomationProperties.SetName(row, $"{item.Info.Name} · {item.Info.Purpose}");
            view.Track(item.Id, row, () => ManageTemplates(create: game));
            _templateChoices.Add(row);
            rows.Children.Add(new Border { BorderBrush = Look.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = row });
        }
        foreach (var item in _session.UserTemplates())
        {
            var game = catalog.SelectMany(t => t.Versions).FirstOrDefault(item.Uses);
            if (game == null || _session.Releases(item).FirstOrDefault() is not { } release) continue;
            var button = view.AddButton($"{release.Label}    ·    {game.Label}", () => ManageTemplates(create: game, release: release), ButtonKind.Text);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Padding = new Thickness(14, 10);
            _templateChoices.Add(button);
            rows.Children.Add(button);
        }
        if (rows.Children.Count == 0)
        {
            var hint = view.AddLine(catalog.Any(t => t.NeedsRepair)
                ? "사용 가능한 템플릿이 없습니다. 템플릿 탭에서 설치 상태를 확인하세요."
                : "아직 추가한 템플릿이 없습니다. 템플릿 탭에서 원하는 템플릿을 추가하세요.", 13, Look.Soft);
            hint.Margin = new Thickness(14, 6, 14, 16);
            rows.Children.Add(hint);
        }
        var panel = Look.Frame(new StackPanel { Children = { header, new ScrollViewer { MaxHeight = 180, Content = rows } } }, Look.Panel);
        panel.Width = 560;
        panel.HorizontalAlignment = HorizontalAlignment.Right;
        panel.Loaded += (_, _) => (_templateChoices.FirstOrDefault() ?? browse).Focus();
        return panel;
    }

    /// <summary>「다시 찾기…」 — 사라진 프로젝트의 옮긴 자리를 연다. 열었으면 옛 자리는 목록에서 빠진다.</summary>
    internal void RelocateProject(string missing, string folder)
    {
        if (CanChangeProject()) ShowProject(_session?.RelocateProject(missing, folder), "옮긴 자리를 찾았다");
    }

    private string WorkspaceCommand(ProjectRow row) =>
        row.Folder == _session?.WorkspaceFolder ? "작업 공간으로" : "작업 공간 열기";

    private async Task<bool> ConfirmGameSwitch(ProjectRow row)
    {
            var dialog = new Window
            {
                Title = "프로젝트 전환", Width = 410, SizeToContent = SizeToContent.Height, CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Panel,
            };
            var commands = new CardView("switch");
            var question = commands.AddLine($"현재 게임을 종료하고 ‘{row.Name}’ 프로젝트를 여시겠습니까?", 14, Look.Text);
            question.TextWrapping = TextWrapping.Wrap;
            var buttons = Across(8);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            var cancel = commands.AddButton("취소", () => dialog.Close(false));
            cancel.IsCancel = true;
            buttons.Children.Add(cancel);
            buttons.Children.Add(commands.AddButton("게임 종료 후 전환", () => dialog.Close(true), ButtonKind.Primary));
            dialog.Content = new StackPanel { Margin = new Thickness(20), Spacing = 18, Children = { question, buttons } };
            return await dialog.ShowDialog<bool>(this);
    }

    private bool _switching;
    private async void OpenRecent(ProjectRow row)
    {
        if (_session == null || _switching || _startingRemote) return;
        if (_launcher)
        {
            _selectedFolder = row.Folder;
            if (_projectRows.FirstOrDefault(r => r.Tool == row.Folder) is { } view) SelectRow(view, focus: false);
            if (Remote is { } remote) { await SwitchRemote(row,remote); return; }

        }
        if (!_launcher || _managementFolder is not { } current || current == row.Folder ||
            _session.OwnedGame(current) is not { } game)
        {
            OpenProjectFolder(row.Folder);
            return;
        }

        if (_session.ActiveEditors || _session.Saving)
        {
            SetStatus("저장 후 편집기를 먼저 닫으세요.");
            return;
        }
        _switching = true;
        try
        {
            if (!await ConfirmGameSwitch(row)) return;
            bool Current() => IsVisible && _screen == Screen.Projects && _selectedRow?.Tool == row.Folder &&
                _session.RecentProjects.FirstOrDefault() == current;
            if (!Current() || _session.Saving || _session.ActiveEditors) return;
            if (_session.OwnedGame(current) == game && !game.RequestClose())
            {
                SetStatus("게임 창에서 종료한 뒤 다시 열어 주세요.");
                return;
            }
            SetStatus("게임 종료를 기다리고 있습니다…");
            for (int i = 0; !game.HasExited && i < 50 && Current(); i++) await Task.Delay(100);
            if (!Current())
            {
                if (IsVisible && StatusText == "게임 종료를 기다리고 있습니다…") SetStatus("프로젝트 전환을 취소했습니다.");
                return;
            }
            if (_session.GameRunning(current)) { SetStatus("게임을 종료한 뒤 다시 열어 주세요."); return; }
            OpenProjectFolder(row.Folder);
        }
        finally { _switching = false; }
    }

    /// <summary>프로젝트를 연다 — 「폴더 추가」로 고른 것 · 목록에서 연 줄. 열면 그 작업대로 간다.</summary>
    internal void OpenProjectFolder(string folder)
    {
        if (_startingRemote || !CanChangeProject(folder)) return;
        if (Remote is { } active)
        {
            if (KedProject.Find(folder) == active.Root) _ = SendRemote("Activate");
            else SetStatus("기존 작업 공간을 먼저 닫아 주세요.");
            return;
        }

        ShowProject(_session?.OpenProject(folder), "열기 완료");
    }


    /// <summary>깐 플레이어의 새 견본을 받는다 — 지금 견본은 이름만 바꿔 samples에 남는다.</summary>
    internal void RenewSample()
    {
        if (!CanChangeProject()) return;
        if (_session?.RenewSample() is not { } read)
        {
            return;
        }

#if K05_MODULES
        // 새 견본이 이전과 같은 폴더 이름을 사용해도 옛 편집기와 연결은 남기지 않는다.
        if (read.Project != null && !CloseModules()) return;
#endif
        string kept = read.Kept is { } folder ? $" — 옛 견본은 samples\\{Path.GetFileName(folder)}에 남겼다" : string.Empty;
        ShowProject(read, "새 견본을 받았다" + kept);
    }

    /// <summary>빈 프로젝트의 틀을 그 폴더에 세우고 연다.</summary>
    internal void NewProject(string folder)
    {
        if (CanChangeProject()) ShowProject(_session?.NewProject(folder), "새 프로젝트를 만들었습니다");
    }

    /// <summary>연 결과를 보인다 — 열었으면 그 작업대로, 못 열었으면 지금 화면에 까닭.</summary>
    private void ShowProject(ProjectRead? read, string done)
    {
        if (read is null)
        {
            return;
        }

        if (read.Project is { } project)
        {
            _selectedFolder = project.Folder;
            if (_launcher) { StartWorkspace(project); return; }
            Go(Screen.Workbench);
            SetStatus($"{project.Name} — {done}");
        }
        else
        {
            Rebuild();
            SetStatus(read.Problem ?? "프로젝트를 열지 못했다");
        }
    }

    internal async Task CopyProjectPathAsync(string folder)
    {
        try
        {
            if (Clipboard is not { } clipboard)
            {
                SetStatus("클립보드를 사용할 수 없습니다.");
                return;
            }
            await clipboard.SetTextAsync(folder);
            SetStatus($"프로젝트 경로 복사 완료 · {folder}");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or NotSupportedException
            or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
        {
            SetStatus($"경로를 복사할 수 없습니다 · {exception.Message}");
        }
    }

    private void ForgetProject(string folder)
    {
        if (Remote?.Root == folder || _session?.WorkspaceFolder == folder || _session is { } s &&
            s.RecentProjects.FirstOrDefault() == folder && s.WorkspaceInUse(folder))
        {
            SetStatus("작업 공간과 게임을 닫은 뒤 목록에서 빼세요.");
            return;
        }
        if (_session?.RecentProjects.FirstOrDefault() == folder && !CanChangeProject()) return;
        _session?.ForgetProject(folder);
        Rebuild();
        SetStatus($"목록에서 뺐다(폴더는 그대로다) — {folder}");
    }

    private void ShowFolder(string folder)
    {
        if (_session?.ShowFolder(folder) is { } problem)
        {
            SetStatus($"탐색기를 열지 못했다 — {problem}");
        }
    }
}
