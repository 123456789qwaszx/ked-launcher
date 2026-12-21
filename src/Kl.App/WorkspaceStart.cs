using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Kl.App;

internal static class WorkspaceStart
{
    internal static string Local => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Ked", "workspace", Id);
    private static readonly string Id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        Path.GetFullPath(AppContext.BaseDirectory) + Environment.UserName)))[..20];
    internal static string ModeFile => Path.Combine(Local, "startup");
    internal static string Mode(string[] args)
    {
        if (args.Contains("--classic")) return "classic";
        if (args.Contains("--manage")) return "manage";
        if (args.Contains("--workspace")) return "game";
        return ReadMode(ModeFile);
    }

    internal static string ReadMode(string file)
    {
        try { if (File.Exists(file) && File.ReadAllText(file) is var mode && mode is "game" or "manage") return mode; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return "classic";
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
                    else { window.WindowState = WindowState.Normal; window.Activate(); }
                });
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or UnauthorizedAccessException) { }
        finally { Dispatcher.UIThread.Post(() => window.Closed -= End); }
    }
}
