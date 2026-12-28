using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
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

    private void OpenStoryEditor(WorkbenchView bench)
    {
        if (bench.Tools.FirstOrDefault(t => t.Role == ToolsFile.WriterRole) is { } writer)
            OpenTool(bench, writer);
        else SetStatus("Story Director가 연결되어 있지 않습니다. 설치 탭을 확인하세요.");
    }

    private void OpenTool(WorkbenchView bench, WorkbenchTool tool)
    {
        if (tool.Problem is { } problem)
        {
            SetStatus($"{tool.Title} — {problem}");
            return;
        }
        if (tool.Role == ToolsFile.WriterRole && bench.Current?.Manuscript == null)
        {
            PrepareStory(bench, tool);
            return;
        }
        if (!tool.Installed)
        {
            InstallAndOpen(bench, tool);
            return;
        }
        RequestWorkspace(bench.Project, tool.Role);
    }

    private void RequestWorkspace(ProjectView project, string? editor = null)
    {
        if (!IsManagementTarget(project, Screen.Projects) || _session == null) return;
        if (Remote is { } remote)
        {
            if (remote.Root != project.Folder || !MatchesProject(remote) || remote.Modal || remote.Saving)
            {
                SetStatus("현재 작업 공간을 먼저 확인하세요.");
                return;
            }
            _ = RequestRemote(project, remote, editor);
            return;
        }
        if (!_session.TryAttachWorkspace(project.Folder))
        {
            SetStatus("작업 공간을 열 프로젝트를 다시 확인하세요.");
            return;
        }
        StartExternal(project, editor, preview: editor == null);
    }
}
