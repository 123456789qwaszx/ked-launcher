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
            var call = command with { Request = Start.NewId(), Payload = command.Payload with { Deadline = Environment.TickCount64 + timeout } };
            await Wire.Write(client, call, limit.Token).ConfigureAwait(false);
            var reply = await Wire.Read<Response>(client, limit.Token).ConfigureAwait(false);
            return reply.Version == 2 && reply.Request == call.Request && reply.Session == call.Session &&
                reply.ProjectId == call.ProjectId && reply.Ok && reply.Problem == null &&
                (call.Session == null || reply.Result?.Session == call.Session && reply.Result.ProjectId == call.ProjectId)
                ? reply.Result : null;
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
                if (cmd.Version != 2 || !Start.ValidId(cmd.Request) ||
                    (!(cmd.Action == "GetState" && cmd.Session == null && cmd.ProjectId == null) &&
                     (!Start.ValidId(cmd.Session) || !Start.ValidId(cmd.ProjectId))) ||
                    cmd.Deadline <= now || cmd.Deadline > now + 300000) return;
                lock (seen)
                {
                    if (!seen.TryAdd(cmd.Request!,cmd.Deadline)) return;
                }
                limit.CancelAfter(TimeSpan.FromMilliseconds(cmd.Deadline - now));
                var reply = await handle(cmd).WaitAsync(limit.Token).ConfigureAwait(false);
                bool ok = reply.Result is not ("blocked" or "unsupported");
                await Wire.Write(client, new Response(2,cmd.Session,cmd.ProjectId,cmd.Request,ok,reply,
                    ok ? null : reply.Result), limit.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (Recoverable(e)) { }
        }
    }
}
