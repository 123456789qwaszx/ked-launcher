using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

internal static class WorkspaceStart
{
    internal static string Local => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Ked", "workspace", Id);
    private static readonly string Id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        Path.GetFullPath(AppContext.BaseDirectory) + Environment.UserName)))[..20];

    // 기본 실행과 --manage는 프로젝트 목록에서 기다린다. --workspace만 직접 실행한다.
    internal static Window CreateWindow(string[] args, LauncherSession? session, string? problem)
    {
        if (session == null || args.Contains("--classic"))
            return new MainWindow(session, problem, refreshOnOpen: true);

        if (args.Contains("--workspace") && !args.Contains("--manage"))
        {
            if (session.Startup() is { Action: StartAction.OpenProject, Project: { } project } &&
                File.Exists(Path.Combine(AppContext.BaseDirectory,"workbench","KedWorkbench.exe")))
            {
                var launcher = new MainWindow(session,problem,refreshOnOpen:true,launcher:true);
                launcher.Opened += (_,_) => launcher.OpenProjectFolder(project.Folder);
                return launcher;
            }
            return new CompanionWindow(session, refreshManager: true);
        }
        return new MainWindow(session, problem, refreshOnOpen: true, launcher: true);
    }

    private static string Pipe => "ked-window-" + Id;
    internal static Mutex Claim(out bool first) => new(false, Pipe + "-owner", out first);

    internal static void Return()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", Pipe, PipeDirection.In, PipeOptions.CurrentUserOnly);
            client.Connect(4000);
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { }
    }

    internal static async Task Listen(Window window)
    {
        using var stop = new CancellationTokenSource();
        void End(object? sender, EventArgs e) => stop.Cancel();
        window.Closed += End;
        try
        {
            using var server = new NamedPipeServerStream(Pipe, PipeDirection.Out, 1,
                PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
            while (!stop.IsCancellationRequested)
            {
                await server.WaitForConnectionAsync(stop.Token).ConfigureAwait(false);
                server.Disconnect();
                Dispatcher.UIThread.Post(() =>
                {
                    if (!window.IsVisible) return;
                    if (window is CompanionWindow bar) bar.ReturnToGame();
                    else if (window is MainWindow launcher) launcher.BringLauncherForward();
                });
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or UnauthorizedAccessException) { }
        finally { Dispatcher.UIThread.Post(() => window.Closed -= End); }
    }
}
