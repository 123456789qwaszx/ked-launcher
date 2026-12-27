using Kl.Core;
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
    // 편집기 설치나 작업 공간 전환 도중 두 번째 관리 명령을 시작하지 않는다.
    private bool CanChangeProject()
    {
        if (!_startingRemote && !_requestingWorkspace && !_preparingEditor) return true;
        SetStatus("작업 공간 요청이 끝난 뒤 다시 시도하세요.");
        return false;
    }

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
        var save = Look.Paint(new Button { Content = "사본 저장" }, ButtonKind.Primary);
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
            var notice = result.SourceProblem == null ? "" : " · 출처 기록 확인 필요 · " + result.SourceProblem;
            if (!IsManagementTarget(project, origin) || _session.WorkspaceInUse(project.Folder))
            {
                if (_session.RegisterProject(copy.Folder).Project != null &&
                    _session.RecentProjects.Contains(copy.Folder))
                {
                    if (IsVisible && _screen == Screen.Projects) Rebuild();
                    SetStatus($"{copy.Name} 사본을 목록에 추가했습니다. 현재 작업은 유지됩니다." + notice);
                    return;
                }
                SetStatus($"사본 저장 완료 · 현재 작품 유지 · 폴더 추가에서 {copy.Folder} 선택" + notice);
                return;
            }
            var read = _session.OpenProject(copy.Folder);
            if (read.Project != null)
            {
                _selectedFolder = copy.Folder;
                _search.Text = "";
                Rebuild();
                _selectedRow?.Root.BringIntoView();
                SetStatus($"{copy.Name} 사본을 저장했습니다." + notice);
                return;
            }
            ShowProject(read, "사본을 저장했습니다.");
        };
        dialog.Opened += (_, _) => { name.Focus(); name.SelectAll(); };
        await dialog.ShowDialog(this);
        CopyDialog = null;
    }
}
