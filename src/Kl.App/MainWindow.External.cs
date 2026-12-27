using Avalonia;
using System.Diagnostics;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using WB = Ked.Workbench;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal string WorkbenchExe { get; set; } = Path.Combine(AppContext.BaseDirectory,"workbench","KedWorkbench.exe");
    internal string WorkbenchSettings { get; set; } = WorkspaceStart.Local;
    private readonly CancellationTokenSource _remoteStop = new();
    private readonly HashSet<Key> _remoteKeys = [];
    private bool _startingRemote, _polling;
    private WB.Start? _pendingWorkbench;
    private readonly List<WB.Command> _startupReports = [];
    private Process? _remoteProcess;
    private WB.Status? Remote => _session?.Remote;
    private string Pipe => WB.Wire.Pipe(WorkbenchSettings);
    internal Func<string, WB.Command, int, Task<WB.Status?>> SendWorkbench { get; init; } = WB.Control.Send;

    private Task<WB.Status?> SendRemote(string action,string? value = null,int timeout = 2500) =>
        SendWorkbench(Pipe,new(2,Remote?.Session ?? _pendingWorkbench?.Id, Remote?.ProjectId ?? _pendingWorkbench?.ProjectId, WB.Start.NewId(), action, new(value)),timeout);

    private bool _requestingWorkspace;

    private async Task RequestRemote(ProjectView project, WB.Status state, string? editor, bool gameHome = false)
    {
        if (_requestingWorkspace) return;
        bool Current() => IsVisible && Remote?.Session == state.Session && Remote.Root == project.Folder &&
            _session?.Project()?.Project?.Manifest == project.Manifest &&
            _screen == Screen.Projects && _selectedRow?.Tool == project.Folder;
        _requestingWorkspace = true;
        try
        {
            if (!state.Visible)
            {
                var active = await SendRemote("Activate");
                if (!Current()) return;
                if (active is not { Result: "ok", Visible: true } || active.Session != state.Session ||
                    active.Root != project.Folder || !MatchesProject(active))
                {
                    SetStatus("작업 공간을 다시 열 수 없습니다.");
                    return;
                }
                UpdateRemote(active);
            }
            if (!Current()) return;
            if (Remote is not { Saving: false, Modal: false })
            {
                SetStatus("작업 공간에서 진행 중인 작업을 확인하세요.");
                return;
            }
            var result = editor == null
                ? await SendRemote(gameHome ? "Game" : "PreviewStart", timeout: 10000)
                : await SendRemote("Editor", editor);
            if (!Current()) return;
            SetStatus(result?.Result switch
            {
                "ok" => "",
                "blocked" => "작업 공간에서 진행 중인 작업을 확인하세요.",
                null => "작업 공간이 응답하지 않습니다.",
                var message => message
            });
        }
        finally { _requestingWorkspace = false; }
    }

    private void TrackWorkbench()
    {
        if (_session == null || !File.Exists(WorkbenchExe)) return;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
        _ = WB.Control.Listen(WB.Wire.Pipe(WorkbenchSettings,true), async cmd =>
            await Dispatcher.UIThread.InvokeAsync(() => FromWorkbench(cmd)),_remoteStop.Token);
        timer.Tick += async (_,_) => await PollWorkbench();
        timer.Start();
        Closed += (_,_) => { timer.Stop(); _remoteStop.Cancel(); _remoteProcess?.Dispose(); };
        Activated += (_,_) => { if (Remote != null) _ = SendRemote("Active","True"); };
        Deactivated += (_,_) => { _remoteKeys.Clear(); if (Remote != null) _ = SendRemote("Active","False"); };
        AddHandler(KeyDownEvent, (_,e) =>
        {
            if (Remote is not { Visible:true, Modal:false, Keys: { } keys } || e.Handled || !IsEnabled ||
                e.Key is < Key.D1 or > Key.D9 || OwnedWindows.Any(w => w.IsVisible) ||
                e.Source is Visual v && (v is TextBox or ComboBox || v.FindAncestorOfType<TextBox>() != null ||
                    v.FindAncestorOfType<ComboBox>() != null)) return;
            int code = (e.Key - Key.D0) * (e.KeyModifiers switch
            {
                KeyModifiers.Control => -1,
                KeyModifiers.Control | KeyModifiers.Shift => 1,
                _ => 0
            });
            if (code == 0 || !keys.Contains(code)) return;
            e.Handled = true;
            if (_remoteKeys.Add(e.Key)) _ = SendRemote("Key",code.ToString());
        },RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_,e) => _remoteKeys.Remove(e.Key),RoutingStrategies.Tunnel,true);
        _ = PollWorkbench(true);
    }

    private async Task<WB.Status> FromWorkbench(WB.Command cmd)
    {
        if (_session == null || cmd.Deadline <= Environment.TickCount64) throw new InvalidDataException();
        var hash = Remote?.ProjectHash ?? _pendingWorkbench?.ProjectHash ?? "";
        var root = Remote?.Root ?? _pendingWorkbench?.Root ?? "";
        WB.Status Reply(string result = "ok",WB.Tool? tool = null) =>
            new(cmd.Session!,cmd.ProjectId!,hash,root,IsVisible,"Closed",false,false,false,result,Resolved:tool);
        if (cmd.Session != (Remote?.Session ?? _pendingWorkbench?.Id) || cmd.ProjectId != (Remote?.ProjectId ?? _pendingWorkbench?.ProjectId))
            return Reply("blocked");
        if (_pendingWorkbench?.Id == cmd.Session && Remote == null && cmd.Action is "Used" or "Dialogue")
        {
            if (_startupReports.Count < 64) _startupReports.Add(cmd);
            return Reply();
        }
        if (Remote is not { } state || !MatchesProject(state)) return Reply("blocked");
        try
        {
            switch(cmd.Action)
            {
                case "Show": BringLauncherForward(); break;
                case "Tools":
                    BringLauncherForward();
                    if (!OwnedWindows.Any(w => w.IsVisible)) Navigate(Screen.Tools);
                    break;
                case "Follow": _session.FollowPlayer = cmd.Value == "True"; break;
                case "Used": _session.WorkbenchUsed(state.Root,cmd.Value); break;
                case "Dialogue": _session.WorkbenchDialogue(state.Root,cmd.Value!); break;
                case "Install":
                    if (_session.Workbench() is not { } bench || bench.Project.Folder != state.Root ||
                        bench.Tools.FirstOrDefault(t => t.Role == cmd.Value) is not { } button) return Reply("blocked");
                    BringLauncherForward();
                    if (!await EditorInstall.Ensure(this,_session,bench,button,SetStatus,
                        () => IsVisible && Remote?.Session == cmd.Session && cmd.Deadline > Environment.TickCount64))
                        return Reply("cancelled");
                    if (Remote?.Session != cmd.Session || !MatchesProject(state)) return Reply("blocked");
                    RefreshEditors();
                    return Reply(tool:_session.ResolveEditor(button));
                default: return Reply("unsupported");
            }
            return Reply();
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidDataException or InvalidOperationException
            or UnauthorizedAccessException or ArgumentException or KeyNotFoundException) { return Reply("blocked"); }
    }

    private static bool MatchesProject(WB.Status state)
    {
        try
        {
            var file = Path.Combine(state.Root, KedProject.FileName);
            WB.Start.CheckPath(file);
            return WB.Binary.Capture(file).Hash == state.ProjectHash &&
                KedProject.Read(state.Root).Project?.ProjectId == state.ProjectId;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { return false; }
    }

    private void UpdateRemote(WB.Status? next)
    {
        var old = Remote;
        if (_session == null) return;
        if (next == null) { _remoteProcess?.Dispose(); _remoteProcess = null; }
        _session.ReportWorkbench(next);
        ShowWorkspaceSettings = next?.Visible == true ? () => { _ = SendRemote("Settings"); } : null;
        if (old?.Visible == next?.Visible && old?.Root == next?.Root) return;
        if (IsVisible) Rebuild();
        if (old?.Visible == true && next?.Visible != true && IsVisible) BringLauncherForward();
    }

    internal async Task PollWorkbench(bool discover = false)
    {
        if (_startingRemote || _polling || !discover && Remote == null) return;
        _polling = true;
        var previous = Remote;
        try
        {
            var next = await SendRemote("GetState",timeout:600);
            if (_startingRemote || previous != Remote || !IsVisible) return;
            if (next != null && next.Pid > 0 && _session!.RecentProjects.Contains(next.Root) && MatchesProject(next) &&
                (previous == null || previous.Session == next.Session && previous.Pid == next.Pid && previous.Root == next.Root))
            {
                if (_remoteProcess?.Id != next.Pid)
                {
                    _remoteProcess?.Dispose();
                    _remoteProcess = Process.GetProcessById(next.Pid);
                }
                UpdateRemote(next);
            }
            else if (_remoteProcess?.HasExited == true)
            {
                UpdateRemote(null);
            }
        }
        catch (ArgumentException) { UpdateRemote(null); }
        finally { _polling = false; }
    }

    private async void StartExternal(ProjectView project, string? editor = null, bool preview = false, bool justCreated = false)
    {
        if (_startingRemote || _session == null) return;
        _startingRemote = true;
        string? path = null;
        try
        {
            WorkbenchPackage.Check(WorkbenchExe);
            Go(Screen.Projects);
            _beforeWorkspace = WindowState;
            var spec = _session.DescribeWorkbench(project.Folder,WorkbenchSettings);
            if (preview || editor != null) spec = spec with { OpenHome = false };
            _pendingWorkbench = spec;
            var data = JsonSerializer.SerializeToUtf8Bytes(spec,WB.Wire.Json);
            path = Path.Combine(Path.GetTempPath(),"ked-workbench-"+spec.Id+".json");
            using (var file = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) file.Write(data);
            var info = new ProcessStartInfo(WorkbenchExe)
            {
                WorkingDirectory = Path.GetDirectoryName(WorkbenchExe)!, UseShellExecute = false,
                ArgumentList = { "--session",path }
            };
            info.Environment[WB.Start.Ticket] = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(data));
            var child = _remoteProcess = Process.Start(info) ?? throw new IOException("작업 공간을 시작하지 못했습니다.");
            SetStatus("작업 공간을 열고 있습니다…");
            for (int i=0;i<60 && !child.HasExited;i++)
            {
                var ready = await SendRemote("GetState",timeout:400);
                if (ready?.Session == spec.Id && ready.Pid == child.Id && ready.Visible && ready.Root == spec.Root &&
                    ready.ProjectHash == spec.ProjectHash && ready.ProjectId == spec.ProjectId && MatchesProject(ready))
                {
                    UpdateRemote(ready);
                    foreach (var report in _startupReports.Where(r => r.Deadline > Environment.TickCount64))
                        await FromWorkbench(report);
                    if (preview || editor != null)
                    {
                        SetStatus("");
                        await RequestRemote(project, ready, editor);
                        return;
                    }
                    if (ready.Game is "Starting" or "Running") WindowState = WindowState.Minimized;
                    SetStatus(ready.Game is "Starting" or "Running" ? "" : "작업 공간을 열었습니다. 게임 실행 상태는 도구 모음에서 확인하세요.");
                    return;
                }
                await Task.Delay(100);
            }
            if (!child.HasExited)
                UpdateRemote(new(spec.Id,spec.ProjectId,spec.ProjectHash,spec.Root,true,"Unknown",false,false,true,Pid:child.Id));
            throw new IOException("작업 공간의 시작을 확인하지 못했습니다. 다른 작업 공간과 설치 상태를 확인하세요.");
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or InvalidDataException or JsonException
            or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            if (Remote == null)
            {
                _session.DetachWorkspace();
                _remoteProcess?.Dispose();
                _remoteProcess = null;
            }
            Rebuild();
            WorkspaceFailure(e.Message, justCreated);
        }
        finally
        {
            _startingRemote = false;
            _pendingWorkbench = null;
            _startupReports.Clear();
            try { if (path != null) File.Delete(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private async Task SwitchRemote(ProjectRow row, WB.Status current)
    {
        _switching = true;
        try
        {
            bool Selected() => IsVisible && _screen == Screen.Projects && _selectedRow?.Tool == row.Folder;
            if (current.Root == row.Folder && MatchesProject(current))
            {
                if (await SendRemote("Activate") is { } active) UpdateRemote(active);
                else SetStatus("작업 공간이 응답하지 않습니다. 열린 창을 확인하세요.");
                return;
            }
            if (current.Editors || current.Saving || current.Modal || current.Game == "Unknown")
            {
                SetStatus("기존 작업을 저장하고 게임과 편집기 창을 닫아 주세요.");
                return;
            }
            if (current.Game is "Running" or "Starting")
            {
                if (!await ConfirmGameSwitch(row) || !Selected() || Remote?.Session != current.Session) return;
                if ((await SendRemote("CloseGame"))?.Result != "ok")
                { SetStatus("게임 창에서 종료한 뒤 다시 열어 주세요."); return; }
            }
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 5000 && Selected() && Remote?.Session == current.Session)
            {
                if (_remoteProcess?.HasExited == true) { UpdateRemote(null); break; }
                if (Remote.Game == "Closed" && Remote.Visible && (await SendRemote("Close"))?.Result != "ok") break;
                await Task.Delay(100);
            }
            if (Remote != null) { SetStatus("게임과 편집기를 종료한 뒤 다시 열어 주세요."); return; }
            if (Selected()) OpenProjectFolder(row.Folder);
        }
        finally { _switching = false; }
    }
}
