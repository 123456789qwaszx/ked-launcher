#if K05_MODULES
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using Kl.Core;
using Ked.Studio.Contract;

namespace Kl.App;

public sealed partial class MainWindow
{
    private sealed record Tab(Screen Screen, IView<Control> View, DockPanel Page, TextBlock Note, string Title);
    private readonly Dictionary<Tool, Tab> _tabs = new();
    private Tab? _active;
    private Project? _opened;
    internal StudioPackages Packages { get; init; } = new(Path.Combine(AppContext.BaseDirectory, "studio"));
    internal IView<Control>? ActiveView => _active?.View;
    internal string? ModuleNote => _active?.Note.Text;
    internal Change? LastChange { get; private set; }

    private static Button ModuleButton(string label, Action<Button> click)
    {
        var button = Look.Paint(new Button { Content = label }, ButtonKind.Outline);
        button.Click += (_, _) => click(button);
        return button;
    }

    private void Independent(Tool tool, Button button)
    {
        string role = tool switch
        {
            Tool.Assets => ToolsFile.AssetsRole,
            Tool.Director => ToolsFile.WriterRole,
            _ => ToolsFile.StagerRole
        };
        if (_session!.Workbench() is { } bench && bench.Tools.FirstOrDefault(t => t.Role == role) is { } item)
            OpenTool(bench, item, button);
        else Navigate(Screen.Tools);
    }

    private void Changed(Change change)
    {
        if (change.Project != _opened || !_tabs.TryGetValue(change.Tool, out var tab)) return;
        LastChange = change;
        tab.Note.Text = tab.Title + (change.Saved ? " · 저장됨" : " · 저장 실패 · 외부 변경 또는 쓰기 권한을 확인하세요.");
        if (!change.Saved) SetStatus(tab.Note.Text);
    }

    internal bool MoveModule(Target target)
    {
        if (_active?.View.Activate(target) == true) return true;
        SetStatus("이 화면에서 요청한 대상을 찾을 수 없습니다.");
        return false;
    }

    private void Attach(Tool tool, Project project, IModule<Control> module, string version)
    {
        IView<Control>? view = null;
        PlayerInfo Inspect()
        {
            if (_session!.Project()?.Project is not { } current || current.Folder != project.Root)
                return new("Player", null, "현재 작품이 바뀌었습니다.");
            var status = _session.PlaybackStatus(current);
            Version? version = status.Template is { Id: PlayerTemplate.BuiltIn } builtin
                ? Version.Parse(builtin.Version) : null;
            var feature = tool switch
            {
                Tool.Assets => PlayerFeature.Stand,
                Tool.Tools => PlayerFeature.PreviewLine,
                _ => PlayerFeature.Story
            };
            string? problem = status.Unavailable(feature);
            if (tool != Tool.Assets && !current.Stories.Any(s => s.Name == project.Story && s.HasGame))
                problem = "이 이야기의 재생 데이터를 먼저 만드세요.";
            return new(status.Label, version, problem);
        }
        PlaybackReply Send(Playback action)
        {
            if (view == null || _active?.View != view || _opened != project ||
                _session!.Workbench() is not { } bench || bench.Project.Folder != project.Root ||
                bench.Current?.Name != project.Story)
                return new(false, "현재 작품과 탭을 다시 확인하세요.");

            if (PendingDialogue && tool != Tool.Assets)
                return new(false, "대사를 먼저 저장하거나 입력을 취소하세요.");
            PlayResult result = (tool, action) switch
            {
                (Tool.Director, StartStory) when project.Story != null =>
                    _session.Play(project.Story, project.Root),
                (Tool.Tools, PreviewLine line) when project.Story != null =>
                    _session.PreviewLine(project.Root, project.Story, line.Id),
                (Tool.Assets, Stand stand) =>
                    _session.ShowStand(project.Root, new(stand.Character, stand.Outfit, stand.Expression,
                        stand.Background, stand.Beside), stand.PreviousRequest),
                _ => new(PlayOutcome.Failed, "이 탭에서 지원하지 않는 재생 요청입니다.")
            };
            SetStatus(result.Message);
            return new(result.Ok, result.Message);
        }
        var source = tool == Tool.Director && project.Story != null ? new StorySync(project.Root, project.Story) : null;
        view = module.Open(project, Changed, new PlayerPort(Inspect, Send));
        try
        {
            if (!view.Activate(null)) throw new InvalidOperationException("활성화 거부");
            string title = $"{tool} {version}" + (view.ReadOnly ? " · 읽기 전용" : "");
            var note = Look.Label(title, 13, Look.Text);
            note.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
            var bar = new DockPanel { Margin = new Thickness(12, 4) };
            var independent = ModuleButton("독립 실행", b => Independent(tool, b));
            DockPanel.SetDock(independent, Dock.Right);
            bar.Children.Add(independent);
            if (source != null && view is IDialogueView dialogue && module is IDialogueExporter director)
            {
                _sync = source;
                dialogue.Bind(edit => SaveDialogue(project, view, director, edit));
                var reload = ModuleButton("원본 다시 열기", _ => ReloadDialogue());
                DockPanel.SetDock(reload, Dock.Right);
                bar.Children.Add(reload);
            }
            bar.Children.Add(note);
            DockPanel.SetDock(bar, Dock.Top);
            var page = new DockPanel { Children = { bar, view.Body } };
            _body.Child = page;
            page.UpdateLayout();
            // 탭을 떼는 동안에도 커서 위치를 계산할 수 있게 입력란의 글꼴을 유지한다.
            if (view is IDialogueView)
                foreach (var presenter in page.GetVisualDescendants().OfType<TextPresenter>())
                    presenter.FontFamily = presenter.FontFamily;
            _tabs.Add(tool, new Tab(_screen, view, page, note, title));
        }
        catch
        {
            _body.Child = null;
            view.Dispose();
            throw;
        }
    }

    private bool ShowModule()
    {
        var bench = _session!.Workbench();
        foreach (var name in new[] { "리소스", "스토리", "연출" }) _navButtons[name].IsEnabled = bench != null;
        var project = bench == null ? null : new Project(bench.Project.Folder, bench.Current?.Name);
        if (_opened != null && _opened != project && !CloseModules()) return true;

        Tool? selected = _screen switch
        {
            Screen.ModuleAssets => Tool.Assets,
            Screen.ModuleDirector => Tool.Director,
            Screen.ModuleTools => Tool.Tools,
            _ => null,
        };
        if (_active != null && _active.Screen != _screen)
        {
            _active.View.Deactivate();
            _active = null;
        }
        if (selected is not { } tool) return false;
        if (project == null) { _screen = Screen.Projects; return false; }
        if (_active != null) return true;
        _opened = project;
        try
        {
            if (!_tabs.TryGetValue(tool, out var tab))
            {
                string warning = Packages.Mount(tool, (module, version) => Attach(tool, project, module, version));
                tab = _tabs[tool];
                if (warning.Length != 0) tab.Note.Text += " · " + warning;
            }
            else
            {
                if (!tab.View.Activate(null)) throw new InvalidOperationException("다시 열 수 없습니다.");
                _body.Child = tab.Page;
            }
            _active = tab;
        }
        catch (Exception ex)
        {
            var error = Look.Label($"{tool} · {ex.GetBaseException().Message}\n프로젝트와 호환 패키지를 확인하세요.", 15, Look.Text);
            error.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
            _body.Child = Page(new StackPanel
            {
                Spacing = 12, Children = { error, ModuleButton("다시 시도", _ => Rebuild()),
                    ModuleButton("독립 실행", b => Independent(tool, b)) }
            });
        }
        return true;
    }

    private bool CloseModules()
    {
        foreach (var (tool, tab) in _tabs)
        {
            if (tab.View.TryClose(CloseChoice.Save, default)) continue;
            if (_active != tab)
            {
                _active?.View.Deactivate();
                tab.View.Activate(null);
            }
            _screen = tab.Screen;
            _active = tab;
            _body.Child = tab.Page;
            tab.Note.Text = tab.View is IDialogueView ? "대사를 저장하거나 입력을 취소한 뒤 닫으세요."
                : "저장 실패 · 편집 내용을 확인한 뒤 다시 닫으세요.";
            if (tab.Page.Children[0] is DockPanel bar && bar.Children.Count == 2)
            {
                var discard = ModuleButton("미저장 변경 버리고 탭 닫기", _ =>
                {
                    if (!tab.View.TryClose(CloseChoice.Discard, default)) return;
                    _body.Child = null;
                    tab.View.Dispose();
                    _tabs.Remove(tool);
                    _active = null;
                    Navigate(Screen.Workbench);
                });
                DockPanel.SetDock(discard, Dock.Right);
                bar.Children.Insert(0, discard);
            }
            return false;
        }
        if (_active != null) _body.Child = null;
        foreach (var tab in _tabs.Values) tab.View.Dispose();
        _tabs.Clear();
        _active = null;
        _sync = null;
        _opened = null;
        LastChange = null;
        return true;
    }
}
#endif
