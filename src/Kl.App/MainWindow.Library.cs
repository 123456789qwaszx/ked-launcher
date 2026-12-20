using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly List<CardView> _libraryRows = [];
    private bool _fromProject;
    private string _libraryQuery = "";
    private string? _libraryProject;
    private string? _libraryNotice;
    private bool _libraryBusy;
    private bool _libraryFailed;

    internal Task LibraryTask { get; private set; } = Task.CompletedTask;
    internal IReadOnlyList<CardView> LibraryRows => _libraryRows;
    internal CardView LibraryHead { get; private set; } = new("library");
    internal TextBox LibrarySearch { get; private set; } = new();

    private Control BuildLibrary()
    {
        var session = _session!;
        var project = session.Project()?.Project;
        if (_libraryProject != project?.Folder)
        {
            _libraryProject = project?.Folder;
            _fromProject = false;
            _libraryQuery = "";
            _libraryNotice = null;
        }

        var head = LibraryHead = new("library");
        StackPanel page = new() { Spacing = 16 };
        StackPanel actions = Across(8);
        actions.Children.Add(head.AddButton("폴더 보기", () =>
        {
            if (session.ShowLibrary() is { } problem) SetStatus(problem);
        }));
        var import = head.AddButton("패키지 열기…", PickPackage, ButtonKind.Outline);
        import.IsEnabled = !_libraryBusy;
        var library = session.StudioContents();
        bool empty = !_fromProject && library.Items.Count == 0;
        bool canCreate = library.Items.Any(part => part.Item.Unit.Kind == "원고");
        actions.Children.Add(import);
        if (!empty) actions.Children.Add(RegistrationButton(head, false, !canCreate));
        if (canCreate) actions.Children.Add(head.AddButton("새 작품 만들기", () => Navigate(Screen.Studio), ButtonKind.Primary));
        page.Children.Add(ActionBar(head.AddLine("보관함", Look.PageTitle, Look.Text, FontWeight.Bold), actions));

        if (empty)
        {
            _libraryQuery = "";
            LibrarySearch = new();
            if (project != null)
                actions.Children.Insert(0, head.AddButton("프로젝트 편집", () => Navigate(Screen.Workbench), ButtonKind.Text));
            AddLibraryMessages(page, head, library.Problems);
            var buttons = Across(8);
            buttons.Children.Add(RegistrationButton(head, false, true));
            buttons.Children.Add(SourceButton(head, project));
            if (session.MarketContents().Items.Count > 0)
                buttons.Children.Add(head.AddButton("마켓 둘러보기", () => { _marketQuery = ""; Navigate(Screen.Market); }, ButtonKind.Text));
            page.Children.Add(CollectionPrompt("보관함이 비어 있습니다",
                "PNG 그림, WAV 소리 또는 Story Director 원고를 여기에 끌어 놓으세요.", buttons));
            return Page(page, top: 24);
        }
        if (!canCreate && !_fromProject)
            page.Children.Add(head.AddLine("새 작품을 만들려면 원고 한 편을 보관함에 담으세요.", Look.BodySize, Look.Dim));

        StackPanel context = new() { Spacing = 3 };
        context.Children.Add(Trim(head.AddLine(project?.Name ?? "프로젝트를 선택하세요", Look.SectionTitle, Look.Text, FontWeight.SemiBold)));
        context.Children.Add(Trim(head.AddLine(project?.Folder ?? "프로젝트를 열면 보관함에 담거나 꺼낼 수 있습니다.", Look.Caption, Look.Dim)));
        StackPanel links = Across(8);
        if (project != null) links.Children.Add(head.AddButton("프로젝트 편집", () => Navigate(Screen.Workbench), ButtonKind.Link));
        Button choose;
        var available = session.ProjectRows().Where(row => row.CanOpen && row.Folder != project?.Folder).ToList();
        if (available.Count > 0)
        {
            MenuFlyout menu = new();
            foreach (var row in available)
            {
                var option = head.AddMenuItem(menu, row.Name, () =>
                {
                    if (_fromProject) { OpenLibrarySource(row.Folder); return; }
                    if (!CanChangeProject(row.Folder)) return;
                    var result = session.OpenProject(row.Folder);
                    if (result.Problem != null) SetStatus(result.Problem);
                    Rebuild();
                });
                ToolTip.SetTip(option, row.Folder);
            }
            head.AddMenuItem(menu, "프로젝트 목록으로", () => Navigate(Screen.Projects));
            StackPanel label = Across(6);
            label.Children.Add(Look.Label("프로젝트 선택", Look.Detail, Look.Text));
            label.Children.Add(Look.Icon(Look.DownIcon, Look.Soft, 14));
            choose = Look.Paint(new Button { Content = label, Flyout = menu, MinHeight = Look.RowButton }, ButtonKind.Outline);
            Avalonia.Automation.AutomationProperties.SetName(choose, "프로젝트 선택");
        }
        else
        {
            choose = head.AddButton("프로젝트 선택", () => Navigate(Screen.Projects));
        }
        choose.IsEnabled = !_libraryBusy;
        links.Children.Add(choose);
        var projectBox = Look.Frame(ActionBar(context, links), Look.Panel);
        projectBox.Padding = Look.RowPadding;
        page.Children.Add(projectBox);

        void Tab(bool fromProject)
        {
            _fromProject = fromProject;
            _libraryQuery = "";
            _libraryNotice = null;
            Rebuild();
        }

        StackPanel tabs = Across(6);
        foreach (bool source in new[] { false, true })
        {
            var button = head.AddButton(source ? "프로젝트에서 담기" : "보관한 항목", () => Tab(source), ButtonKind.Text);
            button.IsEnabled = !source || project != null;
            if (source == _fromProject)
            {
                button.Resources["ButtonBackground"] = Look.Selected;
                button.Resources["ButtonForeground"] = Look.Accent;
                button.FontWeight = FontWeight.SemiBold;
            }
            tabs.Children.Add(button);
        }
        List<(ContentUnit Unit, LibraryItem? Item)> rows = [];
        IReadOnlyList<string> problems;
        if (_fromProject && project != null)
        {
            var source = session.ProjectContents(project.Folder);
            foreach (var unit in source.Items) rows.Add((unit, null));
            problems = source.Problems;
        }
        else
        {
            _received.Clear();
            foreach (var part in library.Items)
            {
                if (part.Source != null) _received.Add(part.Item.Id, part.Source);
                rows.Add((part.Item.Unit, part.Item));
            }
            problems = library.Problems;
        }
        if (rows.Count == 0)
        {
            _libraryQuery = "";
            LibrarySearch = new();
            page.Children.Add(tabs);
            AddLibraryMessages(page, head, problems);
            var other = Across(8);
            var browse = head.AddButton("다른 프로젝트 열기…", PickLibrarySource);
            browse.IsEnabled = !_libraryBusy;
            other.Children.Add(browse);
            page.Children.Add(CollectionPrompt("담을 수 있는 항목이 없습니다",
                "프로젝트에서 시나리오를 작성하거나 원고와 에셋이 있는 다른 프로젝트를 여세요.", other));
            return Page(page, top: 24);
        }
        LibrarySearch = CollectionSearch("이름 · 종류 · 창작자 검색", _libraryQuery);
        page.Children.Add(ActionBar(tabs, LibrarySearch));
        AddLibraryMessages(page, head, problems);
        HashSet<string> listed = _fromProject ? [] : session.MarketContents().Items.Select(o => o.Item.Id).ToHashSet();
        var noResults = SearchPrompt(LibrarySearch);
        StackPanel list = new();
        page.Children.Add(Look.Frame(list, Look.Panel));
        void Filter()
        {
            list.Children.Clear();
            _libraryRows.Clear();
            string query = _libraryQuery.Trim();
            var matches = rows.Where(r => $"{r.Unit.Kind} {r.Unit.Target} {(r.Item == null ? null : _received.GetValueOrDefault(r.Item.Id))}".Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                list.Children.Add(noResults);
                return;
            }
            var summary = Look.Label($"{(_fromProject ? "프로젝트 항목" : "패키지")}  {matches.Count}개", Look.Detail, Look.Dim);
            summary.Margin = Look.HeaderPadding;
            list.Children.Add(new Border { Background = Look.PanelHead, Child = summary });
            foreach (var (unit, item) in matches)
                list.Children.Add(LibraryRow(project, unit, item, item != null && listed.Contains(item.Id)));
        }
        LibrarySearch.TextChanged += (sender, _) =>
        {
            if (sender != LibrarySearch || _screen != Screen.Library) return;
            _libraryQuery = LibrarySearch.Text ?? "";
            Filter();
        };
        Filter();
        var scroll = Page(page, top: 24);
        scroll.Tag = (Screen.Library, project?.Folder, _fromProject, _libraryQuery);
        if (_body.Child is ScrollViewer previous && Equals(previous.Tag, scroll.Tag))
        {
            Vector offset = previous.Offset;
            scroll.Loaded += (_, _) => scroll.Offset = offset;
        }
        return scroll;
    }

    private void AddLibraryMessages(StackPanel page, CardView head, IReadOnlyList<string> problems)
    {
        if (_libraryNotice != null)
            page.Children.Add(head.AddLine(_libraryNotice, Look.Detail, _libraryFailed ? Look.Blocked : Look.OkText));
        if (problems.Count == 0) return;
        var warning = head.AddLine($"읽기 문제 {problems.Count}건 · {problems[0]}", Look.Detail, Look.TodoText);
        ToolTip.SetTip(warning, string.Join("\n", problems));
        page.Children.Add(warning);
    }

    private Button SourceButton(CardView head, ProjectView? project)
    {
        var button = project == null
            ? head.AddButton("프로젝트 폴더 선택…", PickLibrarySource, ButtonKind.Outline)
            : head.AddButton("프로젝트에서 담기", () => ShowSource(project), ButtonKind.Outline);
        button.IsEnabled = !_libraryBusy;
        return button;
    }

    private void PickLibrarySource() => PickAndRun("원고와 에셋을 가져올 프로젝트 폴더 선택", OpenLibrarySource);

    internal void OpenLibrarySource(string folder)
    {
        if (!CanChangeProject(folder)) return;
        var read = _session!.OpenProject(folder);
        if (read.Project == null) { SetStatus(read.Problem ?? "프로젝트를 열 수 없습니다."); return; }
        ShowSource(read.Project);
    }

    private void ShowSource(ProjectView project)
    {
        _libraryProject = project.Folder;
        _fromProject = true;
        _libraryQuery = "";
        _libraryNotice = null;
        Navigate(Screen.Library);
    }

    private TextBox CollectionSearch(string hint, string query) => Look.PaintBox(new TextBox
    {
        PlaceholderText = hint, Text = query, Width = _narrow ? 190 : 260,
        Height = Look.CommandHeight, VerticalContentAlignment = VerticalAlignment.Center,
        InnerLeftContent = new Border { Padding = new Thickness(10, 0, 0, 0), Child = Look.Icon(Look.SearchIcon, Look.Faint, 16) },
    });

    private static Border SearchPrompt(TextBox search)
    {
        var actions = Across(8);
        var clear = Look.Paint(new Button { Content = "검색 지우기", MinHeight = Look.RowButton }, ButtonKind.Outline);
        clear.Click += (_, _) => { search.Text = ""; search.Focus(); };
        actions.Children.Add(clear);
        return CollectionPrompt("검색 결과가 없습니다", "다른 검색어를 입력하거나 전체 목록을 확인하세요.", actions);
    }

    private static Border CollectionPrompt(string title, string help, StackPanel actions)
    {
        var heading = Look.Label(title, Look.SectionTitle, Look.Text, FontWeight.SemiBold);
        var detail = Look.Label(help, Look.BodySize, Look.Dim);
        heading.TextAlignment = detail.TextAlignment = TextAlignment.Center;
        detail.TextWrapping = TextWrapping.Wrap;
        actions.HorizontalAlignment = HorizontalAlignment.Center;
        actions.Margin = new Thickness(0, 12, 0, 0);
        var panel = Look.Frame(new StackPanel { Spacing = 8, Children = { heading, detail, actions } }, Look.Panel);
        panel.Padding = new Thickness(24, 48);
        return panel;
    }

    private static DockPanel ActionBar(Control left, Control right)
    {
        DockPanel.SetDock(right, Dock.Right);
        right.Margin = new Thickness(12, 0, 0, 0);
        return new DockPanel { Children = { right, left } };
    }

    private Control LibraryRow(ProjectView? project, ContentUnit unit, LibraryItem? item, bool listed)
    {
        CardView view = new(unit.Target);
        _libraryRows.Add(view);
        DockPanel detail = new();
        Border kind = view.AddBadge(unit.Kind);
        kind.Margin = new Thickness(0, 0, 16, 0);
        kind.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(kind, Dock.Left);
        detail.Children.Add(kind);
        if (item != null)
        {
            string size = item.Bytes >= 1048576 ? $"{item.Bytes / 1048576d:0.#} MiB"
                : item.Bytes >= 1024 ? $"{item.Bytes / 1024d:0.#} KiB" : $"{item.Bytes} B";
            var info = view.AddLine($"{item.Count}개 파일 · {size}", Look.Caption, Look.Dim);
            ToolTip.SetTip(info, item.FileName);
            info.Margin = new Thickness(8, 0);
            DockPanel.SetDock(info, Dock.Right);
            detail.Children.Add(info);
        }
        var source = item == null ? null : _received.GetValueOrDefault(item.Id);
        var title = Trim(view.AddLine(source == null ? unit.Name : $"{source.Title} · {source.Creator}", Look.BodySize, Look.Text, FontWeight.SemiBold));
        var path = Trim(view.AddLine((source?.Terms ?? unit.Target) + (item == null ? "" : $"   ·   {item.Id[..8]}"), Look.Caption, Look.Faint), source?.Terms ?? item?.FileName ?? unit.Target);
        detail.Children.Add(new StackPanel { Spacing = 3, Children = { title, path } });
        (string? problem, bool exists) = project == null ? ("프로젝트를 선택하세요.", false)
            : item == null ? (null, false) : LauncherSession.ContentConflict(project.Folder, unit);
        string label = item == null ? "보관함에 담기" : exists ? "같은 이름 있음"
            : problem != null && project != null ? "복사 불가" : "꺼내기";
        Button action = view.AddButton(label, () =>
        {
            if (project == null || problem != null || _libraryBusy) return;
            LibraryTask = item == null
                ? Transfer(() => _session!.StoreContent(project.Folder, unit), "보관함에 담았습니다", project.Folder)
                : Transfer(() => _session!.ApplyContent(project.Folder, item), unit.IsPlayer ? "프로젝트 편집 화면의 Player 템플릿에서 사용할 Player를 선택하세요" : $"‘{project.Name}’에 복사했습니다", project.Folder);
        });
        action.IsEnabled = problem == null && !_libraryBusy;
        action.MinWidth = 100;
        var buttons = Across(6);
        if (listed && item != null && source == null)
        {
            var state = view.AddLine("마켓 등록됨", Look.Caption, Look.OkText);
            state.Margin = new Thickness(8, 0);
            buttons.Children.Add(state);
        }
        else if (item != null && source == null)
        {
            var publish = view.AddButton("마켓 등록", () => OpenRegistration(true, item), ButtonKind.Text);
            publish.IsEnabled = !_libraryBusy && !_marketBusy;
            buttons.Children.Add(publish);
        }
        buttons.Children.Add(action);
        var buttonHost = new Border { Child = buttons };
        ToolTip.SetTip(buttonHost, problem ?? (item == null ? "독립된 패키지로 저장합니다." : $"복사할 위치 · {project?.Name}/{unit.Target}"));
        view.Root = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Look.Line, Padding = Look.RowPadding,
            Child = ActionBar(detail, buttonHost),
        };
        return view.Root;
    }

    private async void PickPackage()
    {
        if (_libraryBusy) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "보관함에 등록할 패키지 선택", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("KED 패키지") { Patterns = ["*.kedpack"] }],
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
            {
                _fromProject = false;
                _libraryQuery = "";
                LibraryTask = Transfer(() => _session!.ImportPackage(path), "보관함에 등록했습니다", _libraryProject);
                await LibraryTask;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            SetStatus(e.Message);
        }
    }

    private async Task Transfer(Func<LibraryResult> operation, string success, string? project)
    {
        _libraryBusy = true;
        _libraryFailed = false;
        _libraryNotice = "패키지를 확인하고 있습니다…";
        Rebuild();
        try
        {
            var result = await Task.Run(operation);
            _libraryFailed = result.Problem != null;
            _libraryNotice = result.Problem ?? $"{result.Item!.Unit.Name} · {success}.";
            SetStatus(_libraryNotice);
            if (_libraryProject != project) _libraryNotice = null;
        }
        finally
        {
            _libraryBusy = false;
            if (_screen == Screen.Library) Rebuild();
        }
    }
}
