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
    private string? _pendingId;
    private readonly List<WB.Command> _startupReports = [];
    private Process? _remoteProcess;
    private WB.Status? Remote => _session?.Remote;
    private string Pipe => WB.Wire.Pipe(WorkbenchSettings);
    private Task<WB.Status?> SendRemote(string action,string? value = null,int timeout = 2500) =>
        WB.Control.Send(Pipe,new(Remote?.Session ?? _pendingId ?? "",action,value),timeout);

    private async void GameRemote(string? returnTo)
    {
        var reply = await SendRemote("Game",returnTo,10000);
        SetStatus(reply?.Result ?? "게임 연결을 확인하세요.");
    }

    private async void PlayRemote(string story)
    {
        var result = await SendRemote("PlayStory",story,10000);
        SetStatus(result?.Result ?? "게임 연결을 확인하세요.");
    }

    private async void OpenRemoteEditor(string role,string? file)
    {
        if (Remote?.Visible == false) await SendRemote("Activate");
        var answer = await WB.Control.Send(Pipe,new(Remote?.Session ?? "","Editor",role,
            file == null ? null : new(role,"","",null,file,null,null)));
        if (answer?.Result != "ok") SetStatus("편집할 이야기를 다시 확인하세요.");
    }

    private void TrackWorkbench()
    {
        if (!_launcher || _session == null || !File.Exists(WorkbenchExe)) return;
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
        WB.Status Reply(string result = "ok",WB.Tool? tool = null) =>
            new(cmd.Session,"",IsVisible,"Closed",false,false,false,result,Resolved:tool);
        if (cmd.Action == "Hello") return Reply(cmd.Session == _pendingId ? "ok" : "rejected");
        if (_pendingId == cmd.Session && Remote == null && cmd.Action is "Used" or "Dialogue")
        {
            if (_startupReports.Count < 64) _startupReports.Add(cmd);
            return Reply();
        }
        if (Remote is not { } state || state.Session != cmd.Session) return Reply("rejected");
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
                        bench.Tools.FirstOrDefault(t => t.Role == cmd.Value) is not { } button) return Reply("rejected");
                    BringLauncherForward();
                    if (!await EditorInstall.Ensure(this,_session,bench,button,SetStatus,
                        () => IsVisible && Remote?.Session == cmd.Session && cmd.Deadline > Environment.TickCount64))
                        return Reply("cancelled");
                    RefreshEditors();
                    return Reply(tool:_session.ResolveEditor(button));
                default: return Reply("unsupported");
            }
            return Reply();
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidDataException or InvalidOperationException
            or UnauthorizedAccessException or ArgumentException or KeyNotFoundException) { return Reply("failed"); }
    }

    private void UpdateRemote(WB.Status? next)
    {
        var old = Remote;
        if (_session == null) return;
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
            if (next != null && next.Pid > 0 && _session!.RecentProjects.Contains(next.Root))
            {
                if (_remoteProcess == null) _remoteProcess = Process.GetProcessById(next.Pid);
                UpdateRemote(next);
            }
            else if (_remoteProcess?.HasExited == true)
            {
                _remoteProcess.Dispose();
                _remoteProcess = null;
                UpdateRemote(null);
            }
        }
        catch (ArgumentException) { UpdateRemote(null); }
        finally { _polling = false; }
    }

    private async void StartExternal(ProjectView project,string? editor = null,string? manuscript = null)
    {
        if (_startingRemote || _session == null) return;
        _startingRemote = true;
        string? path = null;
        try
        {
            WorkbenchPackage.Check(WorkbenchExe);
            Go(Screen.Projects);
            _beforeWorkspace = WindowState;
            var spec = _session.DescribeWorkbench(project.Folder,WorkbenchSettings) with { OpenHome = editor == null };
            _pendingId = spec.Id;
            if (Directory.EnumerateDirectories(spec.Root,".ked-cast-*").Any(d => File.Exists(Path.Combine(d,"pending.json"))))
                throw new InvalidDataException("이전 저장이 중단되었습니다. 작품의 .ked-cast 폴더와 원본을 확인하세요.");
            var data = JsonSerializer.SerializeToUtf8Bytes(spec,WB.Wire.Json);
            path = Path.Combine(Path.GetTempPath(),"ked-workbench-"+spec.Id+".json");
            using (var file = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) file.Write(data);
            var info = new ProcessStartInfo(WorkbenchExe)
            {
                WorkingDirectory = Path.GetDirectoryName(WorkbenchExe)!, UseShellExecute = false,
                ArgumentList = { "--session",path }
            };
            info.Environment[WB.Start.Ticket] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
            var child = _remoteProcess = Process.Start(info) ?? throw new IOException("작업 공간을 시작하지 못했습니다.");
            SetStatus("작업 공간을 열고 있습니다…");
            for (int i=0;i<60 && !child.HasExited;i++)
            {
                var ready = await SendRemote("GetState",timeout:400);
                if (ready?.Session == spec.Id && ready.Pid == child.Id && ready.Visible)
                {
                    UpdateRemote(ready);
                    foreach (var report in _startupReports)
                        await FromWorkbench(report with { Deadline = Environment.TickCount64 + 1000 });
                    if (editor != null) { SetStatus(""); OpenRemoteEditor(editor,manuscript); return; }
                    if (ready.Game is "Starting" or "Running") WindowState = WindowState.Minimized;
                    SetStatus(ready.Game is "Starting" or "Running" ? "" : "작업 공간을 열었습니다. 게임 실행 상태는 도구 모음에서 확인하세요.");
                    return;
                }
                await Task.Delay(100);
            }
            if (!child.HasExited)
                UpdateRemote(new(spec.Id,spec.Root,true,"Unknown",false,false,true,Pid:child.Id));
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
            SetStatus(e.Message);
        }
        finally
        {
            _startingRemote = false;
            _pendingId = null;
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
            if (current.Root == row.Folder)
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
