using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private string? _creating;

    internal void SelectCreatedStory()
    {
        if (_creating == null || _session?.Project()?.Project is not { } project) return;
        if (project.ProjectId != _creating) { _creating = null; return; }
        if (project.Story?.Manuscript == null) return;
        _creating = null;
        Rebuild();
        SetStatus("원고가 생성되었습니다.");
    }


    private bool _preparingEditor;
    private async void InstallAndOpen(WorkbenchView bench, WorkbenchTool tool, string? file)
    {
        if (_preparingEditor) return;
        _preparingEditor = true;
        try
        {
            if (_refreshing) await _refreshTask;
            bool Current() => IsVisible && _screen == Screen.Workbench;
            if (!Current() || !CanInstall) return;
            if (!await EditorInstall.Ensure(this, _session!, bench, tool, SetStatus, Current)) return;
            Rebuild();
            if (_session!.Workbench()?.Tools.FirstOrDefault(t => t.Role == tool.Role) is not { Installed: true } installed) return;
            if (_session.Workbench()?.Project.Manifest == bench.Project.Manifest)
                OpenTool(bench, installed, null, file);
        }
        finally { _preparingEditor = false; }
    }

    private async void PrepareStory(WorkbenchView bench, WorkbenchTool tool)
    {
        LauncherSession session = _session!;
        bool install = !tool.Installed || !session.SupportsStoryCreation(tool.Tool);
        ToolChange? change = null;
        if (install)
        {
            if (_refreshing)
            {
                SetStatus("설치할 버전을 확인하고 있습니다…");
                await _refreshTask;
                if (!IsVisible || _screen != Screen.Workbench || session.Workbench() is not { } current ||
                    current.Project.Folder != bench.Project.Folder || current.Project.Manifest != bench.Project.Manifest || OwnedWindows.Count > 0)
                {
                    return;
                }
            }
            ToolCard card = await session.EditorReleaseAsync(tool.Tool, CancellationToken.None);
            if (!IsVisible || _screen != Screen.Workbench || session.Workbench()?.Project.Folder != bench.Project.Folder) return;
            if (card.Available is not { } version || !session.SupportsStoryCreation(tool.Tool, available: true))
            {
                _focusTool = tool.Tool;
                Go(Screen.Tools);
                SetStatus("원고 만들기를 지원하는 Story Director가 필요합니다. 새로 고침 후 버전을 확인하세요.");
                return;
            }
            change = new(tool.Tool, card.Title, card.Picked, version);
        }

        string title = "원고 만들기";
        StackPanel body = new() { Margin = new Thickness(24), Spacing = 12 };
        Window dialog = new()
        {
            Title = title, Width = 432, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body, Background = Look.Panel,
        };
        CardView view = new("prepare");
        body.Children.Add(view.AddLine(bench.Project.Name, 13, Look.Dim));
        body.Children.Add(view.AddLine("Story Director에서 첫 챕터와 대사를 작성합니다.", 14, Look.Text));
        if (change is not null)
        {
            string action = tool.Installed ? "업데이트" : "설치";
            body.Children.Add(view.AddLine($"{change.Title} {change.Version} 버전을 {action}한 뒤 작업을 시작합니다.", 14, Look.Soft));
            foreach (string warning in session.PreviewUpdates([change]))
            {
                body.Children.Add(view.AddLine(warning, 13, Look.Soft));
            }
        }
        TextBlock error = view.AddLine("", 13, Look.Soft);
        body.Children.Add(error);
        StackPanel buttons = Across(8);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        Button cancel = view.AddButton("취소", () => dialog.Close(false));
        cancel.IsCancel = true;
        buttons.Children.Add(cancel);
        string submit = change is null ? "만들고 편집하기" : tool.Installed ? "업데이트 후 열기" : "설치 후 열기";
        Button ok = view.AddButton(submit, () => dialog.Close(true), ButtonKind.Primary);
        ok.IsDefault = true;
        buttons.Children.Add(ok);
        body.Children.Add(buttons);
        if (KedProject.ManuscriptProblem(bench.Project) is { } problem)
        {
            error.Text = problem;
            ok.IsEnabled = false;
        }
        if (!await dialog.ShowDialog<bool>(this))
        {
            return;
        }
        if (change is not null)
        {
            if (!CanInstall || _downloads.ContainsKey(tool.Tool))
            {
                SetStatus("버전 확인 또는 설치가 끝난 뒤 다시 시도하세요.");
                return;
            }
            bool okInstall = await EditorInstall.Download(this, session, change, SetStatus);
            if (IsVisible) Rebuild();
            if (!okInstall) return;
        }
        if (!IsVisible || _screen != Screen.Workbench || session.Workbench() is not { } now ||
            now.Project.Folder != bench.Project.Folder || now.Project.Manifest != bench.Project.Manifest) return;
        RunResult result = session.CreateManuscript(bench.Project);
        if (result.Ok) _creating = bench.Project.ProjectId;
        SetStatus(result.Ok ? "Story Director에 원고 생성을 요청했습니다." : result.Reason!);
    }
}
