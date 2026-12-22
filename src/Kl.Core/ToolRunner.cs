using System.Diagnostics;

namespace Kl.Core;

/// <summary>런처가 연 프로세스 — 아직 도는지 묻는다(「재생」이 방금 켠 플레이어가 켜지는 중인지 안다).</summary>
public interface IStartedProcess
{
    bool HasExited { get; }
    int Id => 0;
    bool ShowWindow() => false;
    nint Handle => 0;
    bool RequestClose() => false;
}

/// <summary>여는 일의 결과 — 열었으면 <paramref name="Process"/>, 못 열었으면 <paramref name="Problem"/>에 까닭.</summary>
public sealed record StartResult(IStartedProcess? Process, string? Problem)
{
    public bool Ok => Problem is null;
}

public enum EditorPresence { None, Window, ProcessOnly, Unknown }

/// <summary>프로세스를 여는 바깥 — 시험은 가짜를 꽂는다.</summary>
public interface IProcessStarter
{
    /// <summary>실행 파일을 인자와 함께 연다. 끝나기를 기다리지 않는다.</summary>
    StartResult Start(string fileName, string workingDirectory, IReadOnlyList<string> arguments);

    EditorPresence InspectEditor(string executable, out int[] ids) { ids = []; return EditorPresence.None; }

    StartResult StartEditor(string file, string directory, IReadOnlyList<string> arguments, string session)
        => Start(file, directory, arguments);

    // 독립 도구 실행에는 프로젝트용 Player의 환경을 전달하지 않는다.
    StartResult StartPlayer(string fileName, string workingDirectory, IReadOnlyList<string> arguments)
        => Start(fileName, workingDirectory, arguments);

    StartResult StartStudioPlayer(string fileName, string workingDirectory, IReadOnlyList<string> arguments, string? ticket)
        => StartPlayer(fileName, workingDirectory, arguments);

    /// <summary>주소를 브라우저로 연다. 열지 못하면 까닭을 돌려준다.</summary>
    string? Open(string url);
}

public sealed class SystemProcessStarter : IProcessStarter
{
    public StartResult Start(string fileName, string workingDirectory, IReadOnlyList<string> arguments)
        => Launch(fileName, workingDirectory, arguments, false);

    public StartResult StartPlayer(string fileName, string workingDirectory, IReadOnlyList<string> arguments)
        => StartStudioPlayer(fileName, workingDirectory, arguments, null);

    public StartResult StartStudioPlayer(string fileName, string workingDirectory, IReadOnlyList<string> arguments, string? ticket)
    {
        // 이전 Windows 빌드는 환경 신호를 모르고 잠금을 잡기 전에 player.txt를 교체한다.
        // 이미 있는 공용 파일의 읽기는 허용하고 시작 구간에만 교체를 막는다.
        if (!OperatingSystem.IsWindows() || arguments is not ["--project", var project, ..])
            return Launch(fileName, workingDirectory, arguments, true, ticket);

        var locations = new ProgramLocations(ProgramLocations.DefaultDirectory());
        string path = locations.FileOf(LauncherSession.PlayerLocationName);
        if (!File.Exists(path) || string.Equals(locations.Read(LauncherSession.PlayerLocationName), fileName,
            StringComparison.OrdinalIgnoreCase)) return Launch(fileName, workingDirectory, arguments, true, ticket);

        FileStream guard;
        try { guard = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new(null, $"공용 Player 설정 파일을 보호할 수 없습니다. {e.Message}");
        }
        var started = Launch(fileName, workingDirectory, arguments, true, ticket);
        if (started.Process is { } process) _ = ReleaseAfterStartup(guard, project, process);
        else guard.Dispose();
        return started;
    }

    private static async Task ReleaseAfterStartup(FileStream guard, string project, IStartedProcess process)
    {
        using (guard)
        {
            for (int i = 0; i < 200 && !process.HasExited && !PlayerLink.IsRunning(project); i++)
                await Task.Delay(100).ConfigureAwait(false);
        }
    }

    // 이름만으로 외부 창의 작품이나 소유권을 판단하지 않는다.
    public EditorPresence InspectEditor(string executable, out int[] ids)
    {
        ids = [];
        try
        {
            var matches = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable));
            try
            {
                if (matches.Length == 0) return EditorPresence.None;
                ids = matches.Select(p => p.Id).Order().ToArray();
                return matches.Any(p => p.MainWindowHandle != 0)
                    ? EditorPresence.Window : EditorPresence.ProcessOnly;
            }
            finally { foreach (var process in matches) process.Dispose(); }
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return EditorPresence.Unknown;
        }
    }

    public StartResult StartEditor(string file, string directory, IReadOnlyList<string> arguments, string session)
        => Launch(file, directory, arguments, false, editor: session);

    private static StartResult Launch(string fileName, string workingDirectory, IReadOnlyList<string> arguments, bool player, string? ticket = null, string? editor = null)
    {
        ProcessStartInfo info = new(fileName) { WorkingDirectory = workingDirectory, UseShellExecute = false };
        if (editor != null) info.Environment[Ked.Workspace.WorkspaceWire.Variable] = editor;
        else info.Environment.Remove(Ked.Workspace.WorkspaceWire.Variable);
        if (ticket != null) info.Environment["KED_STUDIO_READING"] = ticket;
        else info.Environment.Remove("KED_STUDIO_READING");
        if (player) info.Environment[GameStart.SkipRegistration] = "1";

        // 인자는 하나씩 넘긴다 — 빈칸이 든 경로를 따옴표로 싸는 일은 운영체제에 맞게 해 준다.
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        try
        {
            return Process.Start(info) is { } process
                ? new StartResult(new Started(process), null)
                : new StartResult(null, "프로세스가 시작되지 않았다");
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return new StartResult(null, exception.Message);
        }
    }

    public string? Open(string url)
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return null;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return exception.Message;
        }
    }

    private sealed class Started(Process process) : IStartedProcess
    {
        public int Id => process.Id;
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(nint window);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsIconic(nint window);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(nint window, int command);

        public nint Handle
        {
            get
            {
                if (!OperatingSystem.IsWindows() || HasExited) return 0;
                try { process.Refresh(); return process.MainWindowHandle; }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return 0; }
            }
        }

        public bool RequestClose()
        {
            try { return Handle != 0 && process.CloseMainWindow(); }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
        }

        public bool ShowWindow()
        {
            if (!OperatingSystem.IsWindows()) return false;
            try
            {
                process.Refresh();
                nint window = process.MainWindowHandle;
                if (window == 0 || process.HasExited) return false;
                if (IsIconic(window)) ShowWindowAsync(window, 9); // SW_RESTORE
                return SetForegroundWindow(window);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }

        public bool HasExited
        {
            get
            {
                try
                {
                    return process.HasExited;
                }
                catch (InvalidOperationException)
                {
                    return true;
                }
            }
        }
    }
}

public sealed record RunResult(bool Ok, string? Reason = null);

/// <summary>
/// 깔린 판을 연다(docs/SPEC.md §6) — 작업 폴더는 그 판의 폴더. 카드의 「실행」은 인자 없이, 프로젝트의 단추는 열 것의 경로 하나를 넘긴다(§8.4).
/// 끝나기를 기다리지 않는다.
/// </summary>
public sealed class ToolRunner(IProcessStarter starter)
{
    /// <summary>그 판의 여는 파일 — 이 PC용 꾸러미가 아니거나 파일이 사라졌으면 <paramref name="problem"/>에 까닭.</summary>
    public static string? Executable(InstalledVersion installed, out string? problem)
    {
        if (!installed.Manifest.Packages.TryGetValue(ToolInstaller.Platform, out ReleasePackage? package))
        {
            problem = "이 PC용 꾸러미가 아니다";
            return null;
        }

        string path = Path.Combine(installed.Directory, package.Run);

        if (!File.Exists(path))
        {
            problem = $"이 판이 망가졌다 — {package.Run}이 없다. 판을 지우고 다시 받는다";
            return null;
        }

        problem = null;
        return path;
    }

    public RunResult Run(InstalledVersion installed, params string[] arguments)
    {
        if (Executable(installed, out string? broken) is not { } executable)
        {
            return new RunResult(false, broken);
        }

        return starter.Start(executable, installed.Directory, arguments) is { Problem: { } problem }
            ? new RunResult(false, $"열지 못했다 — {problem}")
            : new RunResult(true);
    }
}
