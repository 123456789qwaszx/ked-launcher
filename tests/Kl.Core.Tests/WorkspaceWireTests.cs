using Ked.Workspace;

namespace Kl.Core.Tests;

public sealed class WorkspaceWireTests
{
    [Fact]
    public async Task ValidatesBindingRejectsReplayAndReconnects()
    {
        var session = WorkspaceWire.NewId();
        var wire = new WorkspaceWire(session, "writer", ".");
        Assert.False(wire.Matches("another"));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        int calls = 0;
        var server = wire.Serve(["hello", "focus"], call =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult("completed");
        }, stop.Token);
        try
        {
            var call = wire.Create("hello");
            var first = await wire.Send(call);
            Assert.Equal("completed", first?.Result);
            Assert.Equal("duplicate", (await wire.Send(call))?.Result);
            Assert.Equal("unsupported", (await wire.Send(wire.Create("shell")))?.Result);
            Assert.Null(await wire.Send(wire.Create("focus") with { Session = "wrong" }));
            Assert.Null(await wire.Send(wire.Create("focus") with { Target = "other" }));
            Assert.Null(await wire.Send(wire.Create("focus") with { Role = "other" }));
            Assert.Null(await wire.Send(wire.Create("focus", timeout: -1)));
            Assert.Equal(first!.Instance, (await wire.Send(wire.Create("focus")))?.Instance);
            Assert.Equal(2, calls);
        }
        finally { stop.Cancel(); await server; }
    }
}
