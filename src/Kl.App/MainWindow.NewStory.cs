using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private (string Folder, string Name)? _creating;

    // 편집기 프로세스가 뜬 시점에는 원고가 아직 없다. 돌아왔을 때 실제 저장된 원고만 선택한다.
    internal void SelectCreatedStory()
    {
        if (_creating is not { } pending || _session?.Project()?.Project is not { } project)
        {
            return;
        }
        if (project.Folder != pending.Folder)
        {
            _creating = null;
            return;
        }

        // 설치 대화상자가 닫히거나 편집기가 켜지는 동안에도 창이 활성화될 수 있다.
        // 다른 이야기를 직접 고르기 전까지 다음 활성화에서 다시 확인한다.
        if (project.Stories.Any(s => s.Name == pending.Name && s.Manuscripts.Count == 1) &&
            CanChangeProject() && _session.SelectStory(project.Folder, pending.Name))
        {
            _creating = null;
            Rebuild();
            SetStatus($"작업 중 · {pending.Name}");
        }
    }

    private bool _preparingEditor;
    private async void InstallAndOpen(WorkbenchView bench, WorkbenchTool tool, string? file)
    {
        if (_preparingEditor) return;
        _preparingEditor = true;
        try
        {
            if (_refreshing) await _refreshTask;
            bool Current() => IsVisible && _screen == Screen.Workbench && Editor == null;
            if (!Current() || !CanInstall) return;
            if (!await EditorInstall.Ensure(this, _session!, bench, tool, SetStatus, Current)) return;
            Rebuild();
            if (_session!.Workbench()?.Tools.FirstOrDefault(t => t.Role == tool.Role) is not { Installed: true } installed) return;
            if (file == null && bench.Choices(tool.Role).Count > 1) _toolRow.Click(tool.Label);
            else OpenTool(bench, installed, null, file);
        }
        finally { _preparingEditor = false; }
    }

    private async void PrepareStory(WorkbenchView bench, WorkbenchTool tool, string? existing = null)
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
                    current.Project.Folder != bench.Project.Folder || current.Current?.Name != bench.Current?.Name || OwnedWindows.Count > 0)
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
                SetStatus("새 이야기 만들기를 지원하는 Story Director가 필요합니다. 새로 고침 후 버전을 확인하세요.");
                return;
            }
            change = new(tool.Tool, card.Title, card.Picked, version);
        }

        string title = existing is not null ? "원고 만들기"
            : bench.Project.Stories.Count == 0 ? "첫 이야기 만들기" : "새 이야기";
        StackPanel body = new() { Margin = new Thickness(24), Spacing = 12 };
        Window dialog = new()
        {
            Title = title, Width = 432, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body, Background = Look.Panel,
        };
        CardView view = new("prepare");
        body.Children.Add(view.AddLine(bench.Project.Name, 13, Look.Dim));
        body.Children.Add(view.AddLine("이야기 이름", 18, Look.Text, FontWeight.SemiBold));
        TextBox input = new() { Text = existing ?? (bench.Project.Stories.Count == 0 ? "MainStory" : ""), IsReadOnly = existing is not null };
        body.Children.Add(input);
        body.Children.Add(view.AddLine("영문, 숫자, 밑줄(_)을 사용할 수 있습니다.\n첫 챕터와 대사 카드가 함께 열립니다.", 13, Look.Soft));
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
        void Validate()
        {
            string? problem = KedProject.StoryProblem(bench.Project, input.Text ?? "", existing is not null);
            error.Text = problem;
            error.IsVisible = problem is not null;
            ok.IsEnabled = problem is null;
        }
        input.TextChanged += (_, _) => Validate();
        Validate();
        if (existing is null)
        {
            dialog.Opened += (_, _) => { input.Focus(); input.SelectAll(); };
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
            now.Project.Folder != bench.Project.Folder || now.Current?.Name != bench.Current?.Name) return;
        string name = input.Text!;
        RunResult result = session.CreateStory(bench.Project.Folder, name, existing is not null);
        if (result.Ok) _creating = (bench.Project.Folder, name);
        SetStatus(result.Ok ? $"{name} · Story Director에 원고 생성을 요청했습니다." : result.Reason!);
    }
}
