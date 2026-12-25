using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kl.App;

public sealed partial class MainWindow
{
    private bool _checkingWorkbench;

    private Control BuildComponents()
    {
        var session = _session!;
        var section = new StackPanel { Spacing = 8 };
        section.Children.Add(_toolsHead.AddLine("런처 구성 요소", 16, Look.Text, FontWeight.SemiBold));
        var rows = new StackPanel { Spacing = 12, Margin = Look.RowPadding };
        section.Children.Add(Look.Frame(rows, Look.Panel));

        void Row(string name, string status, Button? action)
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("150,16,*,16,Auto") };
            AddCell(grid, _toolsHead.AddLine(name, 14, Look.Text, FontWeight.Medium), 0);
            AddCell(grid, _toolsHead.AddLine(status, Look.Detail, Look.Soft), 1);
            if (action != null) AddCell(grid, action, 2);
            rows.Children.Add(grid);
        }

        var release = session.LauncherReleases;
        string state = session.Offline ? "오프라인" : release.Problem != null ? "조회 실패"
            : release.NeedsNewerLauncher ? "런처 업데이트 필요"
            : session.NewerLauncher is { } version ? $"새 버전 {version}"
            : release.Latest == null ? "최신 버전 미확인" : "최신";
        Row($"런처 {session.LauncherVersion}", $"{state} · Workbench와 함께 수동 업데이트",
            session.SelfPage == null ? null : _toolsHead.AddButton("릴리스 보기", OpenSelfPage));

        string workbench;
        try { workbench = WorkbenchPackage.Read(WorkbenchExe) + " · 런처에 포함"; }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            workbench = e.Message;
        }
        var check = _toolsHead.AddButton(_checkingWorkbench ? "검사 중…" : "파일 검사", CheckWorkbench);
        check.IsEnabled = !_checkingWorkbench;
        Row("Workbench", workbench, check);

        var editor = session.TemplateEditorStatus();
        var install = _toolsHead.AddButton(editor.Exists ? "배포 폴더로 교체…" : "배포 폴더에서 설치…",
            () => PickAndRun("Template Editor 배포 폴더 선택", ConfirmEditorInstall));
        install.IsEnabled = CanChange && session.WriteProblem == null && !session.EditingTemplate;
        Row("Template Editor", session.EditingTemplate ? "편집 종료 후 교체할 수 있습니다." : editor.Status, install);
        return section;
    }

    private async void CheckWorkbench()
    {
        if (_checkingWorkbench) return;
        _checkingWorkbench = true;
        Rebuild();
        string result;
        try
        {
            await Task.Run(() => WorkbenchPackage.Check(WorkbenchExe));
            result = "Workbench 버전과 실행 파일이 설치 정보와 일치합니다.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            result = e.Message;
        }
        finally { _checkingWorkbench = false; }
        if (IsVisible && _screen == Screen.Tools)
        {
            Rebuild();
            SetStatus(result);
        }
    }

    private async void ConfirmEditorInstall(string folder)
    {
        if (_session == null || !CanChange) return;
        var dialog = new Window
        {
            Title = "Template Editor 설치", Width = 520, SizeToContent = SizeToContent.Height,
            CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Body
        };
        var body = new StackPanel { Spacing = 14, Margin = new Thickness(22) };
        body.Children.Add(Look.Label("신뢰하는 제작자의 배포 폴더인지 확인하세요.", 16, Look.Text, FontWeight.SemiBold));
        var path = Look.Label(folder, 13, Look.Soft);
        path.TextWrapping = TextWrapping.Wrap;
        body.Children.Add(path);
        body.Children.Add(Look.Label("폴더 전체를 복사하며 기존 설치본은 별도 폴더에 보관합니다.", 13, Look.Soft));
        var message = Look.Label("", 13, Look.TodoText);
        message.TextWrapping = TextWrapping.Wrap;
        body.Children.Add(message);
        var buttons = Across(8);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var cancel = Look.Paint(new Button { Content = "취소", IsCancel = true }, ButtonKind.Text);
        var ok = Look.Paint(new Button { Content = "설치" }, ButtonKind.Primary);
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        body.Children.Add(buttons);
        dialog.Content = body;
        dialog.Closing += (_, e) => e.Cancel = !buttons.IsEnabled;
        cancel.Click += (_, _) => dialog.Close();
        string? backup = null;
        ok.Click += async (_, _) =>
        {
            buttons.IsEnabled = false;
            message.Text = "배포 폴더를 복사하고 있습니다…";
            try { backup = await Task.Run(() => _session.InstallTemplateEditor(folder)); }
            catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                message.Text = e.Message;
                return;
            }
            finally { buttons.IsEnabled = true; }
            dialog.Close(true);
        };
        if (await dialog.ShowDialog<bool>(this))
        {
            Rebuild();
            SetStatus(backup == null ? "Template Editor를 설치했습니다." : $"Template Editor를 교체했습니다. 이전 설치본 · {backup}");
        }
    }
}
