using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

// 작업대(docs/SPEC.md §8.4) — 프로젝트 하나. 머리(「← 프로젝트」 · 이름 · 자리 · 맞는 플레이어 · 「탐색기에서 보기」), 이야기마다
// 「쓰기」(Story Director) · 「연출」(Story Tools) · 「▶ 재생」(플레이어), 몸짓 저작본마다 「몸짓에서 열기」(Character Rig).
// 런처는 프로젝트를 읽기만 한다 — 고치는 것은 툴이다. 재료의 점검은 Story Assets의 일이다 — 런처는 요약을 짓지 않는다.
public sealed partial class MainWindow
{
    private readonly List<CardView> _storyViews = [];
    private readonly List<CardView> _motionViews = [];
    private CardView _workbenchHead = new(string.Empty);

    /// <summary>작업대의 머리 — 이름 · 자리 · 맞는 플레이어 · 「← 프로젝트」 · 「탐색기에서 보기」. 시험이 보고 누른다.</summary>
    internal CardView WorkbenchHead => _workbenchHead;

    /// <summary>지금 그려진 이야기 — 이름 순. <see cref="CardView.Tool"/>이 이야기의 이름이다.</summary>
    internal IReadOnlyList<CardView> StoryViews => _storyViews;

    /// <summary>지금 그려진 몸짓 저작본 — <see cref="CardView.Tool"/>이 파일의 이름이다.</summary>
    internal IReadOnlyList<CardView> MotionViews => _motionViews;

    private void ClearWorkbenchHandles()
    {
        _storyViews.Clear();
        _motionViews.Clear();
        _workbenchHead = new CardView(string.Empty);
    }

    private Control BuildWorkbench()
    {
        ProjectView project = _session!.Project()!.Project!;
        StackPanel page = new() { Spacing = 24 };

        page.Children.Add(BuildWorkbenchHead(project));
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
        }, ButtonKind.Text), () => Go(Screen.Projects));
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
        Button assets = view.AddButton("재료", () => OpenWith(ToolsFile.AssetsRole, project.Folder, project.Name));
        ToolTip.SetTip(assets, "이 프로젝트의 재료(인물 · 그림 · 소리)를 Story Assets로 보고 점검한다");
        right.Children.Add(assets);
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

    private Control BuildStories(ProjectView project)
    {
        StackPanel section = new() { Spacing = 8 };
        StackPanel title = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        title.Children.Add(Look.Label("이야기", 15, Look.Text, FontWeight.Bold));
        title.Children.Add(Look.Label($"{KedProject.StoriesFolderName}\\ 아래의 폴더 — 새 이야기는 Story Director에서 만든다", 12, Look.Faint));
        section.Children.Add(title);

        if (project.Stories.Count == 0)
        {
            section.Children.Add(Look.Frame(new Border
            {
                Padding = new Thickness(16, 16),
                Child = _workbenchHead.AddLine(
                    $"아직 이야기가 없다 — Story Director의 「새 프로젝트…」로 이 프로젝트의 {KedProject.StoriesFolderName}\\<이야기 이름> 폴더에 만든다", 13, Look.Dim),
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
        name.Width = 200;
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

    private void PlayStory(string story)
    {
        if (_session is not null)
        {
            SetStatus(_session.Play(story).Message);
        }
    }

    /// <summary>그 일을 맡은 툴을 열 것과 함께 연다 — 「쓰기」 · 「연출」 · 「몸짓」 · 「재료」.</summary>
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
