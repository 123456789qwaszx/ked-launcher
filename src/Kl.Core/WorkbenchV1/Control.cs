using System.IO.Pipes;
using System.Text.Json;

namespace Ked.Workbench;

public static class Control
{
    public static async Task<Status?> Send(string pipe, Command command, int timeout = 3000)
    {
        using var limit = new CancellationTokenSource(timeout);
        try
        {
            await using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await client.ConnectAsync(limit.Token).ConfigureAwait(false);
            var call = command with { Request = Start.NewId(), Deadline = Environment.TickCount64 + timeout };
            await Wire.Write(client, call, limit.Token).ConfigureAwait(false);
            var reply = await Wire.Read<Status>(client, limit.Token).ConfigureAwait(false);
            return reply.Session == call.Session || call.Action == "GetState" ? reply : null;
        }
        catch (Exception e) when (Recoverable(e)) { return null; }
    }

    static bool Recoverable(Exception e) => e is IOException or JsonException or OperationCanceledException
        or TimeoutException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException;

    public static async Task Listen(string pipe, Func<Command,Task<Status>> handle, CancellationToken stop)
    {
        var seen = new Dictionary<string,long>();
        while (!stop.IsCancellationRequested)
        {
            var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try { await server.WaitForConnectionAsync(stop).ConfigureAwait(false); }
            catch (OperationCanceledException) { server.Dispose(); return; }
            catch (IOException) { server.Dispose(); continue; }
            _ = Answer(server);
        }

        async Task Answer(NamedPipeServerStream client)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            using (client)
            try
            {
                limit.CancelAfter(3000);
                var cmd = await Wire.Read<Command>(client, limit.Token).ConfigureAwait(false);
                long now = Environment.TickCount64;
                if (cmd.Version != 1 || !Guid.TryParseExact(cmd.Request,"N",out _) ||
                    cmd.Deadline <= now || cmd.Deadline > now + 300000) return;
                lock (seen)
                {
                    foreach (var id in seen.Where(p => p.Value <= now).Select(p => p.Key).ToArray()) seen.Remove(id);
                    if (!seen.TryAdd(cmd.Request!,cmd.Deadline)) return;
                }
                limit.CancelAfter(TimeSpan.FromMilliseconds(cmd.Deadline - now));
                var reply = await handle(cmd).WaitAsync(limit.Token).ConfigureAwait(false);
                await Wire.Write(client, reply, limit.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (Recoverable(e)) { }
        }
    }
}
