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
    private string? _sourceFolder;
    private (string Path, StudioPart Data)? _sourcePackage;
    private string? _selectedMaterial;
    private string _libraryQuery = "";
    private string _libraryKind = "모든 종류";
    private readonly HashSet<StudioPart> _checkedParts = [];
    private readonly Dictionary<string, string> _copyProblems = [];
    private ProjectView? _checkedProject;
    private readonly Dictionary<string, Listing> _received = [];
    private readonly Dictionary<string, string> _storyTitles = [];
    private string? _libraryProject;
    private string? _libraryNotice;
    private bool _libraryBusy;
    private bool _libraryFailed;

    internal Task LibraryTask { get; private set; } = Task.CompletedTask;
    internal IReadOnlyList<CardView> LibraryRows => _libraryRows;
    internal CardView LibraryHead { get; private set; } = new("library");
    internal TextBox LibrarySearch { get; private set; } = new();

    private void SelectSource(string? folder = null, (string Path, StudioPart Data)? package = null)
    {
        _sourceFolder = folder;
        _sourcePackage = package;
        _selectedMaterial = null;
        _libraryKind = "모든 종류";
        _checkedParts.Clear();
        _copyProblems.Clear();
        _libraryQuery = "";
        _libraryNotice = null;
    }

    private Control BuildLibrary()
    {
        var session = _session!;
        var project = session.Project()?.Project;
        var library = session.StudioContents();
        var projects = session.ProjectRows().Where(row => row.CanOpen).ToList();
        if (_libraryProject != project?.Folder)
        {
            _libraryProject = project?.Folder;
            SelectSource();
        }
        if (_checkedProject?.Folder != project?.Folder || _checkedProject?.Manifest != project?.Manifest)
        {
            _checkedParts.Clear();
            _copyProblems.Clear();
            _checkedProject = project;
        }
        var head = LibraryHead = new("library");
        var header = new StackPanel { Spacing = 12, Margin = new Thickness(18, 14) };
        var actions = Across(6);
        actions.Children.Add(RegistrationButton(head));
        var package = head.AddButton("패키지 열기…", PickPackage);
        ToolTip.SetTip(package, "출처가 포함된 .kedpack 파일을 확인한 뒤 프로젝트에 복사하거나 보관할 수 있습니다.");
        actions.Children.Add(package);
        if (library.Items.Any(p => p.Item.Unit.IsStory))
            actions.Children.Add(head.AddButton("보관함에서 조합…", () => Navigate(Screen.Studio), ButtonKind.Text));
        actions.Children.Add(head.AddButton("돌아가기", () => Navigate(_importReturn)));
        header.Children.Add(ActionBar(head.AddLine("보관함", 18, Look.Text, FontWeight.SemiBold), actions));

        var menu = new MenuFlyout();
        head.AddMenuItem(menu, "보관한 자료", () => { SelectSource(); Rebuild(); });
        foreach (var row in projects)
        {
            string label = row.Folder == project?.Folder ? "현재 프로젝트 · " + row.Name : row.Name;
            var item = head.AddMenuItem(menu, label, () => OpenLibrarySource(row.Folder));
            ToolTip.SetTip(item, row.Folder);
        }
        head.AddMenuItem(menu, "프로젝트 폴더 선택…", PickLibrarySource);
        head.AddMenuItem(menu, "패키지 열기…", PickPackage);
        var origin = _sourceFolder ?? _sourcePackage?.Path;
        string sourceName = _sourceFolder != null ? projects.FirstOrDefault(p => p.Folder == _sourceFolder)?.Name ?? Path.GetFileName(_sourceFolder)
            : _sourcePackage is { } opened ? Path.GetFileName(opened.Path) : "보관한 자료";
        var selector = Look.Paint(new Button
        {
            Content = AcrossLabel(sourceName), Flyout = menu, MinHeight = Look.RowButton, MaxWidth = _narrow ? 165 : 250,
        }, ButtonKind.Outline);
        Avalonia.Automation.AutomationProperties.SetName(selector, "가져올 곳 · " + sourceName);
        var line = Across(9);
        line.Children.Add(Look.Label("가져올 곳", Look.Detail, Look.Dim));
        line.Children.Add(selector);
        if (origin != null)
            line.Children.Add(head.AddButton("보관함으로", () => { SelectSource(); Rebuild(); }, ButtonKind.Link));
        DockPanel.SetDock(line, Dock.Left);
        var path = origin == null ? (Control)head.AddButton("보관함 폴더 보기", () =>
        {
            if (session.ShowLibrary() is { } error) SetStatus(error);
        }, ButtonKind.Text) : Trim(head.AddLine(ProjectRow.ShortPath(origin, _narrow ? 28 : 58), Look.Caption, Look.Dim), origin);
        path.HorizontalAlignment = HorizontalAlignment.Left;
        path.Margin = new Thickness(12, 0, 0, 0);
        LibrarySearch = CollectionSearch("이름 · 종류 · 창작자 검색", _libraryQuery);
        header.Children.Add(ActionBar(new DockPanel { Children = { line, path } }, LibrarySearch));
        _received.Clear();
        _storyTitles.Clear();
        List<(ContentUnit Unit, LibraryItem? Item)> rows = [];
        IReadOnlyList<string> problems = [];
        if (_sourceFolder != null)
        {
            var source = session.ProjectContents(_sourceFolder);
            foreach (var unit in source.Items) rows.Add((unit, null));
            problems = source.Problems;
        }
        else
        {
            IEnumerable<StudioPart> parts = _sourcePackage is { } picked ? [picked.Data] : library.Items;
            foreach (var part in parts)
            {
                if (part.Item.Unit.IsStory) _storyTitles[part.Item.Id] = _sourcePackage == null
                    ? session.StoryTitle(part) : part.Source?.Title ?? $"원고 {part.Item.Id[..8]}";
                if (part.Source != null) _received[part.Item.Id] = part.Source;
                rows.Add((part.Item.Unit, part.Item));
            }
            if (_sourcePackage == null) problems = library.Problems;
        }
        bool local = origin == null;
        var partsById = library.Items.ToDictionary(p => p.Item.Id);
        var kinds = new[] { "모든 종류" }.Concat(rows.Select(r => r.Unit.Kind).Distinct()).ToArray();
        if (!kinds.Contains(_libraryKind)) _libraryKind = kinds[0];
        var kind = Look.PaintCombo(new ComboBox { ItemsSource = kinds, SelectedItem = _libraryKind, Width = 126 });
        Avalonia.Automation.AutomationProperties.SetName(kind, "종류 필터");
        var count = head.AddLine("", Look.Detail, Look.Text);
        var filters = Across(10);
        filters.Children.Add(kind);
        filters.Children.Add(count);
        var copy = head.AddButton("선택 항목 복사", () =>
        {
            if (local && head == LibraryHead && project != null && !_libraryBusy && _checkedParts.Count > 0 && IsCurrent(project.Folder))
                LibraryTask = CopySelection(project, _checkedParts.ToArray());
        }, ButtonKind.Primary);
        copy.IsVisible = local && project != null;
        var controls = ActionBar(filters, copy);
        if (local)
        {
            var target = head.AddLine(project == null ? "열린 작품 없음 · 보관만 가능합니다."
                : $"복사 대상  ·  {project.Name}  ·  {project.Folder}  ·  같은 이름은 건너뜁니다.", Look.Detail, Look.Soft);
            target.TextWrapping = TextWrapping.Wrap;
            header.Children.Add(target);
        }
        header.Children.Add(controls);
        void Selection(int visible)
        {
            count.Text = $"자료 {visible}개" + (copy.IsVisible ? $"   ·   선택 {_checkedParts.Count}개" : "");
            if (copy.IsVisible) copy.Content = $"선택 {_checkedParts.Count}개 복사";
            copy.IsEnabled = !_libraryBusy && _checkedParts.Count > 0;
        }
        AddLibraryMessages(header, head, problems);
        DockPanel.SetDock(header, Dock.Top);
        var list = new StackPanel();
        var preview = new ScrollViewer();
        var inspector = new Border { Child = preview, Background = Look.Panel, BorderBrush = Look.Line, BorderThickness = new Thickness(1, 0, 0, 0) };
        Grid.SetColumn(inspector, 1);
        var split = new Grid { ColumnDefinitions = new(_narrow ? "*,300" : "1.65*,*") };
        var scroll = new ScrollViewer { Content = list };
        split.Children.Add(scroll);
        split.Children.Add(inspector);
        var page = new DockPanel { Children = { header, split }, IsEnabled = !_libraryBusy };
        var conflict = project == null ? null : LauncherSession.ReviewDestinations(project.Folder);
        void Filter()
        {
            list.Children.Clear();
            _libraryRows.Clear();
            string query = _libraryQuery.Trim();
            var matches = rows.Where(r => (_libraryKind == kinds[0] || r.Unit.Kind == _libraryKind) && $"{r.Unit.Kind} {r.Unit.Target} {(r.Item == null ? null : _storyTitles.GetValueOrDefault(r.Item.Id))} {r.Item?.Id} {(r.Item == null ? null : _received.GetValueOrDefault(r.Item.Id))}".Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
            if (local) _checkedParts.IntersectWith(matches.Select(m => partsById[m.Item!.Id]));
            Selection(matches.Count);
            if (matches.Count == 0)
            {
                preview.Content = null;
                if (rows.Count > 0) list.Children.Add(SearchPrompt(LibrarySearch));
                else
                {
                    var other = Across(8);
                    if (local) other.Children.Add(head.AddButton("파일 선택…", () => OpenRegistration(), ButtonKind.Primary));
                    other.Children.Add(head.AddButton("다른 프로젝트 열기…", PickLibrarySource));
                    list.Children.Add(CollectionPrompt(_sourceFolder != null ? "가져올 항목이 없습니다" : "보관한 자료가 없습니다",
                        "파일 가져오기에서 PNG와 WAV를 여러 개 선택하거나 여기로 끌어 놓으세요. 원고와 .kedpack은 한 개씩 여세요.", other));
                }
                return;
            }
            string Key((ContentUnit Unit, LibraryItem? Item) m) => m.Item?.Id ?? m.Unit.Target;
            int selected = Math.Max(0, matches.FindIndex(m => Key(m) == _selectedMaterial));
            var details = new List<Control>();
            void Select(int index)
            {
                var previous = (Button)_libraryRows[selected].Root;
                previous.Background = Look.Transparent;
                Avalonia.Automation.AutomationProperties.SetItemStatus(previous, "");
                selected = index;
                _selectedMaterial = Key(matches[index]);
                var next = (Button)_libraryRows[selected].Root;
                next.Background = Look.Selected;
                Avalonia.Automation.AutomationProperties.SetItemStatus(next, "선택한 자료");
                preview.Content = details[index];
                preview.ScrollToHome();
            }
            foreach (var (unit, item) in matches)
            {
                int index = details.Count;
                var part = local ? partsById[item!.Id] : _sourcePackage?.Data;
                var row = LibraryRow(project, unit, part, conflict?.Invoke(unit) ?? default, () => Select(index), out var detail);
                details.Add(detail);
                if (!copy.IsVisible || part == null || item == null) { list.Children.Add(row); continue; }
                var check = new CheckBox { IsChecked = _checkedParts.Contains(part), Margin = new Thickness(12, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center };
                Avalonia.Automation.AutomationProperties.SetName(check, $"복사 선택 · {unit.Target} · {item.Id[..8]}");
                check.IsCheckedChanged += (_, _) =>
                {
                    if (_libraryBusy || head != LibraryHead) return;
                    if (check.IsChecked == true) _checkedParts.Add(part);
                    else _checkedParts.Remove(part);
                    Selection(matches.Count);
                };
                DockPanel.SetDock(check, Dock.Left);
                list.Children.Add(new DockPanel { Children = { check, row } });
            }
            Select(selected);
        }
        kind.SelectionChanged += (_, _) =>
        {
            if (head != LibraryHead || kind.SelectedItem is not string value) return;
            _libraryKind = value;
            Filter();
        };
        LibrarySearch.TextChanged += (sender, _) =>
        {
            if (sender != LibrarySearch || _screen != Screen.Library) return;
            _libraryQuery = LibrarySearch.Text ?? "";
            Filter();
        };
        Filter();
        return page;
    }

    private static Control AcrossLabel(string name)
    {
        var arrow = Look.Icon(Look.DownIcon, Look.Soft, 14);
        DockPanel.SetDock(arrow, Dock.Right);
        arrow.Margin = new Thickness(10, 0, 0, 0);
        return new DockPanel { Children = { arrow, Trim(Look.Label(name, Look.Detail, Look.Text)) } };
    }

    private void AddLibraryMessages(StackPanel page, CardView head, IReadOnlyList<string> problems)
    {
        if (_libraryNotice != null)
        {
            var notice = head.AddLine(_libraryNotice, Look.Detail, _libraryFailed ? Look.TodoText : Look.OkText);
            notice.TextWrapping = TextWrapping.Wrap;
            notice.MaxLines = 2;
            ToolTip.SetTip(notice, _libraryNotice);
            page.Children.Add(notice);
        }
        if (problems.Count == 0) return;
        var warning = head.AddLine($"읽기 문제 {problems.Count}건 · {problems[0]}", Look.Detail, Look.TodoText);
        ToolTip.SetTip(warning, string.Join("\n", problems));
        page.Children.Add(warning);
    }

    private void PickLibrarySource() => PickAndRun("원고와 에셋을 가져올 프로젝트 폴더 선택", OpenLibrarySource);

    internal void OpenLibrarySource(string folder)
    {
        if (_libraryBusy || _screen != Screen.Library) return;
        var read = _session!.ReadEditableProject(folder);
        if (read.Project == null) { SetStatus(read.Problem ?? "프로젝트를 읽을 수 없습니다."); return; }
        SelectSource(read.Project.Folder);
        Rebuild();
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

    private Control LibraryRow(ProjectView? project, ContentUnit unit, StudioPart? part,
        (string? Problem, bool Exists) conflict, Action select, out Control detail)
    {
        var item = part?.Item;
        var view = new CardView(unit.Target) { Primary = select };
        _libraryRows.Add(view);
        var source = part?.Source;
        string name = source == null ? unit.Name : $"{source.Title} · {source.Creator}";
        if (item != null && unit.IsStory) name = _storyTitles[item.Id];
        var summary = new StackPanel { Spacing = 3 };
        summary.Children.Add(Trim(view.AddLine(name, Look.BodySize, Look.Text, FontWeight.SemiBold)));
        string subtitle = item != null && unit.IsStory ? $"{source?.Creator ?? "직접 등록"} · {item.Id[..8]}" : unit.Target;
        if (item != null && !unit.IsStory) subtitle += $"  ·  {item.Id[..8]}";
        summary.Children.Add(Trim(view.AddLine(subtitle, Look.Caption, Look.Dim), unit.Target));
        if (item != null && _copyProblems.TryGetValue(item.Id, out var error))
            summary.Children.Add(Trim(view.AddLine(error, Look.Detail, Look.TodoText), error));
        var button = Look.Paint(new Button
        {
            Content = ActionBar(summary, view.AddLine(unit.Kind, Look.Detail, Look.Soft)),
            Padding = Look.RowPadding, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }, ButtonKind.Text);
        button.BorderThickness = new Thickness(0, 0, 0, 1);
        button.BorderBrush = Look.Line;
        button.CornerRadius = default;
        Avalonia.Automation.AutomationProperties.SetName(button, $"{unit.Kind} · {name}");
        button.Click += (_, _) => select();
        view.Root = button;
        var panel = new StackPanel { Margin = new Thickness(16), Spacing = 12 };
        detail = panel;
        void Line(string text, IBrush color, double size = 13)
        {
            var line = view.AddLine(text, size, color);
            line.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(line);
        }
        if (unit.Kind != "인물" && item != null && _sourcePackage == null)
            panel.Children.Add(WithCover(Look.Label(unit.Kind + " · " + item.Id[..8], Look.Detail, Look.Soft), item));
        Line(name, Look.Text, Look.SectionTitle);
        if (unit.Kind == "인물")
        {
            panel.Spacing = 8;
            panel.Children.Add(PortraitDetail(unit, _sourceFolder, item, _sourcePackage?.Path));
            Line("표정 선택은 미리보기용입니다. 보관·복사는 모든 의상과 표정, 저장된 설정을 포함한 인물 단위로 진행합니다.", Look.Soft);
        }
        if (item != null && _copyProblems.TryGetValue(item.Id, out var problemText)) Line(problemText, Look.TodoText);
        if (item != null) Line($"{item.Count}개 파일 · {item.Bytes:N0} B · {item.Id[..8]}", Look.Dim);
        if (source != null && unit.IsStory) Line($"원본 · {source.Title} · {source.Creator}", Look.Soft);
        if (source != null) Line("원본 기록 · " + source.Terms, Look.Soft);
        if (item != null && unit.IsStory && _sourcePackage == null && _sourceFolder == null)
        {
            var title = new TextBox { Text = name, MaxLength = 80, PlaceholderText = "원고 표시 이름" };
            Avalonia.Automation.AutomationProperties.SetName(title, "원고 표시 이름");
            panel.Children.Add(title);
            panel.Children.Add(view.AddButton("표시 이름 저장", () =>
            {
                if (_libraryBusy || _screen != Screen.Library) return;
                var value = title.Text ?? "";
                _libraryQuery = "";
                LibraryTask = Transfer(() => _session!.RenameStory(item, value), "표시 이름을 저장했습니다", project?.Folder);
            }));
        }
        Line("대상 작품　" + (project?.Name ?? "열린 프로젝트 없음"), Look.Text);
        if (project != null)
        {
            var target = Path.GetFullPath(Path.Combine(project.Folder, unit.Target));
            Line(ProjectRow.ShortPath(target, _narrow ? 38 : 62), Look.Dim, Look.Caption);
            ToolTip.SetTip(panel.Children[^1], target);
        }
        var actions = new WrapPanel();
        panel.Children.Add(actions);
        var folder = _sourceFolder;
        var package = _sourcePackage;
        bool local = string.Equals(project?.Folder, folder, StringComparison.OrdinalIgnoreCase) && folder != null;
        if (project != null && !local)
        {
            var (problem, exists) = conflict;
            var copy = view.AddButton(exists ? "같은 이름 있음" : problem != null ? "복사 불가" : "이 작품에 복사", () =>
            {
                if (problem != null || _libraryBusy || !IsCurrent(project.Folder)) return;
                LibraryTask = Transfer(() => folder != null ? _session!.CopyProjectContent(folder, project.Folder, unit)
                    : package is { } selected ? _session!.CopyPackage(selected.Path, project.Folder, selected.Data)
                    : _session!.ApplyReviewedContent(project, part!), $"‘{project.Name}’에 복사했습니다", project.Folder);
            }, folder == null && package == null ? ButtonKind.Outline : ButtonKind.Primary);
            copy.IsEnabled = problem == null;
            copy.Margin = new Thickness(0, 0, 6, 6);
            actions.Children.Add(copy);
            if (problem != null) Line(exists && unit.Kind == "인물"
                ? "같은 키의 인물이 있습니다. 기존 인물을 덮어쓰거나 의상을 합치지 않습니다."
                : problem, Look.TodoText);
        }
        if (folder != null || package != null)
        {
            var keep = view.AddButton("보관함에 담기", () =>
            {
                if (_libraryBusy) return;
                LibraryTask = Transfer(() => folder != null ? _session!.StoreContent(folder, unit)
                    : _session!.ImportPackage(package!.Value.Path, package.Value.Data), "보관함에 담았습니다", project?.Folder);
            });
            keep.Margin = new Thickness(0, 0, 0, 6);
            actions.Children.Add(keep);
        }
        if (project == null)
            actions.Children.Add(view.AddButton("프로젝트 목록", () => Navigate(Screen.Projects)));
        return button;
    }

    private bool IsCurrent(string folder)
    {
        if (_session?.Project()?.Project?.Folder == folder && _screen == Screen.Library && !_session.Saving) return true;
        SetStatus("작업 대상과 저장 상태를 다시 확인하세요.");
        Rebuild();
        return false;
    }

    internal void OpenPackage(string path)
    {
        var (part, problem) = LauncherSession.InspectPackage(path);
        if (part == null) { SetStatus(problem!); return; }
        SelectSource(package: (path, part));
        Rebuild();
    }

    private async void PickPackage()
    {
        if (_libraryBusy) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "가져올 패키지 선택", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("KED 패키지") { Patterns = ["*.kedpack"] }],
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
            {
                OpenPackage(path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            SetStatus(e.Message);
        }
    }

    private async Task CopySelection(ProjectView project, StudioPart[] selected)
    {
        _libraryBusy = true;
        _libraryFailed = false;
        _libraryNotice = $"‘{project.Name}’에 {selected.Length}개 복사 중…";
        Rebuild();
        try
        {
            int success = 0, skip = 0, failed = 0;
            var warnings = new List<string>();
            foreach (var part in selected)
            {
                var result = await Task.Run(() => _session!.ApplyReviewedContent(project, part));
                if (result.Problem == null)
                {
                    success++;
                    _checkedParts.Remove(part);
                    _copyProblems.Remove(part.Item.Id);
                    warnings.AddRange(result.Warnings);
                }
                else
                {
                    if (result.Skipped) skip++;
                    else failed++;
                    _copyProblems[part.Item.Id] = result.Problem;
                }
            }
            _libraryFailed = failed + skip > 0;
            _libraryNotice = $"‘{project.Name}’에 복사 · 성공 {success} · 건너뜀 {skip} · 실패 {failed}";
            if (warnings.Count > 0) _libraryNotice += " · " + string.Join(" · ", warnings.Distinct());
            SetStatus(_libraryNotice);
        }
        finally
        {
            _libraryBusy = false;
            if (_screen == Screen.Library) Rebuild();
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
            _libraryNotice = result.Problem ?? (result.Item!.Unit.IsStory ? $"원고 · {success}." : $"{result.Item.Unit.Name} · {success}.");
            _libraryNotice += result.WarningText;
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
