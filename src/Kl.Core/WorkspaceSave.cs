using Ked.Workspace;
using System.Diagnostics;
using System.Text.Json;

namespace Kl.Core;

public sealed partial class LauncherSession
{
    public event Action<string>? SaveStatus;
    public Func<string, Task<bool>>? ConfirmBackup { get; set; }
    public bool Saving { get; private set; }
    private CancellationTokenSource? _writerStop;

    public void StopWorkspaceSave()
    {
        _writerStop?.Cancel();
        _stagerStop?.Cancel();
    }

    private void ListenForSave(string key, EditorWindow editor, StorySync sync)
    {
        _writerStop?.Cancel();
        var stop = _writerStop = new();
        var context = SynchronizationContext.Current;
        var port = new WorkspaceWire(key + "-save","save",editor.Path);
        long revision = 0;
        _ = port.Serve(["save","preview"], call =>
        {
            var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            async void Run(object? _)
            {
                if (stop.IsCancellationRequested || Saving || call.Value is not { Length: > 0 } ||
                    call.Revision <= revision || editor.Story == null || Environment.TickCount64 >= call.Deadline ||
                    OwnedEditor(ToolsFile.WriterRole) != editor.Process)
                { result.SetResult("rejected"); return; }
                revision = call.Revision;
                Saving = true;
                try { result.SetResult(await SaveDialogue(editor,sync,call)); }
                catch (Exception)
                {
                    SaveStatus?.Invoke("저장 결과를 확인하세요. 원본을 확인하기 전에는 다시 저장하지 마세요.");
                    result.TrySetResult("unknown");
                }
                finally { Saving = false; }
            }
            if (context == null) Run(null); else context.Post(Run,null);
            return result.Task;
        },stop.Token);
    }

    private async Task<string> SaveDialogue(EditorWindow editor, StorySync sync, WorkspaceCall call)
    {
        var bench = Workbench();
        if (bench?.Current?.Name != editor.Story || bench?.Project.Folder != editor.Folder) return "rejected";
        var tool = bench.Tools.Single(t => t.Role == ToolsFile.StagerRole).Tool;
        var installed = ToolCard.Pick(_installed.List(tool),_state.Picked(tool));
        if (installed == null || ToolRunner.Executable(installed,out _) is not { } exe) return "tools";
        string cli = Path.Combine(installed.Directory,OperatingSystem.IsWindows() ? "st.exe" : "st");
        ContentUnit.RejectLink(cli);
        if (!File.Exists(cli)) return "tools";
        var stager = OwnedEditor(ToolsFile.StagerRole);
        var stage = stager == null ? null : _editors[ToolsFile.StagerRole].Wire;
        if (stage == null && _starter.InspectEditor(exe, out _) != EditorPresence.None) return "busy";
        bool saved = false;
        string line = call.Value!;
        string story = editor.Story!;
        try
        {
            if (stage != null && (await stage.Send(stage.Create("pause",call.Request)))?.Result != "completed")
                return "busy";
            SaveStatus?.Invoke("대사 내보내기 · 사본에서 합성 중");
            Task<SyncResult> Attempt(string? confirmation) => Task.Run(() =>
            {
                void Export(string copy)
                {
                    var dir = Directory.GetParent(copy)!.Name;
                    var wire = editor.Wire;
                    var request = wire.Create("export",dir[".ked-cast-".Length..],call.Revision,9500);
                    if (wire.Send(request).GetAwaiter().GetResult()?.Result != "completed")
                        throw new InvalidDataException("내보내기 실패");
                }
                StageCheck Compose(string copy)
                {
                    var check = ComposeWorkspace(cli,copy,story);
                    if (Environment.TickCount64 >= call.Deadline - 4000 || editor.Process.HasExited || stager?.HasExited == true)
                        throw new InvalidDataException("편집기 연결을 다시 확인하세요.");
                    return check;
                }
                return sync.Save(line,call.Request,confirmation,Export,Compose);
            });
            var result = await Attempt(null);
            if (result.Confirmation is { } code && ConfirmBackup is { } confirm &&
                await confirm(result.Message) && Environment.TickCount64 < call.Deadline - 12000 &&
                OwnedEditor(ToolsFile.WriterRole) == editor.Process)
                result = await Attempt(code);
            saved = result.Saved;
            SaveStatus?.Invoke(result.Message.Split('\n')[0]);
            if (!saved) return "conflict";
            if (call.Command == "save") return result.Message.Contains("재검토") ? "review" : "saved";
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or
            InvalidOperationException or JsonException or System.ComponentModel.Win32Exception)
        {
            bool conflict = sync.Changed;
            SaveStatus?.Invoke(conflict ? "외부 변경 · 원본과 입력을 비교하세요." :
                "저장 보류 · 내보내기, 연출 박자와 합성 결과를 확인하세요.");
            return conflict ? "conflict" : "failed";
        }
        finally
        {
            if (stage != null)
            {
                var answer = await stage.Send(stage.Create(saved ? "refresh" : "resume",call.Request));
                if (answer?.Result != "completed") SaveStatus?.Invoke("연출 도구의 연결과 저장 결과를 다시 확인하세요.");
            }
        }

        var clock = Stopwatch.StartNew();
        if (OwnedEditor(ToolsFile.WriterRole) != editor.Process || OwnedGame(editor.Folder) == null ||
            !PreviewLine(editor.Folder,story,line).Ok)
        {
            SaveStatus?.Invoke("저장·합성 완료 · 미리보기 요청 실패 · 게임 연결을 확인하세요.");
            return "previewFailed";
        }
        SaveStatus?.Invoke("저장·합성 완료 · 게임 응답 대기");
        var expected = CurrentReading()?.Request;
        while (clock.ElapsedMilliseconds < 6500 && Environment.TickCount64 < call.Deadline - 500)
        {
            await Task.Delay(175);
            var report = CurrentReading();
            if (report?.Request != expected) break;
            if (report is { Preview: true } && report.Line == line && report.Story == story && Verified(report))
            {
                SaveStatus?.Invoke($"게임 표시 확인 · {line} · {clock.ElapsedMilliseconds} ms");
                return "shown";
            }
        }
        SaveStatus?.Invoke("저장·합성 완료 · 게임 표시 미확인");
        return "sent";
    }

    internal static StageCheck ComposeWorkspace(string cli,string copy,string story)
    {
        string staging = Path.Combine(copy,"stories",story,"staging");
        // 명시적 외부 짝을 따르지 않는다. 표준 경로만 사본 안에서 자동 탐색한다.
        if (File.Exists(Path.Combine(staging,"compose.json"))) throw new InvalidDataException();
        StageCheck Run(bool dry)
        {
            var info = new ProcessStartInfo(cli)
            {
                CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = copy,
                RedirectStandardOutput = true, RedirectStandardError = true,
                ArgumentList = { "compose", staging, "--json", "--utf8" }
            };
            if (dry) info.ArgumentList.Add("--dry-run");
            using var child = Process.Start(info) ?? throw new IOException();
            var output = child.StandardOutput.ReadToEndAsync();
            var errors = child.StandardError.ReadToEndAsync();
            if (!child.WaitForExit(11500))
            {
                child.Kill(true);
                child.WaitForExit();
                throw new IOException();
            }
            _ = errors.GetAwaiter().GetResult();

            using var json = JsonDocument.Parse(output.GetAwaiter().GetResult());
            var root = json.RootElement;
            return InspectComposition(root,dry,child.ExitCode);
        }
        var plan = Run(true);
        return plan.Conflicts.Length > 0 ? plan : Run(false);
    }

    internal static StageCheck InspectComposition(JsonElement root,bool dry,int exitCode)
    {
        if (root.GetProperty("dryRun").GetBoolean() != dry || root.GetProperty("errors").GetArrayLength() != 0)
            throw new InvalidDataException();
        var notes = root.GetProperty("notes").EnumerateArray().ToArray();
        if (notes.Any(n => n.GetProperty("beatsMoved").GetBoolean())) throw new InvalidDataException();
        var held = root.GetProperty("files").EnumerateArray()
            .Where(f => f.GetProperty("change").GetString() == "held")
            .Select(f => f.GetProperty("name").GetString()!).ToArray();
        if (held.Length > 0 && dry && exitCode == 1)
        {
            foreach (var file in held)
            {
                ContentUnit.CheckPath(file);
                if (file.Contains('/') || !file.EndsWith(".yarn",StringComparison.Ordinal)) throw new InvalidDataException();
            }
            return new(held,string.Join("\n",held),[]);
        }
        if (held.Length > 0 || exitCode != 0) throw new InvalidDataException();
        return new([],null,notes.Where(n => n.GetProperty("kind").GetString() == "review")
            .Select(n => n.GetProperty("line").GetString()!).ToArray());
    }
}
