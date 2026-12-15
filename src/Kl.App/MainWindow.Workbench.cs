using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly List<CardView> _storyViews = [];
    private readonly List<CardView> _motionViews = [];
    private readonly List<TextBlock> _toolSubs = [];
    private CardView _workbenchHead = new(string.Empty);
    private CardView _toolRow = new(string.Empty);
    private CardView _choices = new(string.Empty);

    internal CardView WorkbenchHead => _workbenchHead;
    internal CardView ToolRow => _toolRow;
    internal CardView Choices => _choices;
    internal bool ToolSubsVisible => _toolSubs.Count > 0 && _toolSubs.All(sub => sub.IsVisible);
    internal IReadOnlyList<CardView> StoryViews => _storyViews;
    internal IReadOnlyList<CardView> MotionViews => _motionViews;

    private void ClearWorkbenchHandles()
    {
        _storyViews.Clear();
        _motionViews.Clear();
        _toolSubs.Clear();
        _workbenchHead = new CardView(string.Empty);
        _toolRow = new CardView(string.Empty);
        _choices = new CardView(string.Empty);
    }

    private Control BuildWorkbench()
    {
        WorkbenchView bench = _session!.Workbench()!;
        StackPanel page = new() { Spacing = _narrow ? 12 : Look.SectionGap };
        page.Children.Add(BuildWorkbenchHead(bench.Project));
        page.Children.Add(BuildStoryToolbar(bench));

        Control stories = BuildStories(bench);
        Control tools = BuildProjectTools(bench);
        Control? motions = BuildMotionFiles(bench);
        if (_narrow)
        {
            page.Children.Add(tools);
            page.Children.Add(stories);
            if (motions is not null)
            {
                page.Children.Add(motions);
            }
        }
        else
        {
            Grid columns = new() { ColumnDefinitions = new("*,28,256") };
            StackPanel side = new() { Spacing = Look.SectionGap, Children = { tools } };
            if (motions is not null)
            {
                side.Children.Add(motions);
            }
            Grid.SetColumn(side, 2);
            columns.Children.Add(stories);
            columns.Children.Add(side);
            page.Children.Add(columns);
        }

        ScrollViewer scroll = Page(page, top: _narrow ? 8 : 18);
        scroll.Tag = bench.Project.Folder;
        if (_body.Child is ScrollViewer previous && Equals(previous.Tag, scroll.Tag))
        {
            Vector offset = previous.Offset;
            scroll.Loaded += (_, _) => scroll.Offset = offset;
        }
        return scroll;
    }

    private static TextBlock Trim(TextBlock text, string? tip = null)
    {
        text.TextWrapping = TextWrapping.NoWrap;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        ToolTip.SetTip(text, tip ?? text.Text);
        return text;
    }

    private static StackPanel Across(double spacing) => new()
    {
        Orientation = Orientation.Horizontal, Spacing = spacing, VerticalAlignment = VerticalAlignment.Center,
    };

    private Control BuildWorkbenchHead(ProjectView project)
    {
        CardView view = _workbenchHead;
        Button back = view.AddButton("프로젝트 목록", () => Navigate(Screen.Projects), ButtonKind.Text);
        back.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 4,
            Children = { Look.Icon(Look.BackIcon, Look.Dim, 16), Look.Label("프로젝트 목록", Look.Caption, Look.Dim) },
        };
        AutomationProperties.SetName(back, "프로젝트 목록");
        back.Padding = new Thickness(0, 2, 8, 2);
        back.Resources["ButtonForeground"] = Look.Dim;
        back.HorizontalAlignment = HorizontalAlignment.Left;
        TextBlock title = Trim(view.AddLine(project.Name, Look.PageTitle, Look.Text, FontWeight.Bold));
        DockPanel heading = new() { HorizontalAlignment = HorizontalAlignment.Left };
        if (_session!.IsSample(project.Folder))
        {
            Border badge = view.AddBadge("견본");
            DockPanel.SetDock(badge, Dock.Right);
            badge.Margin = new Thickness(10, 0, 0, 0);
            heading.Children.Add(badge);
        }
        heading.Children.Add(title);
        TextBlock path = Trim(view.AddLine(ProjectRow.ShortPath(project.Folder, 72), Look.Caption, Look.Dim), project.Folder);
        path.FontFamily = Look.Mono;
        StackPanel left = new() { Spacing = 4, Children = { heading, path } };
        StackPanel right = Across(12);
        PlayerMatch? match = _session.MatchPlayer(project);
        var choice = _session.SelectedPlayer(project);
        bool automatic = choice.Template == null && choice.Problem == null;
        bool external = automatic && _session.HasExternalPlayer;
        string player = external
            ? "외부 플레이어" + (project.Player is null ? "" : $" · 요구 {project.Player}")
            : match?.Label ?? (_session.InstalledPlayer is { } v ? $"플레이어 {v}" : "플레이어 설치");
        bool warn = !external && (match?.Ok == false || automatic && _session.InstalledPlayer is null);
        StackPanel status = Across(8);
        status.Children.Add(Look.Dot(warn ? Look.Todo : Look.Ok, 7));
        string detail = external ? player : match?.Line ?? player;
        TextBlock info = Trim(view.AddLine(player, 12, warn ? Look.TodoText : Look.Soft), detail);
        info.MaxWidth = _narrow ? 260 : 356;
        status.Children.Add(info);
        if (!automatic)
            right.Children.Add(view.Track("Player 선택", Look.Paint(new Button { Content = status }, ButtonKind.Text), () => OpenPlayers(project)));
        else if (_session.PlayerTool is { } tool)
        {
            Button versions = view.Track("도구 관리에서 확인", Look.Paint(new Button { Content = status, Padding = new Thickness(7) }, ButtonKind.Text),
                () => { _focusTool = tool; Go(Screen.Tools); });
            if (warn)
            {
                status.Children.Add(Look.Icon("M9 6l6 6-6 6", Look.TodoText, 14));
            }
            ToolTip.SetTip(versions, $"{detail} · 도구 관리에서 확인");
            right.Children.Add(versions);
        }
        else
        {
            right.Children.Add(status);
        }
        Button folder = view.AddButton("탐색기에서 보기", () => ShowFolder(project.Folder));
        StackPanel folderLabel = Across(7);
        folderLabel.Children.Add(Look.Icon(Look.FolderIcon, Look.Soft, 17));
        if (!_narrow)
        {
            folderLabel.Children.Add(Look.Label("탐색기에서 보기", 13, Look.Text));
        }
        folder.Content = folderLabel;
        AutomationProperties.SetName(folder, "탐색기에서 보기");
        ToolTip.SetTip(folder, "탐색기에서 보기");
        right.Children.Add(folder);
        DockPanel row = new();
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(left);
        view.Root = new StackPanel { Spacing = 4, Children = { back, row } };
        return view.Root;
    }

    private static string ToolIcon(string role) => role switch
    {
        ToolsFile.WriterRole => Look.WriteIcon,
        ToolsFile.AssetsRole => Look.AssetsIcon,
        ToolsFile.StagerRole => Look.StageIcon,
        _ => Look.RigIcon,
    };

    private Control StoryPicker(WorkbenchView bench)
    {
        string title = bench.Current?.Name ?? (bench.Missing ? "이야기 다시 선택" : "첫 이야기 만들기");
        TextBlock name = Trim(_toolRow.AddLine(title, 20, Look.Text, FontWeight.SemiBold));
        if (bench.Project.Stories.Count <= 1 && !bench.Missing)
        {
            return name;
        }

        MenuFlyout menu = new();
        foreach (ProjectStory story in bench.Project.Stories)
        {
            MenuItem item = _choices.AddMenuItem(menu, story.Name, () => Choose(bench, story));
            item.Header = Trim(Look.Label(story.Name, 14, story == bench.Current ? Look.LinkText : Look.Text), story.Folder);
            item.MaxWidth = 480;
        }

        // 이름만 줄여도 목록을 펼치는 화살표는 남는다.
        DockPanel picker = new();
        Control arrow = Look.Icon(Look.DownIcon, Look.Soft, 16, 2);
        arrow.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(arrow, Dock.Right);
        picker.Children.Add(arrow);
        picker.Children.Add(name);
        Button button = Look.Paint(new Button
        {
            Content = picker, Flyout = menu, Padding = new Thickness(0, 0, 4, 0),
            HorizontalAlignment = HorizontalAlignment.Left, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        }, ButtonKind.Text);
        ToolTip.SetTip(button, $"{title} · 작업할 이야기 선택");
        return button;
    }

    private Control BuildStoryToolbar(WorkbenchView bench)
    {
        ProjectStory? current = bench.Current;
        StackPanel target = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        target.Children.Add(Look.Label(current is not null ? "작업 중인 이야기" : "이야기", Look.Caption, Look.Dim));
        target.Children.Add(StoryPicker(bench));
        string hint = current switch
        {
            null when bench.Missing => bench.Play.Sub,
            null => "「시나리오 편집」을 누르면 첫 이야기를 만들 수 있습니다.",
            { Manuscripts.Count: 0 } => "「시나리오 편집」을 누르면 이 이야기에 원고를 만듭니다.",
            { Manuscripts.Count: > 1 } => $"원고 {current.Manuscripts.Count}개 · 「시나리오 편집」에서 열 파일을 선택하세요.",
            { CanStage: false } => "연출을 시작하려면 「시나리오 편집」에서 대사를 내보내세요.",
            { HasStaging: false } => "「연출 시작」에서 내보낸 대사를 연결하세요.",
            { HasGame: false } => "재생 데이터가 없습니다. 「시나리오 편집」에서 저장한 뒤 다시 확인하세요.",
            _ => Path.GetFileName(current.Manuscript)!,
        };
        TextBlock caption = Trim(Look.Label(hint, Look.Detail, Look.Soft), current?.Manuscript == null ? hint : hint + "\n" + current.Manuscript);
        caption.HorizontalAlignment = HorizontalAlignment.Left;

        StackPanel actions = Across(8);
        foreach (WorkbenchTool tool in bench.Tools.Where(t => t.Role is ToolsFile.WriterRole or ToolsFile.StagerRole))
        {
            if (tool.Role == ToolsFile.StagerRole)
            {
                Button cast = StoryAction("캐릭터·배경 설정", current?.Manuscript != null);
                ToolTip.SetTip(cast, current?.Manuscript != null ? "대사에 캐릭터를 연결하고 장면별 배경과 음악을 설정합니다." : "원고 한 개가 있는 이야기를 선택하세요.");
                actions.Children.Add(_toolRow.Track("캐릭터·배경 설정", cast, () => OpenCasting(bench)));
            }
            bool choose = bench.Choices(tool.Role).Count > 1;
            string label = tool.Role == ToolsFile.StagerRole && current is { HasStaging: false, CanStage: true } ? "연출 시작" : tool.Label;
            if (!tool.Installed && (tool.Problem == null || choose))
                label = tool.Role == ToolsFile.WriterRole ? "시나리오 도구 설치" : "연출 도구 설치";
            Button button = StoryAction(label, tool.Problem is null || choose, dropdown: choose && tool.Installed);
            ToolTip.SetTip(button, choose ? tool.Sub : tool.Problem ?? tool.Sub);
            actions.Children.Add(_toolRow.Track(tool.Label, button, () => OpenTool(bench, tool, button)));
        }

        Button play = StoryAction("미리보기", bench.Play.CanPlay, primary: true);
        ToolTip.SetTip(play, bench.Play.Sub);
        actions.Children.Add(_toolRow.Track("미리보기", play, () => PlayStory(bench, current)));
        Grid toolbar = new() { ColumnDefinitions = new("*,16,Auto"), RowDefinitions = new("Auto,Auto") };
        Grid.SetColumn(actions, 2);
        toolbar.Children.Add(target);
        toolbar.Children.Add(actions);
        if (_narrow)
        {
            // 최소 폭에서도 안내문 전체에 행 하나를 쓸 수 있다.
            caption.Margin = new Thickness(0, 4, 0, 0);
            Grid.SetRow(caption, 1);
            Grid.SetColumnSpan(caption, 3);
            toolbar.Children.Add(caption);
        }
        else
        {
            target.Children.Add(caption);
        }

        _toolRow.Root = new Border
        {
            Background = Look.Tile, Padding = new Thickness(_narrow ? 16 : 20, _narrow ? 8 : 12),
            BorderBrush = Look.TileLine, BorderThickness = new Thickness(0, 1), Child = toolbar,
        };
        return _toolRow.Root;
    }

    private Button StoryAction(string label, bool enabled, bool primary = false, bool dropdown = false)
    {
        StackPanel content = Across(8);
        IBrush foreground = !enabled ? Look.Faint : primary ? Look.OnAccent : Look.Text;
        if (primary) content.Children.Add(Look.Icon(Look.PlayIcon, foreground, Look.IconSize, fill: true));
        content.Children.Add(Look.Label(label, 14, foreground, FontWeight.SemiBold));
        if (dropdown) content.Children.Add(Look.Icon(Look.DownIcon, foreground, 14));
        Button button = Look.Paint(new Button
        {
            Content = content, Height = Look.CommandHeight, Padding = new Thickness(_narrow ? 8 : 12, 0), IsEnabled = enabled,
        }, primary ? ButtonKind.Primary : ButtonKind.Outline);
        AutomationProperties.SetName(button, label);
        ToolTip.SetShowOnDisabled(button, true);
        if (!primary || !enabled)
        {
            button.Resources["ButtonBackground"] = Look.TileLine;
            button.Resources["ButtonBackgroundPointerOver"] = Look.Brush("#404047");
            button.Resources["ButtonBackgroundDisabled"] = Look.Chip;
            button.Resources["ButtonBorderBrushDisabled"] = Look.Chip;
        }
        return button;
    }

    private Control BuildProjectTools(WorkbenchView bench)
    {
        StackPanel section = new() { Spacing = 12 };
        Grid grid = new() { ColumnDefinitions = new(_narrow ? "*,1,*" : "*"), RowDefinitions = new(_narrow ? "Auto" : "Auto,1,Auto"), Background = Look.TileLine };
        int index = 0;
        foreach (WorkbenchTool tool in bench.Tools.Where(t => t.Role is ToolsFile.AssetsRole or ToolsFile.RiggerRole))
        {
            string icon = ToolIcon(tool.Role);
            Grid content = new() { ColumnDefinitions = new("34,*") };
            Control symbol = Look.Icon(icon, Look.Soft, 20);
            content.Children.Add(symbol);
            TextBlock sub = Trim(_toolRow.AddLine(tool.Sub, Look.Caption, Look.Dim));
            sub.Margin = new Thickness(0, 0, 8, 0);
            sub.IsVisible = !_narrow;
            _toolSubs.Add(sub);
            string label = tool.Installed ? tool.Label
                : tool.Role == ToolsFile.AssetsRole ? "에셋 도구 설치" : "모션 도구 설치";
            StackPanel heading = Across(6);
            heading.Children.Add(Look.Label(label, Look.BodySize, Look.Text, FontWeight.SemiBold));
            if (tool.Installed && bench.Choices(tool.Role).Count > 1)
                heading.Children.Add(Look.Icon(Look.DownIcon, Look.Soft, 14));
            StackPanel text = new() { Spacing = 4, Children = { heading, sub } };
            Grid.SetColumn(text, 1);
            content.Children.Add(text);
            Button button = Look.Paint(new Button
            {
                Content = content, Padding = new Thickness(16, _narrow ? 8 : 12), HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            }, ButtonKind.Text);
            button.CornerRadius = new CornerRadius(0);
            AutomationProperties.SetName(button, label);
            ToolTip.SetTip(button, tool.Sub);
            button.Resources["ButtonBackground"] = Look.Panel;
            Grid.SetColumn(button, _narrow ? index : 0);
            Grid.SetRow(button, _narrow ? 0 : index);
            grid.Children.Add(_toolRow.Track(tool.Label, button, () => OpenTool(bench, tool, button)));
            index += 2;
        }

        if (!_narrow)
        {
            section.Children.Add(Look.Label("프로젝트 도구", Look.SectionTitle, Look.Text, FontWeight.SemiBold));
        }
        section.Children.Add(grid);
        return section;
    }

    private Control? BuildMotionFiles(WorkbenchView bench)
    {
        if (bench.Project.MotionFiles.Count == 0 || bench.Tools.FirstOrDefault(t => t.Role == ToolsFile.RiggerRole) is not { } rig)
        {
            return null;
        }

        StackPanel files = new() { Spacing = 2 };
        TextBlock title = Look.Label("모션 파일", Look.BodySize, Look.Text, FontWeight.SemiBold);
        title.Margin = new Thickness(0, 0, 0, 6);
        files.Children.Add(title);
        foreach (string file in bench.Project.MotionFiles)
        {
            string name = Path.GetFileName(file);
            CardView view = new(name);
            _motionViews.Add(view);
            Button open = view.AddButton("모션 편집에서 열기", () => OpenTool(bench, rig, null, file), ButtonKind.Text);
            open.Content = Trim(view.AddLine(name, Look.Detail, Look.Soft), file);
            AutomationProperties.SetName(open, $"모션 편집에서 {name} 열기");
            open.Padding = new Thickness(0, 5);
            open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            open.HorizontalAlignment = HorizontalAlignment.Stretch;
            view.Root = open;
            files.Children.Add(open);
        }
        return files;
    }

    private Control BuildStories(WorkbenchView bench)
    {
        StackPanel section = new() { Spacing = 12 };
        StackPanel heading = Across(10);
        heading.Children.Add(Look.Label("이야기", Look.SectionTitle, Look.Text, FontWeight.SemiBold));
        heading.Children.Add(Look.Label(bench.Project.Stories.Count.ToString(), 14, Look.Dim));
        if (bench.Tools.FirstOrDefault(t => t.Role == ToolsFile.WriterRole) is { } writer)
        {
            heading.Children.Add(_workbenchHead.AddButton(bench.Project.Stories.Count == 0 ? "첫 이야기 만들기" : "새 이야기",
                () => PrepareTool(bench, writer, create: true), bench.Project.Stories.Count == 0 ? ButtonKind.Primary : ButtonKind.Outline));
        }
        if (bench.Current?.Manuscript != null)
            heading.Children.Add(_workbenchHead.AddButton("프로젝트 검사", () => OpenProduction(bench)));
        heading.Children.Add(_workbenchHead.AddButton("Player 템플릿", () => OpenPlayers(bench.Project)));
        if (bench.Current != null)
            heading.Children.Add(_workbenchHead.AddButton("작품 내보내기", () => OpenDistribution(bench)));
        section.Children.Add(heading);
        if (bench.Project.Stories.Count == 0)
        {
            TextBlock empty = _workbenchHead.AddLine("아직 이야기가 없습니다. 이름을 정하면 Story Director에서 첫 대사 카드를 엽니다.", 14, Look.Soft);
            empty.Margin = new Thickness(20, 24);
            section.Children.Add(new Border { Background = Look.Panel, Child = empty });
            return section;
        }

        StackPanel rows = new();
        Grid header = StoryColumns();
        header.Background = Look.PanelHead;
        header.Height = _narrow ? 32 : 36;
        string[] labels = ["이름", "원고", "연출", "재생 데이터", "바로 열기"];
        for (int i = 0; i < labels.Length; i++)
        {
            TextBlock label = Look.Label(labels[i], Look.Caption, Look.Dim, FontWeight.Medium);
            if (i == 4)
            {
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.Margin = new Thickness(0, 0, 10, 0);
            }
            else if (i == 0)
            {
                label.Margin = new Thickness(16, 0, 0, 0);
            }
            Grid.SetColumn(label, i);
            header.Children.Add(label);
        }
        rows.Children.Add(header);
        foreach (ProjectStory story in bench.Project.Stories)
        {
            rows.Children.Add(BuildStoryRow(bench, story));
        }
        section.Children.Add(new Border { Background = Look.Panel, Child = rows });
        return section;
    }

    private static Grid StoryColumns() => new() { ColumnDefinitions = new("1.25*,*,116,96,116") };

    private Control BuildStoryRow(WorkbenchView bench, ProjectStory story)
    {
        bool selected = bench.Current == story;
        CardView view = new(story.Name) { Primary = () => Choose(bench, story) };
        _storyViews.Add(view);
        Grid row = StoryColumns();
        row.Height = _narrow ? 44 : 48;
        Button select = Look.Paint(new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            Padding = new Thickness(0),
        }, ButtonKind.Text);
        select.CornerRadius = new CornerRadius(0);
        select.Resources["ButtonBackground"] = selected ? Look.Selected : Look.Transparent;
        select.Resources["ButtonBackgroundPointerOver"] = selected ? Look.InfoLine : Look.TileHover;
        select.Click += (_, _) => view.Open();
        AutomationProperties.SetName(select, $"{story.Name} · {(selected ? "작업 중" : "선택")}");
        Grid.SetColumnSpan(select, 4);
        row.Children.Add(select);
        Grid name = new() { ColumnDefinitions = new("16,*"), IsHitTestVisible = false };
        if (selected)
        {
            name.Children.Add(new Border { Width = 2, Background = Look.Accent, HorizontalAlignment = HorizontalAlignment.Left });
        }
        TextBlock title = Trim(view.AddLine(story.Name, Look.BodySize, Look.Text, selected ? FontWeight.SemiBold : FontWeight.Normal));
        title.Margin = new Thickness(0, 0, 12, 0);
        Grid.SetColumn(title, 1);
        name.Children.Add(title);
        row.Children.Add(name);

        string manuscript = story.Manuscripts.Count switch
        {
            0 => "—",
            1 => Path.GetFileName(story.Manuscript)!,
            int n => $"원고 {n}개 · 선택",
        };
        string stage = story.HasStaging ? "설정됨" : story.HasDialogue ? "시작 전" : "대사 필요";
        string game = story.HasGame ? "있음" : "없음";
        AddCell(1, manuscript, story.Manuscripts.Count == 0 ? Look.Dim : Look.Soft);
        AddCell(2, stage, story.CanStage ? Look.Soft : Look.Dim);
        AddCell(3, game, story.HasGame ? Look.Text : Look.Dim);
        string stageTip = story.CanStage ? stage : "시나리오 편집에서 대사를 먼저 내보내세요.";
        string playTip = story.HasGame ? "재생 데이터가 있습니다. 미리보기로 내용을 확인하세요." : "재생 데이터가 없습니다.";
        ToolTip.SetTip(select, string.Join("\n", story.Manuscripts.Prepend(story.Folder).Append(stageTip).Append(playTip)));

        StackPanel actions = Across(2);
        foreach (WorkbenchTool tool in bench.Tools.Where(t => t.Role is ToolsFile.WriterRole or ToolsFile.StagerRole))
        {
            string icon = ToolIcon(tool.Role);
            bool enabled = tool.Role != ToolsFile.StagerRole || story.CanStage;
            Button action = RowAction(icon, enabled ? $"{story.Name} · {tool.Label}" : "「시나리오 편집」에서 대사를 먼저 내보내세요.", enabled);
            actions.Children.Add(view.Track(tool.Label, action, () =>
            {
                if (enabled && Choose(bench, story))
                {
                    _toolRow.Click(tool.Label);
                }
            }));
        }
        Button play = RowAction(Look.PlayIcon, story.HasGame ? $"{story.Name} 미리보기 · 현재 선택 유지" : "재생 데이터 없음", story.HasGame);
        actions.Children.Add(view.Track("미리보기", play, () => PlayStory(bench, story)));
        Grid.SetColumn(actions, 4);
        row.Children.Add(actions);
        view.Root = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Look.Line, Background = selected ? Look.Selected : Look.Transparent, Child = row,
        };
        return view.Root;

        void AddCell(int column, string message, IBrush color)
        {
            TextBlock cell = Trim(view.AddLine(message, Look.Detail, color));
            cell.IsHitTestVisible = false;
            cell.Margin = new Thickness(0, 0, 9, 0);
            Grid.SetColumn(cell, column);
            row.Children.Add(cell);
        }
    }

    private static Button RowAction(string icon, string tip, bool enabled)
    {
        Button button = Look.Paint(new Button
        {
            Content = Look.Icon(icon, enabled ? Look.Text : Look.DisabledIcon, Look.IconSize, fill: icon == Look.PlayIcon),
            Width = 34, Height = 34, Padding = new Thickness(0), IsEnabled = enabled,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
        }, ButtonKind.Text);
        AutomationProperties.SetName(button, tip);
        ToolTip.SetShowOnDisabled(button, true);
        ToolTip.SetTip(button, tip);
        return button;
    }

    private bool Choose(WorkbenchView bench, ProjectStory story)
    {
        if (!_session!.SelectStory(bench.Project.Folder, story.Name))
        {
            Rebuild();
            SetStatus("이야기를 찾을 수 없습니다. 목록에서 다시 선택하세요.");
            return false;
        }
        _creating = null;
        if (bench.Current != story)
        {
            Rebuild();
            SetStatus($"작업 중 · {story.Name}");
        }
        return true;
    }

    private void PlayStory(WorkbenchView bench, ProjectStory? story)
    {
        if (story is not { HasGame: true })
        {
            SetStatus(bench.Play.Sub);
            return;
        }
        PlayResult result = _session!.Play(story.Name, bench.Project.Folder);
        SetStatus(result.Message);
    }

    private void OpenTool(WorkbenchView bench, WorkbenchTool tool, Button? anchor, string? file = null)
    {
        IReadOnlyList<string> files = bench.Choices(tool.Role);
        if (tool.Problem is { } problem && files.Count < 2)
        {
            SetStatus($"{tool.Title} — {problem}");
            return;
        }
        if (tool.Role == ToolsFile.WriterRole && bench.Current?.Manuscripts.Count is null or 0)
        {
            PrepareTool(bench, tool, create: true, existing: bench.Current?.Name);
            return;
        }
        if (!tool.Installed)
        {
            PrepareTool(bench, tool, create: false, file: file);
            return;
        }
        if (file is null && anchor is not null && files.Count > 1)
        {
            MenuFlyout menu = new();
            _choices = new CardView(tool.Role);
            foreach (string choice in files)
            {
                MenuItem item = _choices.AddMenuItem(menu, Path.GetFileName(choice), () => OpenTool(bench, tool, null, choice));
                item.Header = Trim(Look.Label(Path.GetFileName(choice), 13, Look.Text), choice);
                item.MaxWidth = 500;
            }
            // 이야기 줄을 눌러 작업대를 다시 지었다면 새 단추가 배치된 뒤에 펼친다.
            if (anchor.IsLoaded)
            {
                menu.ShowAt(anchor);
            }
            else
            {
                anchor.Loaded += (_, _) => menu.ShowAt(anchor);
            }
            return;
        }

        RunResult result = _session!.OpenTool(tool.Role, file, bench);
        string what = file is null ? tool.What : Path.GetFileName(file);
        SetStatus(result.Ok ? $"{tool.Title} · 열기 완료 · {what}" : $"{tool.Title} — {result.Reason}");
    }
}
