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
        return new(button.Role,button.Tool,button.Title,installed?.Version.ToString(),button.Path,
            path == null ? null : WB.Binary.Capture(path),button.Problem ?? problem,
            button.Role == ToolsFile.StagerRole && File.Exists(cli) ? WB.Binary.Capture(cli) : null);
    }

    public WB.Start DescribeWorkbench(string root,string settings)
    {
        if (Workbench() is not { } bench || bench.Project.Folder != root)
            throw new InvalidDataException("작업할 작품을 다시 확인하세요.");
        RequireStableProject(root);
        var target = TargetOf(bench.Project,true);
        var status = target.Status;
        var package = status.Package;
        var story = bench.Current?.Name;
        string? problem = status.Problem;
        if (status.Template == null && package == null) problem ??= "게임 구성에서 검증된 Player를 작품에 연결하세요.";
        if (package != null && story != package.Manifest.Story) problem = "템플릿에 고정한 이야기를 선택하세요.";
        if (problem == null && package != null && story != null)
        {
            try
            {
                var data = new DistributionStory(root,story);
                data.Inspect(false);
                TemplateContent.Extra(root,package,data);
            }
            catch (Exception e) when (CastingError(e)) { problem = e.Message; }
        }
        var features = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (flag,name) in new[] { (PlayerFeature.Story,"story"), (PlayerFeature.Stand,"stand"),
            (PlayerFeature.PreviewLine,"previewLine"), (PlayerFeature.Seek,"seek"), (PlayerFeature.Line,"line") })
            if (status.Support(flag) == FeatureSupport.Supported) features.Add(name);
        if (package?.Manifest.Features.Contains("replaceText") == true) features.Add("replaceText");
        if (package?.Dialogue != null) features.Add("dialogue");
        if (status.Template is { Id: PlayerTemplate.BuiltIn, Version: "0.6.0" or "0.7.0" }) features.Add("reading");
        var label = package != null ? bench.Project.Name + " · " + CatalogTemplate.Describe(package).Name :
            status.Template?.Id == PlayerTemplate.BuiltIn ? "정통 비주얼 노벨" : status.Template?.Id ?? "템플릿 미선택";
        var selection = ContentUnit.Resolve(root,SelectionFile);
        var result = new WB.Start(1,WB.Start.NewId(),WB.Start.Now+90,root,bench.Project.Name,story,settings,
            FollowPlayer,label,status.Label,problem,target.Executable == null ? null : WB.Binary.Capture(target.Executable),
            features.ToArray(),target.Binding == null ? null : JsonSerializer.Serialize(target.Binding,PlayerTemplate.Json),
            File.Exists(selection) ? WB.Binary.Capture(selection).Hash : null,bench.Tools.Select(ResolveEditor).ToArray());
        result.Validate();
        return result;
    }

    public void WorkbenchUsed(string root,string? intent)
    {
        if (Remote?.Root != root) return;
        if (intent?.StartsWith("story:",StringComparison.Ordinal) == true &&
            Project()?.Project?.Stories.Any(s => s.Name == intent[6..]) == true) _state.SetPlayed(root,intent[6..]);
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
