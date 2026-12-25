using System.Text.Json;
using WB = Ked.Workbench;

namespace Kl.Core;

public sealed partial class LauncherSession
{
    public WB.Status? Remote { get; private set; }
    public void ReportWorkbench(WB.Status? status)
    {
        Remote = status;
        WorkspaceFolder = status is { Visible: true } ? status.Root : null;
    }

    public WB.Tool ResolveEditor(WorkbenchTool button)
    {
        var installed = ToolCard.Pick(_installed.List(button.Tool),_state.Picked(button.Tool));
        string? problem = null;
        var path = installed == null ? null : ToolRunner.Executable(installed,out problem);
        var cli = installed == null ? null : Path.Combine(installed.Directory,OperatingSystem.IsWindows() ? "st.exe" : "st");
        if (path == null) problem ??= $"{button.Title} 설치가 필요합니다.";
        var tool = new WB.Tool(button.Role, button.Tool, button.Title, installed?.Version.ToString() ?? "0.0.0",
            path == null ? null : WB.Binary.Capture(path), problem,
            path != null && button.Role == ToolsFile.StagerRole && File.Exists(cli) ? WB.Binary.Capture(cli) : null);
        tool.Validate();
        return tool;
    }

    public WB.Start DescribeWorkbench(string root,string settings)
    {
        if (Workbench() is not { } bench || bench.Project.Folder != root)
            throw new InvalidDataException("작업할 작품을 다시 확인하세요.");
        RequireStableProject(root);
        var target = TargetOf(bench.Project,true);
        var status = target.Status;
        var package = status.Package;
        string? problem = status.Problem;
        if (package == null || target.Executable == null) problem ??= "작품에 고정된 템플릿을 복구하세요.";
        if (problem == null)
        {
            try
            {
                StorySync.CheckCurrent(root, KedProject.StoryFolderName);
                var data = new DistributionStory(root, KedProject.StoryFolderName);
                data.InspectIndexed();
                TemplateContent.Extra(root, package!, data);
            }
            catch (Exception e) when (CastingError(e)) { problem = e.Message; }
        }
        var player = problem == null ? WB.Binary.Capture(target.Executable!) : null;
        string hash = WB.Binary.Capture(ContentUnit.Resolve(root, KedProject.FileName)).Hash;
        if (target.Revision != hash) throw new InvalidDataException("작품 정보가 바뀌었습니다. 다시 여세요.");
        var result = new WB.Start(2, WB.Start.NewId(), WB.Start.Now + 90, root, bench.Project.ProjectId, hash,
            settings, FollowPlayer, player != null, player, player == null ? [] : package!.Manifest.Features,
            problem, bench.Tools.Select(ResolveEditor).ToArray());
        result.Validate();
        return result;
    }

    public void WorkbenchUsed(string root,string? intent)
    {
        if (Remote?.Root != root) return;
        _state.RecordUse(root,Now);
    }

    public void WorkbenchDialogue(string root,string json)
    {
        if (Remote?.Root != root || ReadEditableProject(root).Project is not { } project ||
            SelectedPlayer(project).Binding is not { } binding) return;
        using var data = JsonDocument.Parse(json);
        var id = data.RootElement.GetProperty("id").GetString();
        if (Guid.TryParseExact(id,"N",out _) && data.RootElement.GetProperty("result").Deserialize<DialogueResult>() is { } reply &&
            reply.Valid()) ReportDialogue(root,binding,id!,reply);
    }

    // 도구 모음에 연결된 작품은 세션에서만 유지한다. 최근 목록을 읽을 때는 연결하지 않는다.
    public string? WorkspaceFolder { get; private set; }

    public bool TryAttachWorkspace(string folder)
    {
        if (Remote != null || WorkspaceFolder != null || Project()?.Project?.Folder != folder) return false;
        WorkspaceFolder = folder;
        return true;
    }

    public void DetachWorkspace() => WorkspaceFolder = null;
    public bool WorkspaceInUse(string folder) => Remote?.Root == folder || GameRunning(folder);
    public bool ActiveEditors => Remote?.Editors == true;
    public bool Saving => Remote?.Saving == true;

    internal bool Verified(PlayerReading? reading) => reading is { Line.Length: > 0, Revision: > 0 } &&
        reading == CurrentReading(true);

    public bool FollowPlayer
    {
        get => _state.FollowPlayer;
        set => _state.SetFollowPlayer(value);
    }
}
