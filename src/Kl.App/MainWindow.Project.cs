using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

// 프로젝트(docs/SPEC.md §8.4 · §8.5) — 창의 첫 자리. 마지막에 연 프로젝트의 이야기가 보이고, 이야기마다 「▶ 재생」(플레이어) ·
// 「쓰기」(Story Director) · 「연출」(Story Tools), 프로젝트의 몸짓 저작본마다 「몸짓」(Character Rig)이 선다.
// 머리의 이름 곁에는 「재료」(Story Assets — 프로젝트 폴더를 넘긴다)가 선다. 재료의 점검은 그 툴의 일이다 — 런처는 요약을 짓지 않는다.
// 런처는 프로젝트를 읽기만 한다 — 고치는 것은 툴이다. 쓰는 때는 둘뿐이다: 견본을 받을 때와 빈 프로젝트의 틀을 세울 때.
public sealed partial class MainWindow
{
    private readonly List<CardView> _storyViews = [];
    private readonly List<CardView> _motionViews = [];
    private CardView _projectView = new(string.Empty);
    private ComboBox? _recentPicker;
    private string _projectSignature = string.Empty;

    /// <summary>프로젝트의 머리 — 이름 · 폴더 · 맞는 플레이어 · 단추(폴더 열기 · 견본 열기 · 새 프로젝트). 시험이 보고 누른다.</summary>
    internal CardView ProjectHead => _projectView;

    /// <summary>최근에 연 프로젝트를 고르는 칸 — 둘 이상일 때만 선다.</summary>
    internal ComboBox? RecentPicker => _recentPicker;

    /// <summary>지금 그려진 이야기 — 이름 순. <see cref="CardView.Tool"/>이 이야기의 이름이다.</summary>
    internal IReadOnlyList<CardView> StoryViews => _storyViews;

    /// <summary>지금 그려진 몸짓 저작본 — <see cref="CardView.Tool"/>이 파일의 이름이다.</summary>
    internal IReadOnlyList<CardView> MotionViews => _motionViews;

    /// <summary>프로젝트의 자리를 통째로 다시 짓는다 — 폴더를 다시 읽는다(진실은 폴더다).</summary>
    private void RebuildProject()
    {
        _project.Children.Clear();
        _storyViews.Clear();
        _motionViews.Clear();
        _projectView = new CardView(string.Empty);
        _recentPicker = null;

        if (_session is null)
        {
            return;
        }

        ProjectRead? read = _session.Project();
        ProjectView? project = read?.Project;
        _projectSignature = ProjectSignature(read);

        _project.Children.Add(BuildProjectHead(read));

        if (project is null)
        {
            return;
        }

        foreach (ProjectStory story in project.Stories)
        {
            CardView view = BuildStory(story);
            _storyViews.Add(view);
            _project.Children.Add(view.Root);
        }

        foreach (string file in project.MotionFiles)
        {
            CardView view = BuildMotionFile(file);
            _motionViews.Add(view);
            _project.Children.Add(view.Root);
        }
    }

    /// <summary>프로젝트의 자리에 그려질 것의 지문 — 창으로 돌아왔을 때 달라진 것이 있는지 견준다.</summary>
    private string ProjectSignature(ProjectRead? read)
    {
        List<string> parts = [.. _session!.RecentProjects, "|", _session.InstalledPlayer?.ToString() ?? string.Empty, read?.Problem ?? string.Empty];

        if (read?.Project is { } project)
        {
            parts.AddRange([project.Name, project.Player ?? string.Empty]);
            parts.AddRange(project.Stories.Select(story => $"{story.Name}|{story.Manuscript}|{story.HasStaging}|{story.HasGame}"));
            parts.AddRange(project.MotionFiles);
        }

        return string.Join("\n", parts);
    }

    private Control BuildProjectHead(ProjectRead? read)
    {
        CardView view = _projectView;
        ProjectView? project = read?.Project;
        IReadOnlyList<string> recent = _session!.RecentProjects;

        StackPanel lines = new() { Spacing = 4 };

        if (project is not null)
        {
            // 이름 · 자리 줄 곁의 「재료」 — 맡은 툴(Story Assets)에 프로젝트 폴더를 넘긴다(§6.2).
            StackPanel title = new() { Spacing = 4 };
            title.Children.Add(view.AddLine(project.Name, 18, 1, FontWeight.SemiBold));
            title.Children.Add(view.AddLine(project.Folder, 11, 0.6));

            Button assets = view.AddButton("재료", () => OpenStoryWith(ToolsFile.AssetsRole, project.Folder, project.Name));
            assets.HorizontalAlignment = HorizontalAlignment.Right;
            assets.VerticalAlignment = VerticalAlignment.Top;
            assets.Margin = new Thickness(16, 0, 0, 0);
            ToolTip.SetTip(assets, "이 프로젝트의 재료(인물 · 그림 · 소리)를 Story Assets로 보고 점검한다");

            DockPanel head = new();
            DockPanel.SetDock(assets, Dock.Right);
            head.Children.Add(assets);
            head.Children.Add(title);
            lines.Children.Add(head);

            // 런처의 견본이면 그렇다고 — 플레이어의 새 판에 새 견본이 있으면 「견본 새로 받기」(옛것은 이름만 바꿔 남긴다).
            if (_session.IsSample(project.Folder))
            {
                lines.Children.Add(view.AddLine("런처의 견본이다 — 마음껏 고쳐 본다. 새 견본을 받아도 지금 것은 이름만 바뀌어 samples 폴더에 남는다", 11, 0.6));

                if (_session.NewerSample(project) is { } newer)
                {
                    StackPanel renew = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
                    TextBlock line = view.AddLine($"새 견본이 있다 — 플레이어 {newer}의 것", 12, 1);
                    line.Foreground = WarningBrush;
                    line.VerticalAlignment = VerticalAlignment.Center;
                    renew.Children.Add(line);
                    renew.Children.Add(view.AddButton("견본 새로 받기", RenewSample, small: true));
                    lines.Children.Add(renew);
                }
            }

            if (_session.MatchPlayer(project) is { } match)
            {
                TextBlock line = view.AddLine(match.Line, 11, match.Ok ? 0.6 : 1);

                if (!match.Ok)
                {
                    line.Foreground = WarningBrush;
                }

                lines.Children.Add(line);
            }

            if (project.Stories.Count == 0)
            {
                lines.Children.Add(view.AddLine(
                    $"아직 이야기가 없다 — Story Director의 「새 프로젝트…」로 이 프로젝트의 {KedProject.StoriesFolderName}\\<이야기 이름> 폴더에 만든다", 12, 0.8));
            }
        }
        else
        {
            lines.Children.Add(view.AddLine("프로젝트", 18, 1, FontWeight.SemiBold));

            if (read?.Problem is { } problem)
            {
                // 기억하던 폴더가 사라졌거나 읽히지 않는다.
                lines.Children.Add(view.AddLine(recent[0], 11, 0.6));
                TextBlock line = view.AddLine(problem, 12, 1);
                line.Foreground = WarningBrush;
                lines.Children.Add(line);
            }
            else
            {
                lines.Children.Add(view.AddLine(
                    "만들고 있는 것이 여기에 보인다 — 프로젝트 폴더(ked-project.json이 있는 폴더)를 열거나, 견본을 받아 본다.", 12, 0.8));
            }
        }

        StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 6, 0, 0) };
        buttons.Children.Add(view.AddButton("폴더 열기…", () => PickAndRun("프로젝트 폴더(ked-project.json이 있는 폴더)를 고른다", OpenProjectFolder), small: true));
        buttons.Children.Add(view.AddButton("견본 열기", OpenSample, small: true));
        buttons.Children.Add(view.AddButton("새 프로젝트…", () => PickAndRun("새 프로젝트가 될 빈 폴더를 고른다 — 폴더 이름이 프로젝트의 이름이 된다", NewProject), small: true));

        if (recent.Count > 0)
        {
            buttons.Children.Add(view.AddButton("목록에서 빼기", () => ForgetProject(recent[0]), small: true));
        }

        if (recent.Count > 1)
        {
            ComboBox pick = new()
            {
                ItemsSource = recent.ToList(),
                SelectedIndex = 0,
                FontSize = 11,
                MaxWidth = 260,
                VerticalAlignment = VerticalAlignment.Center,
            };

            pick.SelectionChanged += (_, _) =>
            {
                if (pick.SelectedItem is string chosen && chosen != recent[0])
                {
                    // 고르는 칸이 제 일을 마친 뒤에 다시 짓는다 — 다시 지으면 이 칸은 사라진다.
                    Dispatcher.UIThread.Post(() => OpenProjectFolder(chosen));
                }
            };

            _recentPicker = pick;
            buttons.Children.Add(pick);
        }

        lines.Children.Add(buttons);
        view.Root = new Border { Child = lines };
        return view.Root;
    }

    private CardView BuildStory(ProjectStory story)
    {
        CardView view = new(story.Name);

        StackPanel lines = new() { Spacing = 4 };
        lines.Children.Add(view.AddLine(story.Name, 15, 1, FontWeight.SemiBold));
        lines.Children.Add(view.AddLine(StoryLine(story), 11, 0.7));

        StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };

        Button play = view.AddButton("▶ 재생", () => PlayStory(story.Name));
        play.IsEnabled = story.HasGame;
        ToolTip.SetTip(play, story.HasGame
            ? "플레이어에서 이 이야기를 처음부터 튼다 — 켜져 있으면 그 플레이어로 보낸다"
            : "틀 것이 아직 없다 — 「쓰기」에서 저장하면 game 폴더에 생긴다");
        buttons.Children.Add(play);

        buttons.Children.Add(view.AddButton("쓰기", () => OpenStoryWith(ToolsFile.WriterRole, story.Manuscript ?? story.Folder, story.Name)));
        buttons.Children.Add(view.AddButton("연출", () => OpenStoryWith(ToolsFile.StagerRole, story.Folder, story.Name)));

        DockPanel body = new();
        DockPanel.SetDock(buttons, Dock.Right);
        body.Children.Add(buttons);
        body.Children.Add(lines);

        view.Root = new Border
        {
            Padding = new Thickness(16, 10),
            CornerRadius = new CornerRadius(8),
            Background = CardBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            Child = body,
        };

        return view;
    }

    /// <summary>이야기의 한 줄 — 원고 · 연출 층 · 플레이어가 읽을 것이 있는가.</summary>
    private static string StoryLine(ProjectStory story)
    {
        string manuscript = story.Manuscript is { } path ? $"원고 {Path.GetFileName(path)}" : "원고가 아직 없다";
        string staging = story.HasStaging ? "연출 층 있음" : "연출 층 아직 없음";
        string game = story.HasGame ? "틀 수 있음" : "틀 것이 아직 없음";
        return $"{manuscript}  ·  {staging}  ·  {game}";
    }

    private CardView BuildMotionFile(string file)
    {
        string name = Path.GetFileName(file);
        CardView view = new(name);

        StackPanel lines = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        lines.Children.Add(view.AddLine($"몸짓 · 이모지  —  {name}", 12, 0.9));

        Button open = view.AddButton("몸짓", () => OpenStoryWith(ToolsFile.RiggerRole, file, name));
        open.Margin = new Thickness(16, 0, 0, 0);

        DockPanel body = new();
        DockPanel.SetDock(open, Dock.Right);
        body.Children.Add(open);
        body.Children.Add(lines);

        view.Root = new Border
        {
            Padding = new Thickness(16, 8),
            CornerRadius = new CornerRadius(8),
            Background = CardBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            Child = body,
        };

        return view;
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

    /// <summary>프로젝트를 연다 — 「폴더 열기…」로 고른 것 · 최근 목록에서 고른 것.</summary>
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

    private void ShowProject(ProjectRead? read, string done)
    {
        if (read is null)
        {
            return;
        }

        Rebuild();
        SetStatus(read.Project is { } project ? $"{project.Name} — {done}" : read.Problem ?? "프로젝트를 열지 못했다");
    }

    private void ForgetProject(string folder)
    {
        _session?.ForgetProject(folder);
        Rebuild();
        SetStatus($"목록에서 뺐다(폴더는 그대로다) — {folder}");
    }

    private void PlayStory(string story)
    {
        if (_session is not null)
        {
            SetStatus(_session.Play(story).Message);
        }
    }

    /// <summary>그 일을 맡은 툴을 열 것과 함께 연다 — 「쓰기」 · 「연출」 · 「몸짓」.</summary>
    private void OpenStoryWith(string role, string path, string what)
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
