using Kl.Core;
#if K05_MODULES
using Ked.Studio.Contract;
#endif
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kl.App;

public sealed partial class MainWindow
{
    // 최근 목록, 키보드, 끌어놓기, 보관함과 이야기 선택도 현재 작품을 바꾸기 전에 여기를 거친다.
    internal bool CanChangeProject(string? folder = null)
    {
#if K05_MODULES
        if (ProjectPrompt != null || CopyDialog != null || StarterDialog != null) return false;
        if (_opened == null || (folder != null && KedProject.Find(folder) == _opened.Root)) return true;
        foreach (var tool in new[] { Tool.Director, Tool.Assets })
        {
            if (!_tabs.TryGetValue(tool, out var tab)) continue;
            bool pending = tab.View is IDialogueView dialogue ? dialogue.Pending : tab.View.Deactivate().Pending;
            if (!pending) continue;
            if (tab.View.TryClose(CloseChoice.Save, default)) continue;
            AskToFinish(tab);
            return false;
        }
#endif
        return true;
    }

#if K05_MODULES
    private readonly TextBlock _projectLabel = Trim(Look.Label("", 15, Look.Text, FontWeight.SemiBold));
    private readonly Border _sampleMark = Look.Badge("견본");
    private readonly Button _menuToggle = new();
    private readonly Flyout _projectFlyout = new() { Placement = PlacementMode.BottomEdgeAlignedLeft };
    private Button _copyProject = null!;
    internal Window? ProjectPrompt { get; private set; }
    internal CardView ProjectActions { get; private set; } = new("");
    internal string ProjectTitle => _projectLabel.Text ?? "";
    internal Button ProjectToggle => _menuToggle;

    private Control ProjectBar()
    {
        var line = new DockPanel { LastChildFill = true };
        var icon = Look.Icon(Look.FolderIcon, Look.InfoText, 19);
        icon.Margin = new Thickness(0, 0, 10, 0);
        var down = Look.Icon(Look.DownIcon, Look.Dim, 15);
        down.Margin = new Thickness(12, 0, 0, 0);
        _sampleMark.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(_sampleMark, Dock.Right);
        DockPanel.SetDock(down, Dock.Right);
        line.Children.Add(icon);
        line.Children.Add(down);
        line.Children.Add(_sampleMark);
        line.Children.Add(_projectLabel);
        Look.Paint(_menuToggle, ButtonKind.Text);
        _menuToggle.Content = line;
        _menuToggle.HorizontalAlignment = HorizontalAlignment.Left;
        _menuToggle.Flyout = _projectFlyout;
        _projectFlyout.Opening += (_, _) => _projectFlyout.Content = ProjectChoices();
        _copyProject = ModuleButton("내 프로젝트로 저장", _ => ShowCopyDialog());
        _copyProject.HorizontalAlignment = HorizontalAlignment.Right;
        DockPanel.SetDock(_copyProject, Dock.Right);
        var bar = new Border
        {
            Height = StudioHeaderHeight, Background = Look.Nav, BorderBrush = Look.Line, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 0, 20, 0),
            Child = new DockPanel { Children = { _copyProject, _menuToggle } }
        };
        DockPanel.SetDock(bar, Dock.Top);
        return bar;
    }

    private void RefreshProjectBar()
    {
        var project = _session!.Project()?.Project;
        _projectLabel.Text = project?.Name ?? "프로젝트 선택";
        ToolTip.SetTip(_projectLabel, project?.Folder ?? "프로젝트 메뉴 열기");
        _sampleMark.IsVisible = project != null && _session.IsSample(project.Folder);
        _copyProject.IsEnabled = project != null;
        ToolTip.SetTip(_menuToggle, project?.Folder ?? "프로젝트 메뉴 열기");
        AutomationProperties.SetName(_menuToggle, $"프로젝트 메뉴 · {_projectLabel.Text}");
    }

    internal Control ProjectChoices()
    {
        var session = _session!;
        ProjectActions = new("");
        var list = new StackPanel { Width = 320, Spacing = 3 };
        void ActionRow(string name, string icon, Action run, bool enabled = true)
        {
            var button = ProjectActions.AddButton(name, () => { _projectFlyout.Hide(); run(); }, ButtonKind.Text);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.IsEnabled = enabled;
            button.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10,
                Children = { Look.Icon(icon, Look.Dim, 17), Look.Label(name, Look.BodySize, Look.Text) }
            };
            AutomationProperties.SetName(button, name);
            list.Children.Add(button);
        }
        ActionRow("새 프로젝트", Look.AddIcon, PickNewProject);
        ActionRow("폴더 열기", Look.FolderIcon, AddFolder);
        ActionRow("사본 저장", Look.FolderAddIcon, ShowCopyDialog, session.Project()?.Project != null);
        list.Children.Add(new Border { Height = 1, Background = Look.Line, Margin = new Thickness(4, 5) });
        var caption = Look.Label("최근 작품", Look.Caption, Look.Dim, FontWeight.SemiBold);
        caption.Margin = new Thickness(10, 4);
        list.Children.Add(caption);
        var recent = new StackPanel { Spacing = 2 };
        foreach (var row in session.ProjectRows().OrderByDescending(r => r.LastUsed ?? r.Opened).Take(8))
        {
            var item = Look.Paint(new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsEnabled = row.CanOpen, Padding = new Thickness(10, 6), Height = 52
            }, ButtonKind.Text);
            var text = new StackPanel { Spacing = 3 };
            text.Children.Add(Trim(Look.Label(row.Name, 14, Look.Text)));
            text.Children.Add(Trim(Look.Label(row.CanOpen ? ProjectRow.ShortPath(row.Folder, 36) : "열 수 없음 · 프로젝트 목록에서 다시 찾기",
                Look.Caption, row.CanOpen ? Look.Dim : Look.TodoText)));
            item.Content = text;
            AutomationProperties.SetName(item, "최근 작품 · " + row.Name);
            ToolTip.SetTip(item, row.Problem ?? row.Folder);
            item.Click += (_, _) => { _projectFlyout.Hide(); OpenProjectFolder(row.Folder); };
            recent.Children.Add(item);
        }
        if (recent.Children.Count == 0)
        {
            var empty = Look.Label("아직 연 작품이 없습니다.", 13, Look.Dim);
            empty.Margin = new Thickness(10, 6);
            recent.Children.Add(empty);
        }
        list.Children.Add(new ScrollViewer { Content = recent, MaxHeight = Math.Clamp(Height - 380, 80, 265) });
        ActionRow("프로젝트 목록", Look.LibraryIcon, () => Navigate(Screen.Projects));
        return list;
    }

#endif
    internal Window? CopyDialog { get; private set; }

    private static Window ProjectDialog(string title, StackPanel body) => new()
    {
        Title = title, Width = 540, SizeToContent = SizeToContent.Height, CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Panel, Content = body
    };

    private static StackPanel DialogBody(string title, string note)
    {
        var text = Look.Label(note, Look.BodySize, Look.Dim);
        text.TextWrapping = TextWrapping.Wrap;
        return new StackPanel
        {
            Margin = new Thickness(26), Spacing = 14,
            Children = { Look.Label(title, 20, Look.Text, FontWeight.Bold), text }
        };
    }

#if K05_MODULES
    private async void AskToFinish(Tab tab)
    {
        string tool = tab.View is IDialogueView ? "스토리" : "리소스";
        var body = DialogBody("저장하지 않은 변경이 있습니다", $"{tool}에서 내용을 저장하거나 입력을 취소한 뒤 다시 시도하세요. 현재 작품은 그대로 열려 있습니다.");
        var prompt = ProjectPrompt = ProjectDialog("변경 내용 확인", body);
        var cancel = ModuleButton("취소", _ => prompt.Close(false));
        cancel.IsCancel = true;
        var edit = Look.Paint(new Button { Content = tool + "에서 확인" }, ButtonKind.Primary);
        edit.Click += (_, _) => prompt.Close(true);
        var row = Across(8);
        row.HorizontalAlignment = HorizontalAlignment.Right;
        row.Children.Add(cancel);
        row.Children.Add(edit);
        body.Children.Add(row);
        var focus = FocusManager?.GetFocusedElement();
        bool review = await prompt.ShowDialog<bool>(this);
        ProjectPrompt = null;
        if (review) Navigate(tab.Screen);
        else
        {
            tab.View.TryClose(CloseChoice.Cancel, default);
            focus?.Focus();
        }
    }

#endif
    internal async void ShowCopyDialog()
    {
        if (CopyDialog != null || _session?.Workbench() is not { } bench || !CanChangeProject()) return;
        var project = bench.Project;
        var origin = _screen;
        const string title = "내 작품으로 저장";
        var body = DialogBody(title, "저장된 원고·연출·리소스를 새 폴더에 복사합니다. 편집 중인 내용은 먼저 저장하세요. 게임이나 편집기가 열려 있으면 사본만 만들고 현재 작품을 유지합니다.");
        var dialog = CopyDialog = ProjectDialog(title, body);
        var name = Look.PaintBox(new TextBox { Text = project.Name + " 사본", MaxLength = 80, Name = "CopyName" });
        var parent = Look.PaintBox(new TextBox { PlaceholderText = "상위 폴더를 선택하세요", Name = "CopyParent" });
        var browse = Look.Paint(new Button { Content = "찾아보기" }, ButtonKind.Outline);
        browse.Click += (_, _) => PickAndRun("사본을 저장할 상위 폴더 선택", folder => parent.Text = folder, dialog);
        browse.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(browse, Dock.Right);
        var path = Trim(Look.Label("", Look.Caption, Look.Dim));
        void UpdatePath() => path.Text = string.IsNullOrWhiteSpace(parent.Text) ? $"원본 · {project.Name}"
            : Path.Combine(parent.Text, name.Text?.Trim() ?? "");
        name.TextChanged += (_, _) => UpdatePath();
        parent.TextChanged += (_, _) => UpdatePath();
        UpdatePath();
        body.Children.Add(Look.Label("프로젝트 이름", 13, Look.Text, FontWeight.SemiBold));
        body.Children.Add(name);
        body.Children.Add(Look.Label("저장할 폴더", 13, Look.Text, FontWeight.SemiBold));
        body.Children.Add(new DockPanel { Children = { browse, parent } });
        body.Children.Add(path);
        var status = Look.Label("", Look.Detail, Look.Blocked);
        status.TextWrapping = TextWrapping.Wrap;
        body.Children.Add(status);
        var buttons = Across(8);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var cancel = Look.Paint(new Button { Content = "취소" }, ButtonKind.Outline);
        cancel.Click += (_, _) => dialog.Close();
        cancel.IsCancel = true;
        bool fromList = _launcher && origin == Screen.Projects;
        var save = Look.Paint(new Button { Content = fromList || _session.WorkspaceInUse(project.Folder) ? "사본 저장" : "저장하고 열기" }, ButtonKind.Primary);
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        body.Children.Add(buttons);
        bool saving = false;
        dialog.Closing += (_, e) => e.Cancel = saving;
        save.Click += async (_, _) =>
        {
            if (saving) return;
            if (_session.Saving || !IsManagementTarget(project, origin))
            {
                status.Text = "원본을 다시 확인하고 사본 저장을 시작하세요.";
                return;
            }
            string folder = parent.Text?.Trim() ?? "", titleText = name.Text?.Trim() ?? "";
            saving = true;
            status.Foreground = Look.Dim;
            status.Text = "사본을 만들고 있습니다…";
            buttons.IsEnabled = name.IsEnabled = parent.IsEnabled = browse.IsEnabled = false;
            var result = await Task.Run(() => _session.SaveProjectCopy(project, folder, titleText));
            saving = false;
            buttons.IsEnabled = name.IsEnabled = parent.IsEnabled = browse.IsEnabled = true;
            if (result.Project is not { } copy)
            {
                status.Foreground = Look.Blocked;
                status.Text = result.Problem;
                return;
            }
            dialog.Close();
            if (!IsManagementTarget(project, origin) || _session.WorkspaceInUse(project.Folder))
            {
                if (fromList && _session.RegisterProject(copy.Folder).Project != null &&
                    _session.RecentProjects.Contains(copy.Folder))
                {
                    if (IsVisible && _screen == Screen.Projects) Rebuild();
                    SetStatus($"{copy.Name} 사본을 목록에 추가했습니다. 현재 작업은 유지됩니다.");
                    return;
                }
                SetStatus($"사본 저장 완료 · 현재 작품 유지 · 폴더 추가에서 {copy.Folder} 선택");
                return;
            }
            var read = _session.OpenProject(copy.Folder);
            if (fromList && read.Project != null)
            {
                _selectedFolder = copy.Folder;
                _search.Text = "";
                Rebuild();
                _selectedRow?.Root.BringIntoView();
                SetStatus($"{copy.Name} 사본을 저장했습니다.");
                return;
            }
            ShowProject(read, "사본을 저장하고 열었습니다.");
        };
        dialog.Opened += (_, _) => { name.Focus(); name.SelectAll(); };
        await dialog.ShowDialog(this);
        CopyDialog = null;
    }
}
