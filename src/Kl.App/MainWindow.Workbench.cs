using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

// 작업대(docs/SPEC.md §8.4) — 프로젝트 하나. 머리(「← 프로젝트」 · 이름 · 자리 · 맞는 플레이어 · 「탐색기에서 보기」),
// 툴 줄(쓰기 · 재료 · 연출 · 몸짓 + 「▶ 재생」 — 이 화면의 입구, 늘 이 프로젝트로 연다), 이야기마다 「쓰기」 · 「연출」 · 「▶ 재생」,
// 몸짓 저작본마다 「몸짓에서 열기」. 깔리지 않은 툴의 단추는 흐리게 서고, 누르면 툴 화면의 그 줄로 간다.
// 런처는 프로젝트를 읽기만 한다 — 고치는 것은 툴이다. 재료의 점검은 Story Assets의 일이다 — 런처는 요약을 짓지 않는다.
public sealed partial class MainWindow
{
    private readonly List<CardView> _storyViews = [];
    private readonly List<CardView> _motionViews = [];
    private CardView _workbenchHead = new(string.Empty);
    private CardView _toolRow = new(string.Empty);
    private readonly List<TextBlock> _toolSubs = [];

    /// <summary>작업대의 머리 — 이름 · 자리 · 맞는 플레이어 · 「← 프로젝트」 · 「탐색기에서 보기」. 시험이 보고 누른다.</summary>
    internal CardView WorkbenchHead => _workbenchHead;

    /// <summary>작업대의 툴 줄 — 「쓰기」 · 「재료」 · 「연출」 · 「몸짓」 · 「▶ 재생」. 줄(Lines)은 단추 아래의 작은 글이다.</summary>
    internal CardView ToolRow => _toolRow;

    /// <summary>툴 줄의 작은 글(툴 이름과 판)이 보이는가 — 좁은 창에서는 숨긴다.</summary>
    internal bool ToolSubsVisible => _toolSubs.Count > 0 && _toolSubs.All(sub => sub.IsVisible);

    /// <summary>지금 그려진 이야기 — 이름 순. <see cref="CardView.Tool"/>이 이야기의 이름이다.</summary>
    internal IReadOnlyList<CardView> StoryViews => _storyViews;

    /// <summary>지금 그려진 몸짓 저작본 — <see cref="CardView.Tool"/>이 파일의 이름이다.</summary>
    internal IReadOnlyList<CardView> MotionViews => _motionViews;

    private void ClearWorkbenchHandles()
    {
        _storyViews.Clear();
        _motionViews.Clear();
        _workbenchHead = new CardView(string.Empty);
        _toolRow = new CardView(string.Empty);
        _toolSubs.Clear();
    }

    private Control BuildWorkbench()
    {
        WorkbenchView bench = _session!.Workbench()!;
        ProjectView project = bench.Project;
        StackPanel page = new() { Spacing = 28 };

        page.Children.Add(BuildWorkbenchHead(project));
        page.Children.Add(BuildToolRow(bench));
        page.Children.Add(BuildStories(project));

        if (project.MotionFiles.Count > 0)
        {
            page.Children.Add(BuildMotions(project));
        }

        return Page(page, top: 24);
    }

    private Control BuildWorkbenchHead(ProjectView project)
    {
        CardView view = _workbenchHead;

        Button back = view.Track("← 프로젝트", Look.Paint(new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { Look.Icon(Look.BackIcon, Look.Dim, 14, 2), new TextBlock { Text = "프로젝트", FontSize = 13 } },
            },
            Padding = new Thickness(4, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
        }, ButtonKind.Text), () => Navigate(Screen.Projects));
        back.Resources["ButtonForeground"] = Look.Dim;

        StackPanel title = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        title.Children.Add(view.AddLine(project.Name, 28, Look.Text, FontWeight.Bold));

        if (_session!.IsSample(project.Folder))
        {
            title.Children.Add(view.AddBadge("견본"));
        }

        StackPanel facts = new() { Orientation = Orientation.Horizontal, Spacing = 16 };
        TextBlock path = view.AddLine(ProjectRow.ShortPath(project.Folder, 72), 13, Look.Dim);
        path.FontFamily = Look.Mono;
        path.TextWrapping = TextWrapping.NoWrap;
        ToolTip.SetTip(path, project.Folder);
        facts.Children.Add(path);

        if (_session.MatchPlayer(project) is { } match)
        {
            StackPanel line = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
            line.Children.Add(Look.Dot(match.Ok ? Look.Ok : Look.Todo));
            line.Children.Add(view.AddLine(match.Line, 13, match.Ok ? Look.Dim : Look.TodoText));
            facts.Children.Add(line);
        }

        StackPanel left = new() { Spacing = 8 };
        left.Children.Add(title);
        left.Children.Add(facts);

        StackPanel right = new() { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Bottom };
        right.Children.Add(view.AddButton("탐색기에서 보기", () => ShowFolder(project.Folder)));

        DockPanel row = new();
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(left);

        StackPanel head = new() { Spacing = 8 };
        head.Children.Add(back);
        head.Children.Add(row);
        view.Root = head;
        return head;
    }

    /// <summary>툴 줄 — 쓰기 · 재료 · 연출 · 몸짓(툴 이름과 깐 판을 작게)과 주된 동작 「▶ 재생」.</summary>
    private Control BuildToolRow(WorkbenchView bench)
    {
        CardView view = _toolRow;
        Grid row = new() { ColumnDefinitions = new ColumnDefinitions(_narrow ? "*,12,*,12,*,12,*,25,168" : "*,12,*,12,*,12,*,25,220") };
        int column = 0;

        foreach (WorkbenchTool tool in bench.Tools)
        {
            Button tile = ToolTile(view, tool);
            Grid.SetColumn(tile, column);
            row.Children.Add(tile);
            column += 2;
        }

        Border rule = new() { Width = 1, Background = Look.Line, Margin = new Thickness(0, 8), HorizontalAlignment = HorizontalAlignment.Center };
        Grid.SetColumn(rule, 7);
        row.Children.Add(rule);

        Button play = PlayTile(view, bench.Play);
        Grid.SetColumn(play, 8);
        row.Children.Add(play);

        return row;
    }

    // 툴 줄의 그림과 빛깔 — 시안 그대로.
    private static (string Icon, IBrush Brush) ToolLook(string role) => role switch
    {
        ToolsFile.WriterRole => (Look.WriteIcon, Look.Brush("#C9B6FF")),
        ToolsFile.AssetsRole => (Look.AssetsIcon, Look.Brush("#FFC98A")),
        ToolsFile.StagerRole => (Look.StageIcon, Look.Brush("#8FE3C0")),
        _ => (Look.RigIcon, Look.Brush("#FF9FB8")),
    };

    private Button ToolTile(CardView view, WorkbenchTool tool)
    {
        (string icon, IBrush brush) = ToolLook(tool.Role);
        TextBlock sub = view.AddLine(tool.Sub, 12, tool.Installed ? Look.Dim : Look.TodoText);
        sub.TextWrapping = TextWrapping.NoWrap;
        sub.TextTrimming = TextTrimming.CharacterEllipsis;
        sub.IsVisible = !_narrow;
        _toolSubs.Add(sub);

        Button tile = Tile(icon, brush, tool.Label, sub, primary: false, _narrow);

        if (!tool.Installed)
        {
            tile.Opacity = 0.6;
            ToolTip.SetTip(tile, $"{tool.Title}이(가) 깔려 있지 않다 — 누르면 「툴」의 그 줄로 간다");
        }
        else
        {
            ToolTip.SetTip(tile, tool.Problem ?? $"{tool.Title}을(를) 이 프로젝트로 연다 — {tool.What}");
        }

        return view.Track(tool.Label, tile, () => OpenTool(tool));
    }

    private Button PlayTile(CardView view, WorkbenchPlay play)
    {
        TextBlock sub = view.AddLine(play.Sub, 12, Look.OnAccentSoft);
        sub.TextWrapping = TextWrapping.NoWrap;
        sub.TextTrimming = TextTrimming.CharacterEllipsis;
        sub.IsVisible = !_narrow;
        _toolSubs.Add(sub);

        Button tile = Tile(Look.PlayIcon, Look.OnAccent, "재생", sub, primary: true, _narrow);
        tile.IsEnabled = play.CanPlay;
        ToolTip.SetTip(tile, play.CanPlay
            ? $"플레이어에서 {play.Story}을(를) 처음부터 튼다 — 이야기가 여럿이면 마지막에 튼 것"
            : play.Sub);

        return view.Track("▶ 재생", tile, () =>
        {
            if (play.Story is { } story)
            {
                PlayStory(story);
            }
        });
    }

    /// <summary>툴 줄의 큰 단추 — 위에 그림, 아래에 이름(크게)과 작은 글.</summary>
    private static Button Tile(string icon, IBrush brush, string label, TextBlock sub, bool primary, bool narrow)
    {
        Control mark = Look.Icon(icon, brush, primary ? 24 : 22, fill: primary);
        mark.HorizontalAlignment = HorizontalAlignment.Left;
        mark.VerticalAlignment = VerticalAlignment.Top;

        StackPanel words = new() { Spacing = 2, VerticalAlignment = VerticalAlignment.Bottom };
        words.Children.Add(new TextBlock { Text = label, FontSize = 17, FontWeight = FontWeight.Bold });
        words.Children.Add(sub);

        Grid face = new() { RowDefinitions = new RowDefinitions("*,Auto") };
        face.Children.Add(mark);
        Grid.SetRow(words, 1);
        face.Children.Add(words);

        Button tile = Look.Paint(new Button
        {
            Content = face,
            Height = narrow ? 88 : 108,
            Padding = new Thickness(16),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        }, primary ? ButtonKind.Primary : ButtonKind.Outline);
        tile.CornerRadius = new CornerRadius(12);
        tile.FontWeight = FontWeight.Normal;

        if (!primary)
        {
            tile.Resources["ButtonBackground"] = Look.Tile;
            tile.Resources["ButtonBackgroundPointerOver"] = Look.TileHover;
            tile.Resources["ButtonBorderBrush"] = Look.TileLine;
        }

        return tile;
    }

    private Control BuildStories(ProjectView project)
    {
        StackPanel section = new() { Spacing = 8 };
        StackPanel title = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        title.Children.Add(Look.Label("이야기", 15, Look.Text, FontWeight.Bold));
        title.Children.Add(Look.Label($"{KedProject.StoriesFolderName}\\ 아래의 폴더 — 새 이야기는 「쓰기」에서 만든다", 12, Look.Faint));
        section.Children.Add(title);

        if (project.Stories.Count == 0)
        {
            section.Children.Add(Look.Frame(new Border
            {
                Padding = new Thickness(16, 16),
                Child = _workbenchHead.AddLine(
                    $"아직 이야기가 없다 — 「쓰기」(Story Director)의 「새 프로젝트…」로 이 프로젝트의 {KedProject.StoriesFolderName}\\<이야기 이름> 폴더에 만든다", 13, Look.Dim),
            }));
            return section;
        }

        StackPanel rows = new();

        foreach (ProjectStory story in project.Stories)
        {
            CardView view = BuildStory(story, first: rows.Children.Count == 0);
            _storyViews.Add(view);
            rows.Children.Add(view.Root);
        }

        section.Children.Add(Look.Frame(rows, Look.Panel));
        return section;
    }

    private CardView BuildStory(ProjectStory story, bool first)
    {
        CardView view = new(story.Name);

        TextBlock name = view.AddLine(story.Name, 15, Look.Text, FontWeight.Medium);
        name.Width = _narrow ? 150 : 200;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.TextWrapping = TextWrapping.NoWrap;

        StackPanel chips = new() { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        chips.Children.Add(Chip(view, story.Manuscript is not null ? "원고 ✓" : "원고 없음", story.Manuscript is not null ? null : Look.Faint,
            story.Manuscript is { } path ? Path.GetFileName(path) : "원고(*.vnproject.json)가 꼭 하나일 때 「쓰기」가 그것을 연다"));
        chips.Children.Add(Chip(view, story.HasStaging ? "연출 층 ✓" : "연출 층 없음", story.HasStaging ? null : Look.Faint, null));
        chips.Children.Add(story.HasGame
            ? Chip(view, "틀 수 있음", Look.OkText, null, Look.OkChip)
            : Chip(view, "틀 것이 없음", Look.Faint, "「쓰기」에서 저장하면 game 폴더에 생긴다"));

        StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(view.AddButton("쓰기", () => OpenWith(ToolsFile.WriterRole, story.Manuscript ?? story.Folder, story.Name), ButtonKind.Text));
        buttons.Children.Add(view.AddButton("연출", () => OpenWith(ToolsFile.StagerRole, story.Folder, story.Name), ButtonKind.Text));

        Button play = view.AddButton("▶ 재생", () => PlayStory(story.Name), ButtonKind.Link);
        play.BorderBrush = Look.InfoLine;
        play.BorderThickness = new Thickness(1);
        play.IsEnabled = story.HasGame;
        ToolTip.SetTip(play, story.HasGame
            ? "플레이어에서 이 이야기를 처음부터 튼다 — 켜져 있으면 그 플레이어로 보낸다"
            : "틀 것이 아직 없다 — 「쓰기」에서 저장하면 game 폴더에 생긴다");
        buttons.Children.Add(play);

        DockPanel body = new();
        DockPanel.SetDock(name, Dock.Left);
        DockPanel.SetDock(buttons, Dock.Right);
        body.Children.Add(name);
        body.Children.Add(buttons);
        body.Children.Add(chips);

        view.Root = new Border
        {
            Padding = new Thickness(16, 12),
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
            Child = body,
        };

        return view;
    }

    private static Border Chip(CardView view, string text, IBrush? brush, string? tip, IBrush? background = null)
    {
        Border chip = new()
        {
            Background = background ?? Look.Chip,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3),
            Child = view.AddLine(text, 12, brush ?? Look.Soft),
        };

        if (tip is not null)
        {
            ToolTip.SetTip(chip, tip);
        }

        return chip;
    }

    private Control BuildMotions(ProjectView project)
    {
        StackPanel section = new() { Spacing = 8 };
        section.Children.Add(Look.Label("몸짓 · 이모지", 15, Look.Text, FontWeight.Bold));

        StackPanel rows = new();

        foreach (string file in project.MotionFiles)
        {
            string name = Path.GetFileName(file);
            CardView view = new(name);

            TextBlock path = view.AddLine($"{KedProject.MotionsFolderName}\\{name}", 13, Look.Soft);
            path.FontFamily = Look.Mono;

            Button open = view.AddButton("몸짓에서 열기", () => OpenWith(ToolsFile.RiggerRole, file, name), ButtonKind.Text);

            DockPanel body = new();
            DockPanel.SetDock(open, Dock.Right);
            body.Children.Add(open);
            body.Children.Add(path);

            view.Root = new Border
            {
                Padding = new Thickness(16, 12),
                BorderBrush = Look.Line,
                BorderThickness = new Thickness(0, rows.Children.Count == 0 ? 0 : 1, 0, 0),
                Child = body,
            };

            _motionViews.Add(view);
            rows.Children.Add(view.Root);
        }

        section.Children.Add(Look.Frame(rows, Look.Panel));
        return section;
    }

    // ── 누른 뒤의 일 ────────────────────────────────────────────────────────

    /// <summary>이야기를 튼다 — 틀었으면 작업대를 다시 짓는다(「▶ 재생」이 마지막에 튼 이야기를 가리킨다).</summary>
    private void PlayStory(string story)
    {
        if (_session is null)
        {
            return;
        }

        PlayResult result = _session.Play(story);

        if (result.Ok)
        {
            Rebuild();
        }

        SetStatus(result.Message);
    }

    /// <summary>
    /// 툴 줄의 단추 — 깔려 있으면 지금 프로젝트로 연다. 깔리지 않았으면 툴 화면의 그 줄로 간다(받을 곳).
    /// </summary>
    private void OpenTool(WorkbenchTool tool)
    {
        if (_session is null)
        {
            return;
        }

        if (!tool.Installed)
        {
            _focusTool = tool.Tool;
            Go(Screen.Tools);
            SetStatus($"{tool.Title} — 깔려 있지 않다. 여기서 받는다");
            return;
        }

        RunResult result = _session.OpenTool(tool.Role);
        SetStatus(result.Ok ? $"{tool.Title} — 열었다: {tool.What}" : $"{tool.Title} — {result.Reason}");
    }

    /// <summary>이야기 줄 · 몸짓 줄의 단추 — 그 일을 맡은 툴을 열 것과 함께 연다.</summary>
    private void OpenWith(string role, string path, string what)
    {
        if (_session is null)
        {
            return;
        }

        string title = _session.ToolTitle(role) ?? role;
        RunResult result = _session.OpenWith(role, path);
        SetStatus(result.Ok ? $"{title} — 열었다: {what}" : $"{title} — {result.Reason}");
    }
}
