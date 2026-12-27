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
    private CardView? _selectedRow;
    private StackPanel? _rowsHost;
    private IReadOnlyList<ProjectRow> _rows = [];
    private bool _searchWired;
    private Border? _properties;
    private string? _selectedFolder;
    private string? _managementFolder;
    private bool _managementBusy;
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

        return RegisterFolders(folders);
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

    private static StackPanel IconLabel(string icon, string label, IBrush ink)
    {
        var face = Across(8);
        face.Children.Add(Look.Icon(icon, ink, 17));
        face.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        return face;
    }

    private static Button WithIcon(Button button, string icon, IBrush? ink = null)
    {
        var label = (string)button.Content!;
        button.Content = IconLabel(icon, label, ink ?? Look.Soft);
        AutomationProperties.SetName(button, label);
        button.MinHeight = Look.CommandHeight;
        return button;
    }

    private Control BuildProjectList()
    {
        _rows = _session!.ProjectRows();
        _managementFolder = _session.Project()?.Project?.Folder;
        _managementBusy = _managementFolder != null && _session.WorkspaceInUse(_managementFolder);

        CardView head = _projectsHead;
        StackPanel page = new() { Spacing = 12, Margin = new Thickness(_narrow ? 14 : 22, 18) };

        if (!_searchWired)
        {
            // 찾기 칸은 화면을 다시 지어도 같은 것이다 — 치던 글과 자리를 잃지 않는다.
            _search.TextChanged += (_, _) => FillProjectRows();
            _searchWired = true;
        }

        (_search.Parent as Panel)?.Children.Remove(_search);

        // 목록에서 작품을 고르는 동안 현재 작업 대상은 그대로 둔다.
        DockPanel header = new();
        var actions = Across(9);
        _search.Width = _narrow ? 174 : 260;
        _search.PlaceholderText = _narrow ? "프로젝트 검색" : "이름 · 템플릿 · 경로 검색";
        actions.Children.Add(_search);
        actions.Children.Add(WithIcon(head.AddButton("폴더 추가", AddFolder), Look.FolderAddIcon));
        actions.Children.Add(WithIcon(head.AddButton("새 프로젝트", PickNewProject, ButtonKind.Primary), Look.AddIcon, Look.OnAccent));
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        var heading = Across(10);
        heading.Children.Add(head.AddLine("프로젝트", 22, Look.Text, FontWeight.Bold));
        _projectCount = Look.Label("", Look.Detail, Look.Dim);
        heading.Children.Add(_projectCount);
        header.Children.Add(heading);
        page.Children.Add(header);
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
        _properties = new Border { Background = Look.PanelHead, BorderBrush = Look.Line, BorderThickness = new Thickness(1, 0, 0, 0) };
        Grid.SetColumn(_properties, 1);
        var list = new DockPanel { Margin = new Thickness(_narrow ? 10 : 18, 0, _narrow ? 10 : 18, 12) };
        var sorts = SortBar();
        DockPanel.SetDock(sorts, Dock.Top);
        list.Children.Add(sorts);
        if (_rows.Count == 0)
        {
            var empty = new StackPanel { Spacing = 12, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 36) };
            var folder = Look.Icon(Look.FolderIcon, Look.Dim, 42, 1.4);
            folder.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(folder);
            var title = head.AddLine("등록된 프로젝트가 없습니다.", 18, Look.Text, FontWeight.SemiBold);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(title);
            empty.Children.Add(Look.Label("오른쪽 위에서 새 프로젝트를 만들거나 기존 프로젝트 폴더를 이곳에 끌어 놓으세요.", Look.Detail, Look.Dim));
            list.Children.Add(empty);
        }
        else list.Children.Add(new ScrollViewer { Content = _rowsHost });
        var split = new Grid
        {
            ColumnDefinitions = new(_rows.Count == 0 ? "*,0" : _narrow ? "*,276" : "*,336"),
            Children = { list, _properties },
        };
        FillProjectRows();
        DockPanel.SetDock(page, Dock.Top);
        var content = new Border { BorderBrush = Look.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = split };
        return new DockPanel { Children = { page, content } };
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
        _selectionName.Text = "선택 없음";
        ToolTip.SetTip(_selectionName, null);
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
            var clear = Look.Paint(new Button { Content = "검색 지우기" }, ButtonKind.Link);
            clear.Click += (_, _) => { _search.Clear(); _search.Focus(); };
            host.Children.Add(ActionBar(Look.Label("검색 결과가 없습니다.", Look.Detail, Look.Dim), clear));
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

    private Control SortBar()
    {
        var sorts = Across(10);
        sorts.Margin = new Thickness(2, 8, 0, 8);
        sorts.Children.Add(Look.Label("정렬", Look.Caption, Look.Faint));
        string[] labels = ["이름", "템플릿", "최근 작업"];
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
            var sort = (ProjectSort)i;
            headers.Add((label, sort));
            var button = Look.Paint(new Button { Content = label, Padding = new Thickness(5, 3),
                HorizontalContentAlignment = HorizontalAlignment.Left }, ButtonKind.Text);
            AutomationProperties.SetName(button, labels[i] + " 정렬");
            button.Click += (_, _) =>
            {
                _descending = sort == _sort ? !_descending : sort == ProjectSort.Recent;
                _sort = sort;
                RefreshArrows();
                FillProjectRows();
            };
            sorts.Children.Add(button);
        }
        RefreshArrows();
        return sorts;
    }

    private const string WorkspaceIcon = "M3 4H21V20H3Z M3 9H21 M15 9V20";

    private static Border ProjectMark(ProjectRow row, int size)
    {
        var initial = Look.Label(System.Globalization.StringInfo.GetNextTextElement(row.Name),
            size * 0.43, row.CanOpen ? Look.LinkText : Look.Faint, FontWeight.Bold);
        initial.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(6),
            Background = Look.Nav, BorderBrush = Look.InfoLine, BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), Child = initial
        };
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
        if (row.Folder == _session!.WorkspaceFolder || _session.OwnedGame(row.Folder) != null)
        {
            var active = view.AddLine("실행 중", Look.Caption, Look.LinkText);
            DockPanel.SetDock(active, Dock.Right);
            active.Margin = new Thickness(8, 0, 0, 0);
            name.Children.Add(active);
        }
        name.Children.Add(title);

        StackPanel first = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        first.Children.Add(name);
        if (!_narrow)
        {
            var path = Trim(view.AddLine(ProjectRow.ShortPath(row.Folder, 40), Look.Caption,
                row.CanOpen ? Look.Dim : Look.Faint), row.Folder);
            path.FontFamily = Look.Mono;
            first.Children.Add(path);
        }

        // 버전과 경고가 긴 경우에도 실행 단추의 자리는 남겨 둔다.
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
            var warning = row.TemplateProblem != null;
            var family = Trim(view.AddLine(TemplateLabel.Family(binding.TemplateId), Look.Detail, Look.Soft),
                TemplateLabel.Missing(binding));
            var version = Trim(view.AddLine(warning ? "설치 확인 필요" : binding.Version,
                Look.Caption, warning ? Look.TodoText : Look.Dim), warning ? row.TemplateProblem : TemplateLabel.Missing(binding));
            family.MaxWidth = 60;
            family.Margin = new Thickness(0, 0, 5, 0);
            player = new DockPanel { VerticalAlignment = VerticalAlignment.Center, Children = { family, version } };
        }
        else
        {
            player = Trim(view.AddLine(row.TemplateProblem ?? "—", 13, Look.Faint));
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
        DockPanel project = new();
        if (!_narrow) project.Children.Add(ProjectMark(row, 40));
        project.Children.Add(first);

        // 복제는 이 행의 작품을 기준으로 연다. 다시 그리기 전의 메뉴는 무시한다.
        (Button more, MenuFlyout menu) = CardView.MoreButton("이 프로젝트의 일");

        if (row.CanOpen) view.AddMenuItem(menu, WorkspaceCommand(row), () => OpenRecent(row));
        view.AddMenuItem(menu, pinLabel, TogglePin);
        if (row.CanOpen)
            view.AddMenuItem(menu, "프로젝트 복제…", () =>
            {
                if (!_projectRows.Contains(view) || OtherProjectBusy(row)) return;
                SelectRow(view);
                ManageProject(row, _ => ShowCopyDialog());
            }).IsEnabled = !OtherProjectBusy(row);
        view.AddMenuItem(menu, "경로 복사", () => _ = CopyProjectPathAsync(row.Folder));
        if (row.IsMissing)
        {
            view.AddMenuItem(menu, "다시 찾기…", () => PickAndRun("옮긴 프로젝트 폴더를 고른다", folder => RelocateProject(row.Folder, folder)));
        }

        view.AddMenuItem(menu, "탐색기에서 보기", () => ShowFolder(row.Folder)).IsEnabled = !row.IsMissing;
        view.AddMenuItem(menu, "목록에서 빼기 (폴더는 그대로)", () => ForgetProject(row.Folder), Look.Blocked);

        var quick = Across(_narrow ? 3 : 6);
        quick.Margin = new Thickness(_narrow ? 10 : 14, 0, 0, 0);
        if (row.CanOpen)
        {
            Button Quick(string label, string icon, Action run)
            {
                var button = view.AddButton(label, run);
                button.Padding = new Thickness(_narrow ? 6 : 10, 4);
                if (_narrow) button.Content = Look.Icon(icon, Look.Soft, 16);
                AutomationProperties.SetName(button, $"{row.Name} · {label}");
                ToolTip.SetTip(button, label);
                quick.Children.Add(button);
                return button;
            }
            var run = Quick("실행", Look.PlayIcon, () =>
            {
                if (!_projectRows.Contains(view)) return;
                SelectRow(view);
                RunProject(row);
            });
            EnableGame(run, row);
            if (_narrow && !run.IsEnabled) run.Content = Look.Icon(Look.PlayIcon, Look.DisabledIcon, 16);
            Quick("작업 공간", WorkspaceIcon, () => OpenRecent(row));
        }
        quick.Children.Add(more);

        DockPanel.SetDock(quick, Dock.Right);
        var grid = new DockPanel { Children = { quick, pin } };
        if (_narrow)
        {
            first.Children.Add(ActionBar(player, when));
        }
        else
        {
            var details = new StackPanel { Width = 136, Spacing = 3, VerticalAlignment = VerticalAlignment.Center,
                Children = { player, when } };
            DockPanel.SetDock(details, Dock.Right);
            grid.Children.Add(details);
        }
        grid.Children.Add(project);

        Border root = new()
        {
            Padding = new Thickness(_narrow ? 5 : 10, 13),
            Background = Look.Panel,
            BorderBrush = Look.TileLine,
            BorderThickness = new Thickness(3, 1, 1, 1),
            CornerRadius = Look.Radius, Margin = new Thickness(0, 0, 0, 8),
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
            root.PointerEntered += (_, _) => { if (_selectedRow != view) root.Background = Look.TileHover; };
            root.PointerExited += (_, _) => { if (_selectedRow != view) root.Background = Look.Panel; };
            ToolTip.SetTip(root, "두 번 클릭해 " + WorkspaceCommand(row));
        }

        view.Root = root;
        return view;
    }

    /// <summary>줄 하나를 고른다 — 고른 줄은 바탕이 서고 Enter를 받는다.</summary>
    private void SelectRow(CardView view, bool focus = true)
    {
        if (_selectedRow?.Root is Border previous)
        {
            previous.Background = Look.Panel;
            previous.BorderBrush = Look.TileLine;
        }

        _selectedRow = view;
        if (focus) _selectedFolder = view.Tool;
        var row = _rows.First(row => row.Folder == view.Tool);
        _selectionName.Text = row.Name;
        ToolTip.SetTip(_selectionName, row.Name);
        if (_properties != null) _properties.Child = ProjectInspector(row);

        if (view.Root is Border root)
        {
            root.Background = Look.Selected;
            root.BorderBrush = Look.Accent;
            if (focus)
            {
                root.Focus();
                root.BringIntoView();
            }
        }
    }

    // 행을 선택해도 세션의 프로젝트는 그대로이므로 비동기 작업은 양쪽을 모두 확인한다.
    private bool IsManagementTarget(ProjectView expected, Screen origin)
    {
        if (!IsVisible || _screen != origin || _startingRemote || _switching) return false;
        if (origin == Screen.Projects && _selectedRow?.Tool != expected.Folder) return false;
        return _session?.Project()?.Project is { } current &&
            current.Folder == expected.Folder && current.Manifest == expected.Manifest;
    }

    private bool OtherProjectBusy(ProjectRow row) => row.Folder != _managementFolder && _managementBusy;

    // 선택은 읽기 전용이다. 실제 실행이나 관리 명령에서만 작업 대상을 바꾼다.
    private void ManageProject(ProjectRow row, Action<WorkbenchView> action)
    {
        if (_screen != Screen.Projects || _selectedRow?.Tool != row.Folder ||
            _startingRemote || _switching || !CanChangeProject()) return;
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
        if (_session.Workbench() is { } current && current.Project.Folder == row.Folder &&
            current.Project.ProjectId == row.ProjectId)
            action(current);
        else SetStatus("프로젝트 폴더를 다시 확인하세요.");
    }

    private void EnableGame(Button button, ProjectRow row)
    {
        string? reason = OtherProjectBusy(row) ? "기존 작업 공간과 게임을 먼저 닫아 주세요."
            : row.Story?.HasGame != true ? "작업 공간에서 재생 데이터를 먼저 만드세요."
            : row.TemplateProblem;
        button.IsEnabled = reason == null;
        ToolTip.SetTip(button, reason ?? "게임 타이틀을 열거나 실행 중인 게임으로 이동합니다.");
    }

    private void RunProject(ProjectRow row) => ManageProject(row, current =>
    {
        if (Remote is { } active)
        {
            if (active.Root == row.Folder && MatchesProject(active))
                _ = RequestRemote(current.Project, active, null, gameHome: true);
            else SetStatus("기존 작업 공간의 작품을 확인하세요.");
            return;
        }
        var result = _session!.EnterGame();
        if (result.State == GameState.Starting && !_managementBusy) Rebuild();
        SetStatus(result.State == GameState.Starting ? "" : result.Note);
    });

    private Control ProjectInspector(ProjectRow row)
    {
        var head = ProjectDetails = new CardView(row.Folder);
        bool managed = row.Folder == _managementFolder;
        var body = new StackPanel { Spacing = _narrow ? 9 : 12 };
        var identity = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        identity.Children.Add(Trim(head.AddLine(row.Name, 17, Look.Text, FontWeight.SemiBold), row.Name));
        identity.Children.Add(Trim(head.AddLine(ProjectRow.ShortPath(row.Folder, _narrow ? 21 : 29),
            Look.Caption, Look.Dim), row.Folder));
        body.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 5),
            Children = { ProjectMark(row, 46), identity } });
        if (row.CanOpen)
        {
            var open = WithIcon(head.AddButton(WorkspaceCommand(row), () => OpenRecent(row), ButtonKind.Primary, 14),
                WorkspaceIcon, Look.OnAccent);
            var play = WithIcon(head.AddButton("게임 실행", () => RunProject(row), ButtonKind.Outline, 14), Look.PlayIcon);
            EnableGame(play, row);
            open.HorizontalAlignment = play.HorizontalAlignment = HorizontalAlignment.Stretch;
            open.MinHeight = play.MinHeight = 39;
            body.Children.Add(new StackPanel { Spacing = 8, Children = { open, play } });
            if (row.Story?.HasGame != true)
                body.Children.Add(head.AddLine("작업 공간에서 재생 데이터를 만드세요.", Look.Caption, Look.Dim));
        }
        DockPanel Detail(string key, string text, IBrush? color = null)
        {
            var label = head.AddLine(key, Look.Detail, Look.Dim);
            label.TextWrapping = TextWrapping.NoWrap;
            label.Width = _narrow && key == "템플릿" ? 50 : 68;
            var value = head.AddLine(text, Look.Detail, color ?? Look.Text);
            value.TextWrapping = TextWrapping.Wrap;
            var line = new DockPanel { Children = { label, value } };
            body.Children.Add(line);
            return line;
        }
        var bench = managed ? _session!.Workbench() : null;
        DockPanel? templateLine = null;
        body.Children.Add(new Border { Height = 1, Background = Look.Line });
        if (row.CanOpen)
        {
            templateLine = Detail("템플릿", row.Binding is { } b ? TemplateLabel.Missing(b) : row.TemplateProblem ?? "—");
            if (LauncherSession.SelectedLayout(row.Folder) is { } applied) Detail("사용자 템플릿", applied.Label);
        }
        if (row.LastUsed is { } used)
            Detail("최근 작업", used.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), Look.Soft);
        var actions = new StackPanel { Spacing = 7 };
        void Command(string label, Action action, bool enabled = true, string? icon = null)
        {
            var button = head.AddButton(label, action, ButtonKind.Outline);
            if (icon != null)
            {
                WithIcon(button, icon, enabled ? Look.Soft : Look.DisabledIcon);
                button.HorizontalContentAlignment = HorizontalAlignment.Left;
            }
            button.IsEnabled = enabled;
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.MinHeight = 35;
            actions.Children.Add(button);
        }
        if (row.Problem != null)
        {
            Detail("상태", row.Problem, Look.TodoText);
            if (row.IsMissing) Command("다시 찾기…", () => PickAndRun("프로젝트 폴더 선택", folder => RelocateProject(row.Folder, folder)));
            Command("목록에서 빼기", () => ForgetProject(row.Folder));
        }
        else
        {
            bool blocked = OtherProjectBusy(row);
            void Manage(Action<WorkbenchView> action) => ManageProject(row, action);
            if (blocked) Detail("전환", "다른 프로젝트를 관리하려면 기존 작업 공간과 게임을 닫아 주세요.", Look.TodoText);
            var choice = bench == null ? null : _session!.SelectedPlayer(bench.Project);
            if ((choice?.Problem ?? row.TemplateProblem) is { } issue) Detail("상태", issue, Look.TodoText);
            body.Children.Add(new Border { Height = 1, Background = Look.Line });
            if (templateLine != null && (choice != null || !managed && row.Binding != null))
            {
                var change = head.AddButton(choice?.Problem != null || row.TemplateProblem != null ? "설치 복구…" : "템플릿 변경…",
                    () => Manage(_ => ManageTemplates(true)), ButtonKind.Link);
                change.Padding = new Thickness(4, 0);
                change.VerticalContentAlignment = VerticalAlignment.Center;
                change.IsEnabled = !blocked;
                DockPanel.SetDock(change, Dock.Right);
                templateLine.Children.Insert(0, change);
            }
            bool canAdjust = choice == null ? row.TemplateProblem == null : choice.Package?.Manifest.EditVersion == 1;
            Command("게임 화면 설정", () => Manage(OpenGameSettings), !blocked && canAdjust, Look.ToolsIcon);
            if (!canAdjust) ToolTip.SetTip(actions.Children[^1], choice?.Problem ?? row.TemplateProblem ?? "이 템플릿 버전은 화면 설정을 지원하지 않습니다.");
            Command("프로젝트 리소스", () => Manage(OpenResources), !blocked, Look.AssetsIcon);
            if (row.Story?.Manuscript == null)
            {
                var source = bench?.Project ?? _session!.ReadEditableProject(row.Folder).Project;
                var problem = source == null ? "프로젝트를 다시 확인하세요." : KedProject.ManuscriptProblem(source);
                if (problem != null) Detail("원고", problem, Look.TodoText);
                else Command("원고 만들기", () => Manage(current =>
                {
                    if (current.Tools.FirstOrDefault(t => t.Role == ToolsFile.WriterRole) is { } writer)
                        PrepareStory(current, writer);
                    else SetStatus("Story Director가 연결되어 있지 않습니다. 설치 탭을 확인하세요.");
                }), enabled: !blocked);
            }
            Command("검사 및 배포…", () => Manage(current =>
            {
                if (current.Current != null) OpenDistribution(current, inspectProject: true);
                else SetStatus("먼저 원고를 작성하고 저장하세요.");
            }), !blocked && (row.Story?.Manuscript != null || row.Story?.HasGame == true), "M4 4H20V20H4Z M8 12l3 3 5-6");
        }
        body.Children.Add(actions);
        if (!row.IsMissing)
        {
            var show = WithIcon(head.AddButton("탐색기에서 보기", () => ShowFolder(row.Folder), ButtonKind.Text), Look.FolderIcon);
            show.HorizontalAlignment = HorizontalAlignment.Stretch;
            body.Children.Add(show);
        }
        return new ScrollViewer
        {
            Content = new Border
            {
                Background = Look.Panel, BorderBrush = Look.TileLine, BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = Look.Radius, Padding = new Thickness(_narrow ? 12 : 18),
                Margin = _narrow ? new Thickness(10) : new Thickness(16, 18), Child = body
            }
        };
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
        RegisterFolders([folder]);
    });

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
        if (_session == null || _switching || _startingRemote || _requestingWorkspace) return;
        _selectedFolder = row.Folder;
        if (_projectRows.FirstOrDefault(r => r.Tool == row.Folder) is { } view) SelectRow(view, focus: false);
        if (Remote is { } remote) { await SwitchRemote(row,remote); return; }
        if (_managementFolder is not { } current || current == row.Folder ||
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
        if (_startingRemote || !CanChangeProject()) return;
        if (Remote is { } active)
        {
            if (KedProject.Find(folder) == active.Root) _ = SendRemote("Activate");
            else SetStatus("기존 작업 공간을 먼저 닫아 주세요.");
            return;
        }

        ShowProject(_session?.OpenProject(folder), "열기 완료", openWorkspace: true);
    }


    /// <summary>깐 플레이어의 새 견본을 받는다 — 지금 견본은 이름만 바꿔 samples에 남는다.</summary>
    internal void RenewSample()
    {
        if (!CanChangeProject()) return;
        if (_session?.RenewSample() is not { } read)
        {
            return;
        }

        string kept = read.Kept is { } folder ? $" — 옛 견본은 samples\\{Path.GetFileName(folder)}에 남겼다" : string.Empty;
        ShowProject(read, "새 견본을 받았다" + kept);
    }

    /// <summary>연 결과를 보인다 — 명시적으로 열 때만 작업 공간으로, 못 열었으면 지금 화면에 까닭.</summary>
    private void ShowProject(ProjectRead? read, string done, bool openWorkspace = false)
    {
        if (read is null)
        {
            return;
        }

        if (read.Project is { } project)
        {
            _selectedFolder = project.Folder;
            if (openWorkspace) StartWorkspace(project);
            else
            {
                _search.Text = "";
                Navigate(Screen.Projects);
                SetStatus($"{project.Name} — {done}");
            }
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
