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

// 프로젝트 목록(docs/SPEC.md §8.4) — 기억하는 프로젝트가 한 줄씩. 줄을 열면(두 번 누르기 · Enter) 그 프로젝트의 작업대로 간다.
// 견본은 목록의 한 줄이다 — 새 견본이 있으면 그 줄 아래에 알림 줄과 「견본 새로 받기」. 주된 동작은 「새 프로젝트」.
public sealed partial class MainWindow
{
    private readonly List<CardView> _projectRows = [];
    private readonly TextBox _search = Look.PaintBox(new TextBox
    {
        PlaceholderText = "프로젝트 · 이야기 · 경로 검색",
        Width = 240,
        Height = Look.CommandHeight,
        FontSize = 13,
        VerticalContentAlignment = VerticalAlignment.Center,
        InnerLeftContent = new Border { Padding = new Thickness(10, 0, 0, 0), Child = Look.Icon(Look.SearchIcon, Look.Faint, 16, 2) },
    });

    private CardView _projectsHead = new(string.Empty);
    private CardView? _projectsEmpty;
    private CardView? _selectedRow;
    private StackPanel? _rowsHost;
    private IReadOnlyList<ProjectRow> _rows = [];
    private bool _searchWired;

    /// <summary>목록의 머리 — 「폴더 추가」 · 「새 프로젝트」 · (견본이 목록에 없으면) 「견본 열기」.</summary>
    internal CardView ProjectsHead => _projectsHead;

    /// <summary>목록의 줄 — 마지막에 연 차례, 찾기 칸에 맞는 것만. <see cref="CardView.Tool"/>이 프로젝트 폴더다.</summary>
    internal IReadOnlyList<CardView> ProjectRows => _projectRows;

    /// <summary>찾기 칸 — 이름이나 자리로 줄을 거른다.</summary>
    internal TextBox ProjectSearch => _search;

    /// <summary>빈 상태(기억하는 프로젝트가 없다) — 「새 프로젝트」 · 「견본 열기」 · 「폴더 추가」. 그 밖에는 <c>null</c>.</summary>
    internal CardView? ProjectsEmpty => _projectsEmpty;

    private void ClearProjectHandles()
    {
        _projectRows.Clear();
        _projectsHead = new CardView(string.Empty);
        _projectsEmpty = null;
        _selectedRow = null;
        _rowsHost = null;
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

        if (folders.Count == 1)
        {
            OpenProjectFolder(folders[0]);
            return _screen == Screen.Workbench;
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

    private Control BuildProjectList()
    {
        _rows = _session!.ProjectRows();

        if (_rows.Count == 0)
        {
            return BuildProjectsEmpty();
        }

        CardView head = _projectsHead;
        StackPanel page = new() { Spacing = Look.SectionGap };

        if (!_searchWired)
        {
            // 찾기 칸은 화면을 다시 지어도 같은 것이다 — 치던 글과 자리를 잃지 않는다.
            _search.TextChanged += (_, _) => FillProjectRows();
            _searchWired = true;
        }

        (_search.Parent as Panel)?.Children.Remove(_search);

        // 머리 — 제목 · 찾기 · 폴더 추가 · 새 프로젝트(주된 동작).
        DockPanel header = new();
        StackPanel actions = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        _search.Width = _narrow ? 204 : 268;
        actions.Children.Add(_search);
        actions.Children.Add(head.AddButton("폴더 추가", AddFolder));
        actions.Children.Add(head.AddButton("새 프로젝트", PickNewProject, ButtonKind.Primary));
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        header.Children.Add(head.AddLine("프로젝트", Look.PageTitle, Look.Text, FontWeight.Bold));
        page.Children.Add(header);
        page.Children.Add(TemplateOffer());
        page.Children.Add(Look.Label("폴더를 끌어 놓아 추가할 수 있습니다. 프로젝트 이름을 두 번 누르면 편집 화면이 열립니다.", Look.Detail, Look.Dim));

        // 견본은 처음 목록을 열 때도 찾을 수 있게 한다.
        if (!_rows.Any(row => row.IsSample) && _session!.HasPlayerSample)
        {
            page.Children.Add(SampleOffer(head));
        }

        _rowsHost = new StackPanel();
        FillProjectRows();
        page.Children.Add(Look.Frame(_rowsHost));

        return Page(page);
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
        host.Children.Add(TableHead());

        foreach (ProjectRow row in _rows.Where(row => row.Matches(_search.Text)))
        {
            CardView view = BuildProjectRow(row);
            _projectRows.Add(view);
            host.Children.Add(view.Root);

            if (row.NewerSample is { } newer)
            {
                host.Children.Add(RenewLine(view, newer));
            }
        }

        if (_projectRows.Count == 0)
        {
            host.Children.Add(new Border
            {
                Padding = new Thickness(16, 16),
                BorderBrush = Look.Line,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = Look.Label($"「{_search.Text?.Trim()}」에 맞는 프로젝트가 없다", 13, Look.Dim),
            });
        }
    }

    /// <summary>
    /// 빈 상태 — 처음 켰다(기억하는 프로젝트가 없다). 새로 만들거나 · 견본을 열어 보거나 · 이미 있는 폴더를 더한다.
    /// 깔린 툴이 하나도 없으면 「툴」로 가는 안내를 먼저.
    /// </summary>
    private Control BuildProjectsEmpty()
    {
        CardView view = new("empty");
        _projectsEmpty = view;
        StackPanel page = new() { Spacing = 24 };

        bool games = _session!.TemplateList().Any(entry => entry.Package != null);
        if (!_session.HasInstalledTools && !games)
        {
            StackPanel text = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
            text.Children.Add(Look.Icon(Look.DownloadIcon, Look.Todo, 18, 2));
            text.Children.Add(view.AddLine("편집 도구와 기존 Player는 도구 관리에서 설치할 수 있습니다.", 14, Look.Brush("#F3D3A6")));

            DockPanel line = new();
            TextBlock go = view.AddLine("도구 관리 열기", 13, Look.TodoText, FontWeight.Bold);
            DockPanel.SetDock(go, Dock.Right);
            line.Children.Add(go);
            line.Children.Add(text);

            Button banner = Look.Paint(new Button
            {
                Content = line,
                Padding = new Thickness(16, 14),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                CornerRadius = Look.Radius,
            }, ButtonKind.Outline);
            banner.Resources["ButtonBackground"] = Look.TodoPanel;
            banner.Resources["ButtonBackgroundPointerOver"] = Look.Brush("#33291D");
            banner.Resources["ButtonBorderBrush"] = Look.TodoLine;
            banner.Resources["ButtonBorderBrushPointerOver"] = Look.Todo;
            page.Children.Add(view.Track("도구 관리 열기", banner, () => Navigate(Screen.Tools)));
        }

        StackPanel middle = new() { Spacing = 28, MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 48, 0, 0) };

        StackPanel words = new() { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        Control icon = Look.Icon(Look.FolderIcon, Look.Dim, 48, 1.4);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        words.Children.Add(icon);
        TextBlock title = view.AddLine("아직 프로젝트가 없습니다", 26, Look.Text, FontWeight.Bold);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        words.Children.Add(title);
        TextBlock about = view.AddLine("새 프로젝트를 만들거나 견본을 열어 보세요.\n기존 프로젝트는 폴더를 이 창에 끌어 놓으면 열립니다.", 14, Look.Dim);
        about.TextAlignment = TextAlignment.Center;
        about.LineHeight = 22;
        words.Children.Add(about);
        middle.Children.Add(words);

        Grid choices = new() { ColumnDefinitions = new ColumnDefinitions("*,12,*,12,*") };
        choices.Children.Add(Choice(view, 0, "새 프로젝트", "새 폴더에서 시작하기", Look.AddIcon, PickNewProject, primary: true));
        if (games && !_session.HasPlayerSample)
            choices.Children.Add(Choice(view, 2, "견본 플레이", "설치한 게임 체험하기", Look.SampleIcon, () => ManageTemplates()));
        else
            choices.Children.Add(Choice(view, 2, "견본 열기", "기존 Player 견본 편집하기", Look.SampleIcon, OpenSample));
        choices.Children.Add(Choice(view, 4, "폴더 추가", "기존 프로젝트 불러오기", Look.FolderAddIcon, AddFolder));
        middle.Children.Add(choices);
        middle.Children.Add(TemplateOffer());

        page.Children.Add(middle);
        return Page(page);
    }

    /// <summary>빈 상태의 큰 단추 하나 — 그림 · 이름 · 한 줄.</summary>
    private static Button Choice(CardView view, int column, string label, string line, string icon, Action action, bool primary = false)
    {
        StackPanel words = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Bottom };
        words.Children.Add(new TextBlock { Text = label, FontSize = 16, FontWeight = FontWeight.Bold });
        words.Children.Add(new TextBlock { Text = line, FontSize = 12, Foreground = primary ? Look.OnAccentSoft : Look.Dim, TextWrapping = TextWrapping.Wrap });

        Control mark = Look.Icon(icon, primary ? Look.OnAccent : Look.Soft);
        mark.HorizontalAlignment = HorizontalAlignment.Left;
        mark.VerticalAlignment = VerticalAlignment.Top;

        Grid face = new() { RowDefinitions = new RowDefinitions("*,Auto") };
        face.Children.Add(mark);
        Grid.SetRow(words, 1);
        face.Children.Add(words);

        Button button = Look.Paint(new Button
        {
            Content = face,
            Height = 132,
            Padding = new Thickness(18),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        }, primary ? ButtonKind.Primary : ButtonKind.Outline);

        if (!primary)
        {
            button.Resources["ButtonBackground"] = Look.Tile;
            button.Resources["ButtonBackgroundPointerOver"] = Look.TileHover;
            button.Resources["ButtonBorderBrush"] = Look.TileLine;
        }

        Grid.SetColumn(button, column);
        return view.Track(label, button, action);
    }

    /// <summary>견본을 여는 한 줄 — 견본이 아직 목록에 없을 때.</summary>
    private Control SampleOffer(CardView head)
    {
        DockPanel line = new();
        Button open = head.AddButton("견본 열기", OpenSample, ButtonKind.Outline);
        DockPanel.SetDock(open, Dock.Right);
        line.Children.Add(open);

        StackPanel text = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        text.Children.Add(Look.Icon(Look.SampleIcon, Look.Soft, 18));
        text.Children.Add(head.AddLine("기존 Player의 견본은 samples 폴더에 편집용 사본으로 열립니다.", Look.Detail, Look.Soft));
        line.Children.Add(text);

        return new Border
        {
            Padding = new Thickness(16, 8),
            CornerRadius = Look.Radius,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(1),
            Child = line,
        };
    }

    private Control TableHead()
    {
        Grid grid = RowGrid();
        string[] labels = ["프로젝트", "작업한 이야기", "플레이어", "최근 사용"];
        for (int i = 0; i < labels.Length; i++)
        {
            TextBlock label = Look.Label(labels[i], Look.Caption, Look.Dim, FontWeight.Medium);
            if (i == 0)
            {
                label.Margin = new Thickness(40, 0, 0, 0);
            }
            grid.Children.Add(Cell(label, i));
        }
        return Look.TableHeading(grid);
    }

    private Grid RowGrid() => new()
    {
        ColumnDefinitions = new(_narrow ? "1.6*,8,*,8,128,8,92,8,32" : "1.65*,16,*,16,160,16,108,16,32"),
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
        string story = row.Story ?? "—";
        TextBlock recent = Trim(view.AddLine(story, Look.Detail, row.StoryMissing ? Look.TodoText : Look.Soft),
            row.StoryMissing ? $"{story} · 이야기 폴더를 찾을 수 없습니다." : story);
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
        grid.Children.Add(Cell(recent, 1));
        grid.Children.Add(Cell(player, 2));
        grid.Children.Add(Cell(when, 3));
        grid.Children.Add(Cell(more, 4));

        Border root = new()
        {
            Padding = Look.RowPadding,
            Background = Look.Transparent,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            ContextFlyout = menu,
            Focusable = row.CanOpen,
            Cursor = row.CanOpen ? new Cursor(StandardCursorType.Hand) : Cursor.Default,
            Child = grid,
        };

        if (row.CanOpen)
        {
            view.Primary = () => OpenProjectFolder(row.Folder);
            static bool OnButton(object? source) => source is Visual visual && visual.GetSelfAndVisualAncestors().OfType<Button>().Any();
            root.Tapped += (_, e) => { if (!OnButton(e.Source)) SelectRow(view); };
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
            ToolTip.SetTip(root, "두 번 클릭해 프로젝트 열기");
        }

        view.Root = root;
        return view;
    }

    /// <summary>줄 하나를 고른다 — 고른 줄은 바탕이 서고 Enter를 받는다.</summary>
    private void SelectRow(CardView view)
    {
        if (_selectedRow?.Root is Border previous)
        {
            previous.Background = Look.Transparent;
        }

        _selectedRow = view;

        if (view.Root is Border root)
        {
            root.Background = Look.Selected;
            root.Focus();
            root.BringIntoView();
        }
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

    /// <summary>「폴더 추가」 — 이미 있는 프로젝트 폴더를 골라 목록에 더하고 연다.</summary>
    private void AddFolder() => PickAndRun("프로젝트 폴더(ked-project.json이 있는 폴더)를 고른다", OpenProjectFolder);

    /// <summary>「새 프로젝트」 — Studio에서는 첫 장면까지 준비한다.</summary>
    private void PickNewProject()
    {
        if (_session?.TemplateList().Count > 0) ManageTemplates();
        else NewLegacyProject();
    }

#if K05_MODULES
    private void NewLegacyProject() => ShowStarterDialog();
#else
    private void NewLegacyProject() => PickAndRun("새 프로젝트가 될 빈 폴더를 고른다 — 폴더 이름이 프로젝트의 이름이 된다", NewProject);
#endif

    /// <summary>「다시 찾기…」 — 사라진 프로젝트의 옮긴 자리를 연다. 열었으면 옛 자리는 목록에서 빠진다.</summary>
    internal void RelocateProject(string missing, string folder)
    {
        if (CanChangeProject()) ShowProject(_session?.RelocateProject(missing, folder), "옮긴 자리를 찾았다");
    }

    /// <summary>프로젝트를 연다 — 「폴더 추가」로 고른 것 · 목록에서 연 줄. 열면 그 작업대로 간다.</summary>
    internal void OpenProjectFolder(string folder)
    {
        if (CanChangeProject(folder)) ShowProject(_session?.OpenProject(folder), "열기 완료");
    }

    /// <summary>런처의 견본을 연다 — 없으면 깐 플레이어의 견본을 런처 폴더의 samples에 받고 연다.</summary>
    internal void OpenSample()
    {
        if (CanChangeProject()) ShowProject(_session?.OpenSample(), "견본을 열었습니다. 미리보기로 확인하세요.");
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
