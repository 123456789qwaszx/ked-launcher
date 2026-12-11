using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

// 프로젝트 목록(docs/SPEC.md §8.4) — 기억하는 프로젝트가 한 줄씩. 줄을 열면(두 번 누르기 · Enter) 그 프로젝트의 작업대로 간다.
// 견본은 목록의 한 줄이다 — 새 견본이 있으면 그 줄 아래에 알림 줄과 「견본 새로 받기」. 주된 동작은 「＋ 새 프로젝트」.
public sealed partial class MainWindow
{
    private readonly List<CardView> _projectRows = [];
    private readonly TextBox _search = Look.PaintBox(new TextBox
    {
        PlaceholderText = "이름이나 자리로 찾기",
        Width = 240,
        Height = 36,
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

    /// <summary>목록의 머리 — 「폴더 추가」 · 「＋ 새 프로젝트」 · (견본이 목록에 없으면) 「견본 열기」.</summary>
    internal CardView ProjectsHead => _projectsHead;

    /// <summary>목록의 줄 — 마지막에 연 차례, 찾기 칸에 맞는 것만. <see cref="CardView.Tool"/>이 프로젝트 폴더다.</summary>
    internal IReadOnlyList<CardView> ProjectRows => _projectRows;

    /// <summary>찾기 칸 — 이름이나 자리로 줄을 거른다.</summary>
    internal TextBox ProjectSearch => _search;

    /// <summary>빈 상태(기억하는 프로젝트가 없다) — 「＋ 새 프로젝트」 · 「견본 열기」 · 「폴더 추가」. 그 밖에는 <c>null</c>.</summary>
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
        _rows = _session!.ProjectRows();

        if (_rows.Count == 0)
        {
            return BuildProjectsEmpty();
        }

        CardView head = _projectsHead;
        StackPanel page = new() { Spacing = 20 };

        if (!_searchWired)
        {
            // 찾기 칸은 화면을 다시 지어도 같은 것이다 — 치던 글과 자리를 잃지 않는다.
            _search.TextChanged += (_, _) => FillProjectRows();
            _searchWired = true;
        }

        (_search.Parent as Panel)?.Children.Remove(_search);

        // 머리 — 제목 · 찾기 · 폴더 추가 · ＋ 새 프로젝트(주된 동작).
        DockPanel header = new();
        StackPanel actions = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        actions.Children.Add(_search);
        actions.Children.Add(head.AddButton("폴더 추가", AddFolder));
        actions.Children.Add(head.AddButton("＋ 새 프로젝트", PickNewProject, ButtonKind.Primary));
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        header.Children.Add(head.AddLine("프로젝트", 28, Look.Text, FontWeight.Bold));
        page.Children.Add(header);

        // 견본이 목록에 없으면 열 길을 한 줄로.
        if (!_rows.Any(row => row.IsSample))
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

        if (!_session!.HasInstalledTools)
        {
            StackPanel text = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
            text.Children.Add(Look.Icon(Look.DownloadIcon, Look.Todo, 18, 2));
            text.Children.Add(view.AddLine("아직 깔린 툴이 없다 — 먼저 「툴」에서 플레이어와 툴을 받는다. 견본은 플레이어에 함께 든다", 14, Look.Brush("#F3D3A6")));

            DockPanel line = new();
            TextBlock go = view.AddLine("툴로 가기 →", 13, Look.Brush("#FFC98A"), FontWeight.Bold);
            DockPanel.SetDock(go, Dock.Right);
            line.Children.Add(go);
            line.Children.Add(text);

            Button banner = Look.Paint(new Button
            {
                Content = line,
                Padding = new Thickness(16, 14),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                CornerRadius = new CornerRadius(12),
            }, ButtonKind.Outline);
            banner.CornerRadius = new CornerRadius(12);
            banner.Resources["ButtonBackground"] = Look.TodoPanel;
            banner.Resources["ButtonBackgroundPointerOver"] = Look.Brush("#33291D");
            banner.Resources["ButtonBorderBrush"] = Look.TodoLine;
            banner.Resources["ButtonBorderBrushPointerOver"] = Look.Todo;
            page.Children.Add(view.Track("툴로 가기", banner, () => Navigate(Screen.Tools)));
        }

        StackPanel middle = new() { Spacing = 28, Width = 720, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 48, 0, 0) };

        StackPanel words = new() { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        Control icon = Look.Icon(Look.FolderIcon, Look.Brush("#5C6B85"), 48, 1.4);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        words.Children.Add(icon);
        TextBlock title = view.AddLine("아직 프로젝트가 없다", 26, Look.Text, FontWeight.Bold);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        words.Children.Add(title);
        TextBlock about = view.AddLine("프로젝트는 작품 하나의 폴더다 — 이야기 · 재료 · 몸짓이 그 안에 있다.\n새로 만들거나, 견본을 열어 보거나, 이미 있는 폴더를 더한다.", 14, Look.Dim);
        about.TextAlignment = TextAlignment.Center;
        about.LineHeight = 22;
        words.Children.Add(about);
        middle.Children.Add(words);

        Grid choices = new() { ColumnDefinitions = new ColumnDefinitions("*,12,*,12,*") };
        choices.Children.Add(Choice(view, 0, "＋ 새 프로젝트", "빈 틀을 고른 폴더에 세운다", null, PickNewProject, primary: true));
        choices.Children.Add(Choice(view, 2, "견본 열기", "「모래 시장」 — 고쳐 보는 사본", Look.SampleIcon, OpenSample));
        choices.Children.Add(Choice(view, 4, "폴더 추가", "이미 있는 프로젝트를 목록에", Look.FolderAddIcon, AddFolder));
        middle.Children.Add(choices);

        page.Children.Add(middle);
        return Page(page);
    }

    /// <summary>빈 상태의 큰 단추 하나 — 그림(또는 ＋) · 이름 · 한 줄.</summary>
    private static Button Choice(CardView view, int column, string label, string line, string? icon, Action action, bool primary = false)
    {
        StackPanel words = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Bottom };
        words.Children.Add(new TextBlock { Text = label.TrimStart('＋', ' '), FontSize = 16, FontWeight = FontWeight.Bold });
        words.Children.Add(new TextBlock { Text = line, FontSize = 12, Foreground = primary ? Look.OnAccentSoft : Look.Dim, TextWrapping = TextWrapping.Wrap });

        Control mark = icon is null
            ? new TextBlock { Text = "＋", FontSize = 22, FontWeight = FontWeight.Bold }
            : Look.Icon(icon, label == "견본 열기" ? Look.Brush("#FFC98A") : Look.Brush("#8FB8FF"));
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
        button.CornerRadius = new CornerRadius(12);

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
        text.Children.Add(Look.Icon(Look.SampleIcon, Look.TodoText, 18));
        text.Children.Add(head.AddLine("견본 작품을 열어 본다 — 고쳐 보는 사본이 런처 폴더의 samples에 선다", 13, Look.Soft));
        line.Children.Add(text);

        return new Border
        {
            Padding = new Thickness(16, 8),
            CornerRadius = new CornerRadius(12),
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(1),
            Child = line,
        };
    }

    private Control TableHead()
    {
        Grid grid = RowGrid();
        grid.Children.Add(Cell(Look.Label("이름 · 자리", 12, Look.Faint), 0));
        grid.Children.Add(Cell(Look.Label("플레이어", 12, Look.Faint), 1));
        grid.Children.Add(Cell(Look.Label("마지막으로 연 때", 12, Look.Faint), 2));

        return new Border
        {
            Padding = new Thickness(16, 8),
            Background = Look.PanelHead,
            Child = grid,
        };
    }

    /// <summary>줄의 칸 — 이름 · 자리(넓게) · 플레이어 · 마지막으로 연 때 · ⋯.</summary>
    private Grid RowGrid() => new() { ColumnDefinitions = new ColumnDefinitions(_narrow ? "*,16,168,16,104,16,40" : "*,16,220,16,120,16,40") };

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
        StackPanel name = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
        name.Children.Add(view.AddLine(row.Name, 16, main, FontWeight.Medium));

        if (row.IsSample)
        {
            name.Children.Add(view.AddBadge("견본", 11));
        }

        TextBlock path = view.AddLine(ProjectRow.ShortPath(row.Folder), 12, row.CanOpen ? Look.Dim : Look.Faint);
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
            StackPanel line = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
            line.Children.Add(Look.Dot(match.Ok ? Look.Ok : Look.Todo));
            line.Children.Add(view.AddLine(match.Brief, 13, match.Ok ? Look.Soft : Look.TodoText));
            ToolTip.SetTip(line, match.Line);
            player = line;
        }
        else
        {
            player = view.AddLine("—", 13, Look.Faint);
        }

        TextBlock when = view.AddLine(ProjectRow.When(row.Opened, _session!.Now), 13, row.CanOpen ? Look.Soft : Look.Faint);

        // ⋯ — (폴더가 없으면) 다시 찾기… · 탐색기에서 보기 · 목록에서 빼기.
        (Button more, MenuFlyout menu) = CardView.MoreButton("이 프로젝트의 일");

        if (row.IsMissing)
        {
            view.AddMenuItem(menu, "다시 찾기…", () => PickAndRun("옮긴 프로젝트 폴더를 고른다", folder => RelocateProject(row.Folder, folder)));
        }

        view.AddMenuItem(menu, "탐색기에서 보기", () => ShowFolder(row.Folder)).IsEnabled = !row.IsMissing;
        view.AddMenuItem(menu, "목록에서 빼기 (폴더는 그대로)", () => ForgetProject(row.Folder), Look.Blocked);

        Grid grid = RowGrid();
        grid.Children.Add(Cell(first, 0));
        grid.Children.Add(Cell(player, 1));
        grid.Children.Add(Cell(when, 2));
        grid.Children.Add(Cell(more, 3));

        Border root = new()
        {
            Padding = new Thickness(16, 12),
            Background = Look.Transparent,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Focusable = row.CanOpen,
            Cursor = row.CanOpen ? new Cursor(StandardCursorType.Hand) : Cursor.Default,
            Child = grid,
        };

        if (row.CanOpen)
        {
            view.Primary = () => OpenProjectFolder(row.Folder);
            root.Tapped += (_, _) => SelectRow(view);
            root.DoubleTapped += (_, _) => view.Open();
            root.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    view.Open();
                }
            };
            root.PointerEntered += (_, _) => { if (_selectedRow != view) root.Background = Look.Panel; };
            root.PointerExited += (_, _) => { if (_selectedRow != view) root.Background = Look.Transparent; };
            ToolTip.SetTip(root, "두 번 누르거나 Enter로 연다");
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
    private async void PickAndRun(string title, Action<string> action)
    {
        try
        {
            IReadOnlyList<IStorageFolder> picked = await StorageProvider.OpenFolderPickerAsync(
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

    /// <summary>「＋ 새 프로젝트」 — 빈 폴더를 골라 틀을 세운다.</summary>
    private void PickNewProject() => PickAndRun("새 프로젝트가 될 빈 폴더를 고른다 — 폴더 이름이 프로젝트의 이름이 된다", NewProject);

    /// <summary>「다시 찾기…」 — 사라진 프로젝트의 옮긴 자리를 연다. 열었으면 옛 자리는 목록에서 빠진다.</summary>
    internal void RelocateProject(string missing, string folder) => ShowProject(_session?.RelocateProject(missing, folder), "옮긴 자리를 찾았다");

    /// <summary>프로젝트를 연다 — 「폴더 추가」로 고른 것 · 목록에서 연 줄. 열면 그 작업대로 간다.</summary>
    internal void OpenProjectFolder(string folder) => ShowProject(_session?.OpenProject(folder), "열었다");

    /// <summary>런처의 견본을 연다 — 없으면 깐 플레이어의 견본을 런처 폴더의 samples에 받고 연다.</summary>
    internal void OpenSample() => ShowProject(_session?.OpenSample(), "견본을 열었다 — 한 줄을 고쳐 「▶ 재생」을 눌러 본다");

    /// <summary>깐 플레이어의 새 견본을 받는다 — 지금 견본은 이름만 바꿔 samples에 남는다.</summary>
    internal void RenewSample()
    {
        if (_session?.RenewSample() is not { } read)
        {
            return;
        }

        string kept = read.Kept is { } folder ? $" — 옛 견본은 samples\\{Path.GetFileName(folder)}에 남겼다" : string.Empty;
        ShowProject(read, "새 견본을 받았다" + kept);
    }

    /// <summary>빈 프로젝트의 틀을 그 폴더에 세우고 연다.</summary>
    internal void NewProject(string folder) => ShowProject(_session?.NewProject(folder), "새 프로젝트를 만들었다");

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

    private void ForgetProject(string folder)
    {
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
