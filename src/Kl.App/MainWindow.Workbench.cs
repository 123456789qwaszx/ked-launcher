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
    private readonly List<TextBlock> _toolSubs = [];
    private CardView _workbenchHead = new(string.Empty);
    private CardView _toolRow = new(string.Empty);
    private CardView _choices = new(string.Empty);

    internal CardView WorkbenchHead => _workbenchHead;
    internal CardView ToolRow => _toolRow;
    internal CardView Choices => _choices;
    internal bool ToolSubsVisible => _toolSubs.Count > 0 && _toolSubs.All(sub => sub.IsVisible);
    internal IReadOnlyList<CardView> StoryViews => _storyViews;

    private void ClearWorkbenchHandles()
    {
#if K05_MODULES
        _refreshGame = null;
#endif
        _storyViews.Clear();
        _toolSubs.Clear();
        _workbenchHead = new CardView(string.Empty);
        _toolRow = new CardView(string.Empty);
        _choices = new CardView(string.Empty);
    }

    private Control BuildWorkbench()
    {
        WorkbenchView bench = _session!.Workbench()!;
        var choice = _session.SelectedPlayer(bench.Project);
        bool hasOthers = bench.Project.Stories.Count > (bench.Current is null ? 0 : 1);
        var header = new StackPanel
        {
            Spacing = _narrow ? 12 : Look.SectionGap, Margin = new Thickness(40, _narrow ? 8 : 18, 40, 0),
            Children = { BuildWorkbenchHead(bench, choice) },
        };
        var toolbar = BuildStoryToolbar(bench);
        var page = new StackPanel { Spacing = Look.SectionGap };
        page.Children.Add(choice.RequiresTemplate ? BoundGame(bench, choice) : TemplateOffer());
#if K05_MODULES
        if (bench.Current != null)
        {
            if (!choice.RequiresTemplate) page.Children.Add(GameTemplates(bench));
            page.Children.Add(toolbar);
        }
        else
#endif
            header.Children.Add(toolbar);
#if K05_MODULES
        if (_session.IsStudioBundle && bench.Current != null)
        {
            if (hasOthers) page.Children.Add(BuildStories(bench));
            return WorkbenchPage(bench, header, page);
        }
#endif
        Control tools = BuildProjectTools(bench);
#if K05_MODULES
        if (_narrow && hasOthers && bench.Tools.Any(t => t.Role == ToolsFile.AssetsRole))
        {
            // 짧은 창에서 도구와 이야기 목록이 서로를 밀어내지 않도록 한 칸을 나눠 쓴다.
            Control stories = BuildStories(bench);
            var list = new RadioButton { Content = "이야기 목록", IsChecked = true };
            var projectTools = new RadioButton { Content = "프로젝트 도구" };
            var switcher = Across(20);
            switcher.Children.Add(list);
            switcher.Children.Add(projectTools);
            header.Children.Add(switcher);
            tools.IsVisible = false;
            projectTools.IsCheckedChanged += (_, _) =>
            {
                tools.IsVisible = projectTools.IsChecked == true;
                stories.IsVisible = !tools.IsVisible;
            };
            page.Children.Add(stories);
            page.Children.Add(tools);
        }
        else
#endif
        if (!hasOthers || _narrow)
        {
            page.Children.Add(tools);
            if (hasOthers) page.Children.Add(BuildStories(bench));
        }
        else
        {
            Grid columns = new() { ColumnDefinitions = new("*,28,256") };
            columns.Children.Add(BuildStories(bench));
            Grid.SetColumn(tools, 2);
            columns.Children.Add(tools);
            page.Children.Add(columns);
        }

        return WorkbenchPage(bench, header, page);
    }

    private Control WorkbenchPage(WorkbenchView bench, StackPanel header, StackPanel page)
    {
        ScrollViewer scroll = Page(page, top: _narrow ? 12 : Look.SectionGap);
        scroll.Tag = bench.Project.Folder;
        if (_body.Child is DockPanel previous && previous.Children.LastOrDefault() is ScrollViewer old && Equals(old.Tag, scroll.Tag))
        {
            Vector offset = old.Offset;
            scroll.Loaded += (_, _) => scroll.Offset = offset;
        }
        DockPanel.SetDock(header, Dock.Top);
        return new DockPanel { Children = { header, scroll } };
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

    private Control BuildWorkbenchHead(WorkbenchView bench, PlayerSelection choice)
    {
        ProjectView project = bench.Project;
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
        StackPanel right = Across(8);
        if (bench.Project.Stories.Count > 0 && bench.Tools.FirstOrDefault(t => t.Role == ToolsFile.WriterRole) is { } writer)
            right.Children.Add(view.AddButton("새 이야기", () => PrepareStory(bench, writer)));
        if (!choice.RequiresTemplate) AddPlayerSelection(bench, choice, right);
        right.Children.Add(view.AddButton("자료 가져오기…", () => Navigate(Screen.Library)));
        Button folder = view.AddButton("탐색기에서 보기", () => ShowFolder(project.Folder));
        StackPanel folderLabel = Across(7);
        folderLabel.Children.Add(Look.Icon(Look.FolderIcon, Look.Soft, 17));
        if (!_narrow)
        {
            folderLabel.Children.Add(Look.Label("탐색기에서 보기", 13, Look.Text));
        }
        folder.Content = folderLabel;
        AutomationProperties.SetName(folder, "탐색기에서 보기");
        ToolTip.SetTip(folder, project.Folder);
        right.Children.Add(folder);
        DockPanel row = new();
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(heading);
        var head = new StackPanel { Spacing = 4, Children = { back, row } };
        if (_session.IsSample(project.Folder))
        {
            string source = _session.SampleSourcePath ?? "출처 기록 없음";
            var locations = new StackPanel
            {
                Orientation = _narrow ? Orientation.Vertical : Orientation.Horizontal,
                Spacing = _narrow ? 2 : 24,
                Children =
                {
                    view.AddLine($"편집 중인 사본   {_session.SampleCopyPath}", Look.Detail, Look.InfoText, FontWeight.SemiBold),
                    view.AddLine($"설치 원본 (보존)   {source}", Look.Detail, Look.Soft),
                },
            };
            head.Children.Add(locations);
        }
        view.Root = head;
        return head;
    }

    private void AddPlayerSelection(WorkbenchView bench, PlayerSelection choice, StackPanel right)
    {
        var project = bench.Project;
        var view = _workbenchHead;
        PlayerMatch? match = _session!.MatchPlayer(project);
        bool automatic = choice.Template == null && choice.Problem == null;
        bool external = automatic && _session.HasExternalPlayer;
        string player = external
            ? "외부 플레이어" + (project.Player is null ? "" : $" · 요구 {project.Player}")
            : match?.Label ?? (_session.InstalledPlayer is { } v ? $"플레이어 {v}" : "플레이어 설치");
#if K05_MODULES
        bool warn = _session.PlaybackStatus(project).Problem != null;
        player = warn ? "확인 필요" : "사용 가능";
#else
        bool warn = !external && (match?.Ok == false || automatic && _session.InstalledPlayer is null);
#endif
        StackPanel status = Across(8);
        status.Children.Add(Look.Dot(warn ? Look.Todo : Look.Ok, 7));
        string detail = external ? player : match?.Line ?? player;
        TextBlock info = Trim(view.AddLine(player, 12, warn ? Look.TodoText : Look.Soft), detail);
        info.MaxWidth = _narrow ? 158 : 220;
        status.Children.Add(info);
        // 묶음에서는 선택 카드에 상세 설정이 있다. 연결 문제와 외부 경로에는 별도 진입점을 남긴다.
#if K05_MODULES
        if (_session.IsStudioBundle && bench.Current != null && !warn && !external)
            right.Children.Add(status);
        else
#endif
        {
            Button template = view.AddButton("Player 템플릿", () => OpenPlayers(project));
            if (warn && automatic && _session.PlayerTool is { } tool)
            {
                Button versions = view.Track("도구 관리에서 확인", Look.Paint(new Button { Content = status, Padding = new Thickness(7) }, ButtonKind.Text),
                    () => { _focusTool = tool; Go(Screen.Tools); });
                AutomationProperties.SetName(versions, $"{player} · 도구 관리에서 확인");
                ToolTip.SetTip(versions, $"{detail} · 도구 관리에서 확인");
                right.Children.Add(versions);
            }
            else
            {
                var label = Across(8);
#if K05_MODULES
                label.Children.Add(Look.Label("상세 설정", Look.Detail, Look.Text));
#else
                label.Children.Add(Look.Label("Player 템플릿", Look.Detail, Look.Text));
#endif
                if (!_narrow) label.Children.Add(status);
                else label.Children.Add(Look.Dot(warn ? Look.Todo : Look.Ok, 7));
                template.Content = label;
                ToolTip.SetTip(template, detail);
                AutomationProperties.SetName(template, $"Player 템플릿 · {player}");
            }
            right.Children.Add(template);
        }
    }

    private Control BuildStoryToolbar(WorkbenchView bench)
    {
        if (bench.Current is not { } current)
        {
            var intro = new StackPanel { Spacing = 6 };
            intro.Children.Add(_workbenchHead.AddLine(bench.Missing ? "이야기를 다시 선택하세요" : "아직 이야기가 없습니다", 18, Look.Text, FontWeight.SemiBold));
            var writer = bench.Tools.FirstOrDefault(t => t.Role == ToolsFile.WriterRole);
            string help = bench.Missing ? "이전에 편집한 이야기를 찾지 못했습니다. 아래 목록에서 선택하세요."
                : writer is null ? "시나리오 편집 도구가 연결되어 있지 않습니다."
                : "이름을 정하면 Story Director에서 첫 대사를 작성할 수 있습니다.";
            intro.Children.Add(_workbenchHead.AddLine(help, Look.Detail, Look.Soft));
            Control body = !bench.Missing && writer != null
                ? ActionBar(intro, _workbenchHead.AddButton("첫 이야기 만들기", () => PrepareStory(bench, writer), ButtonKind.Primary))
                : intro;
            return new Border { Background = Look.Tile, Padding = new Thickness(20, 18), Child = body };
        }

        var target = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        target.Children.Add(Look.Label("작업 중인 이야기", Look.Caption, Look.Dim));
        string files = string.Join("\n", current.Manuscripts.Prepend(current.Folder));
        target.Children.Add(Trim(_toolRow.AddLine(current.Name, 20, Look.Text, FontWeight.SemiBold), files));
        string? hint = current switch
        {
            { Manuscripts.Count: 0 } => "시나리오 편집에서 원고를 만드세요.",
            { Manuscripts.Count: > 1 } => $"원고 {current.Manuscripts.Count}개 중 편집할 파일을 선택하세요.",
            { CanStage: false } => "시나리오 편집에서 대사를 내보내세요.",
            { HasStaging: false } => "연출 시작에서 대사를 연결하세요.",
            { HasGame: false } => "시나리오 편집에서 원고를 저장해 재생 데이터를 만드세요.",
            _ => null,
        };

        StackPanel actions = Across(8);
#if K05_MODULES
        if (_session!.IsStudioBundle)
        {
            foreach (var (tabName, screen) in new[] { ("스토리", Screen.ModuleDirector), ("리소스", Screen.ModuleAssets), ("연출", Screen.ModuleTools) })
                actions.Children.Add(_toolRow.Track(tabName, StoryAction(tabName, true), () => Navigate(screen)));
            var cast = StoryAction("캐릭터·배경 설정", current.Manuscript != null);
            actions.Children.Add(_toolRow.Track("캐릭터·배경 설정", cast, () => OpenCasting(bench)));
        }
        else
#endif
        {
            AddIndependentActions(bench, current, actions);
        }

        var reason = _session!.PlaybackStatus(bench.Project).StoryStartProblem(current.Name, current.Name);
        Button play = StoryAction("미리보기", bench.Play.CanPlay && reason == null, primary: true);
        if (reason != null) hint = reason;
        ToolTip.SetShowOnDisabled(play, true);
        ToolTip.SetTip(play, reason ?? bench.Play.Sub);
        actions.Children.Add(_toolRow.Track("미리보기", play, () => PlayStory(bench, current)));
        var toolbar = ActionBar(target, actions);
        _toolRow.Root = toolbar;
        var finish = Across(6);
        if (_launcher)
        {
            finish.Children.Add(_workbenchHead.AddButton("내 작품으로 저장", ShowCopyDialog));
            finish.Children.Add(_workbenchHead.AddButton("검사 및 배포…", () => OpenDistribution(bench, inspectProject: true)));
        }
        else
        {
            if (current.Manuscript != null)
                finish.Children.Add(_workbenchHead.AddButton("프로젝트 검사", () => OpenDistribution(bench, inspectProject: true), ButtonKind.Text));
            finish.Children.Add(_workbenchHead.AddButton("작품 내보내기", () => OpenDistribution(bench)));
        }
        var caption = Look.Label(hint ?? string.Empty, Look.Detail, Look.Soft);
        caption.TextWrapping = TextWrapping.Wrap;
        var panel = new StackPanel { Spacing = 12, Children = { toolbar, ActionBar(caption, finish) } };
        return new Border
        {
            Background = Look.Tile, Padding = new Thickness(_narrow ? 16 : 20, 14),
            BorderBrush = Look.TileLine, BorderThickness = new Thickness(0, 1), Child = panel,
        };
    }

    private void AddIndependentActions(WorkbenchView bench, ProjectStory current, StackPanel actions)
    {
        foreach (WorkbenchTool tool in bench.Tools.Where(t => t.Role is ToolsFile.WriterRole or ToolsFile.StagerRole))
        {
            if (tool.Role == ToolsFile.StagerRole)
            {
                Button cast = StoryAction("캐릭터·배경 설정", current.Manuscript != null);
                ToolTip.SetTip(cast, current.Manuscript != null ? "대사에 캐릭터를 연결하고 장면별 배경과 음악을 설정합니다." : "원고 한 개가 있는 이야기를 선택하세요.");
                actions.Children.Add(_toolRow.Track("캐릭터·배경 설정", cast, () => OpenCasting(bench)));
            }
            bool choose = bench.Choices(tool.Role).Count > 1;
            string label = tool.Role == ToolsFile.StagerRole && current is { HasStaging: false, CanStage: true } ? "연출 시작" : tool.Label;
            Button button = StoryAction(label, tool.Problem is null || choose, dropdown: choose && tool.Installed);
            ToolTip.SetTip(button, choose ? tool.Sub : tool.Problem ?? tool.Sub);
            actions.Children.Add(_toolRow.Track(tool.Label, button, () => OpenTool(bench, tool, button)));
        }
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
        Grid grid = new() { Background = Look.TileLine };
        foreach (WorkbenchTool tool in bench.Tools.Where(t => t.Role == ToolsFile.AssetsRole))
        {
            Grid content = new() { ColumnDefinitions = new("34,*") };
            Control symbol = Look.Icon(Look.AssetsIcon, Look.Soft, 20);
            content.Children.Add(symbol);
            TextBlock sub = Trim(_toolRow.AddLine(tool.Sub, Look.Caption, Look.Dim));
            sub.Margin = new Thickness(0, 0, 8, 0);
            sub.IsVisible = !_narrow;
            _toolSubs.Add(sub);
            string label = tool.Label;
            StackPanel heading = Across(6);
            heading.Children.Add(Look.Label(label, Look.BodySize, Look.Text, FontWeight.SemiBold));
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
            ToolTip.SetTip(button, tool.Path is null ? tool.Sub : $"{tool.Sub}\n{tool.Path}");
            button.Resources["ButtonBackground"] = Look.Panel;
            grid.Children.Add(_toolRow.Track(tool.Label, button, () => OpenTool(bench, tool, button)));
        }

        if (!_narrow)
        {
            section.Children.Add(Look.Label("프로젝트 도구", Look.SectionTitle, Look.Text, FontWeight.SemiBold));
        }
        section.Children.Add(grid);
        return section;
    }

    private Control BuildStories(WorkbenchView bench)
    {
        StackPanel section = new() { Spacing = 12 };
        section.Children.Add(Look.Label(bench.Missing ? "이야기 선택" : "다른 이야기", Look.SectionTitle, Look.Text, FontWeight.SemiBold));
        StackPanel rows = new();
        Grid header = StoryColumns();
        header.Background = Look.PanelHead;
        header.Height = _narrow ? 32 : 36;
        string[] labels = ["이름", "원고", "연출", "재생 데이터", "비교 재생"];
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
        var status = _session!.PlaybackStatus(bench.Project);
        foreach (ProjectStory story in bench.Project.Stories)
        {
            if (story != bench.Current) rows.Children.Add(BuildStoryRow(bench, story, status));
        }
        section.Children.Add(new Border { Background = Look.Panel, Child = rows });
        return section;
    }

    private static Grid StoryColumns() => new() { ColumnDefinitions = new("*,80,84,104,88") };

    private Control BuildStoryRow(WorkbenchView bench, ProjectStory story, PlayerStatus status)
    {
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
        select.Resources["ButtonBackground"] = Look.Transparent;
        select.Resources["ButtonBackgroundPointerOver"] = Look.TileHover;
        select.Click += (_, _) => view.Open();
        AutomationProperties.SetName(select, $"{story.Name} 편집 대상으로 선택");
        Grid.SetColumnSpan(select, 4);
        row.Children.Add(select);
        TextBlock title = Trim(view.AddLine(story.Name, Look.BodySize, Look.Text));
        title.IsHitTestVisible = false;
        title.Margin = new Thickness(16, 0, 12, 0);
        row.Children.Add(title);
        string manuscript = story.Manuscripts.Count == 0 ? "없음" : $"{story.Manuscripts.Count}개";
        string stage = story.HasStaging ? "설정됨" : story.HasDialogue ? "시작 전" : "대사 필요";
        string game = story.HasGame ? "있음" : "없음";
        AddCell(1, manuscript, story.Manuscripts.Count == 0 ? Look.Dim : Look.Soft);
        AddCell(2, stage, story.CanStage ? Look.Soft : Look.Dim);
        AddCell(3, game, story.HasGame ? Look.Text : Look.Dim);
        string stageTip = story.CanStage ? stage : "시나리오 편집에서 대사를 먼저 내보내세요.";
        string? reason = story.HasGame ? status.StoryStartProblem(story.Name, bench.Current?.Name) : "재생 데이터가 없습니다.";
        string playTip = reason ?? "편집 대상을 바꾸지 않고 재생합니다.";
        ToolTip.SetTip(select, string.Join("\n", story.Manuscripts.Prepend(story.Folder).Append(stageTip).Append(playTip)));

        Button play = Look.Paint(new Button
        {
            Content = Look.Icon(Look.PlayIcon, reason == null ? Look.Text : Look.DisabledIcon, Look.IconSize, fill: true),
            Width = 36, Height = 36, Padding = new Thickness(0), IsEnabled = reason == null,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 10, 0),
        }, ButtonKind.Text);
        AutomationProperties.SetName(play, $"{story.Name} 비교 재생");
        ToolTip.SetShowOnDisabled(play, true);
        ToolTip.SetTip(play, playTip);
        Grid.SetColumn(play, 4);
        row.Children.Add(view.Track("비교 재생", play, () => PlayStory(bench, story)));
        view.Root = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Look.Line, Background = Look.Transparent, Child = row,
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

    private void Choose(WorkbenchView bench, ProjectStory story)
    {
        if (bench.Current?.Name != story.Name && !CanChangeProject()) return;
        if (!_session!.SelectStory(bench.Project.Folder, story.Name))
        {
            Rebuild();
            SetStatus("이야기를 찾을 수 없습니다. 목록에서 다시 선택하세요.");
            return;
        }
        _creating = null;
        SetStatus(string.Empty);
        Rebuild();
    }

    private void PlayStory(WorkbenchView bench, ProjectStory? story)
    {
        if (story is not { HasGame: true })
        {
            SetStatus(bench.Play.Sub);
            return;
        }
        if (Remote?.Root == bench.Project.Folder)
        {
            PlayRemote(story.Name);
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
            PrepareStory(bench, tool, existing: bench.Current?.Name);
            return;
        }
        if (!tool.Installed)
        {
            InstallAndOpen(bench, tool, file);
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
            // 설치 직후에는 새 버튼이 배치된 뒤에 펼친다.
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

        if (Remote?.Root == bench.Project.Folder)
        {
            OpenRemoteEditor(tool.Role,file);
            return;
        }
        if (_launcher && tool.Role is ToolsFile.WriterRole or ToolsFile.AssetsRole or ToolsFile.StagerRole)
        {
            if (_startingRemote || Remote != null || !_session!.TryAttachWorkspace(bench.Project.Folder))
            {
                SetStatus("기존 작업 공간을 먼저 확인하세요.");
                return;
            }
            StartExternal(bench.Project,tool.Role,file);
            return;
        }
        RunResult result = _session!.OpenTool(tool.Role, file, bench);
        string what = file is null ? tool.What : Path.GetFileName(file);
        SetStatus(result.Ok ? $"{tool.Title} · 열기 완료 · {what}" : $"{tool.Title} — {result.Reason}");
    }
}
