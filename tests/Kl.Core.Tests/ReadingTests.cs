using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    private static DisplayReport Display(string folder, string ticket)
    {
        var parts = ticket.Split(':');
        return new(2, parts[1], KedProject.Read(folder).Project!.ProjectId, parts[2], 1, "line:rain_1", "play", true, 0, null, 1234);
    }

    [Fact]
    public void 다른_작품과_지난_세션과_이전_요청은_현재_응답을_바꾸지_않는다()
    {
        using Bench bench = new();
        var root = FakeProject.Make(bench.Work);
        var request = new ReadingRequest(Guid.NewGuid().ToString("N"), null, null,
            KedProject.Read(root).Project!.Manifest.Binding, "studioHome", true);
        using var channel = new ReadingChannel(root, request);
        channel.Attach(bench.Starter.Start("test", root, []).Process!);
        var current = Display(root, channel.Ticket) with { Revision = 4 };
        channel.Receive(current);
        Assert.Equal(current, channel.Read().Report);
        foreach (var stale in new[]
        {
            current with { ProjectId = "other", Revision = 9 },
            current with { Session = "old", Revision = 9 },
            current with { Request = "late", Revision = 9 },
            current with { Mode = "previewLine", Revision = 9 },
            current with { Pid = 42, Revision = 9 },
            current with { Revision = 3, Line = "line:old" },
            current with { Line = "line:other" },
            current with { Edit = 1, Result = "applied" },
        })
        {
            channel.Receive(stale);
            Assert.Equal(current, channel.Read().Report);
        }
        var next = request with { Id = Guid.NewGuid().ToString("N"), Line = current.Line, Intent = "previewLine" };
        channel.Begin(next);
        channel.Receive(current);
        channel.Receive(current with { Request = next.Id });
        channel.Receive(current with { Request = next.Id, Mode = "previewLine", Line = "line:wrong" });
        Assert.Null(channel.Read().Report);
        var preview = current with { Request = next.Id, Mode = "previewLine" };
        channel.Receive(preview);
        Assert.Equal(preview, channel.Read().Report);
    }

    [Fact]
    public void 문구_전송과_표시_확인은_별개이며_재진입한_줄에_적용하지_않는다()
    {
        using Bench bench = new();
        var root = FakeProject.Make(bench.Work);
        var request = new ReadingRequest(Guid.NewGuid().ToString("N"), null, null,
            KedProject.Read(root).Project!.Manifest.Binding, "studioHome", true);
        using var channel = new ReadingChannel(root, request);
        channel.Attach(bench.Starter.Start("test", root, []).Process!);
        var current = Display(root, channel.Ticket);
        channel.Receive(current);
        Assert.True(channel.Queue(request.Id, 1, 0, "새 말"));
        Assert.False(channel.Queue(request.Id, 1, 0, "다른 말"));
        var applied = current with { Edit = 1, Result = "applied" };
        channel.Receive(applied);
        Assert.True(channel.Read().Pending);
        Assert.Contains("text", JsonSerializer.Serialize(channel.Receive(current)));
        Assert.DoesNotContain("text", JsonSerializer.Serialize(channel.Receive(current)));
        channel.Receive(applied);
        Assert.False(channel.Read().Pending);
        channel.Receive(current);
        Assert.Equal(applied, channel.Read().Report);
        var repeated = current with { Revision = 2 };
        channel.Receive(repeated);
        Assert.False(channel.Queue(request.Id, 1, 1, "옛 말"));
        channel.Receive(applied);
        Assert.Equal(repeated, channel.Read().Report);
    }

    [Theory]
    [InlineData(true, "0.6.0")]
    [InlineData(false, "0.6.0")]
    [InlineData(true, "0.7.0")]
    [InlineData(false, "0.7.0")]
    public async Task 실제_연결에서_원본_변경과_프로세스_교체와_잠금_해제를_검사한다(bool title, string version)
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = InstalledGame(bench, session);
        string root = project.Folder;
        await bench.InstallAsync(session, Player, version);
        session.ObservePlayer(true);
        try
        {
            Assert.Equal(Path.Combine(root, "story"), session.Workbench()!.Current!.Folder);
            Assert.True((title ? session.StartGame(root) : session.Play()).Ok);
            if (title)
            {
                Assert.Equal(["--project", root, "--ked-launch", "studioHome"], Assert.Single(bench.Starter.Arguments));
                Assert.True(session.GameRunning(root));
                Assert.Contains("Alt+Tab", session.ShowGame(root));
                Assert.False(session.StartGame(root).Ok);
                Assert.Single(bench.Starter.Started);
                Assert.False(File.Exists(Path.Combine(root, PlayerLink.RequestFileName)));
            }
            string ticket = bench.Starter.StudioTicket!;
            var display = Display(root, ticket) with { Line = "line:open", Mode = title ? "play" : "previewStart" };
            Assert.Null(session.CurrentReading()!.Line);
            using var client = new TcpClient();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var ct = deadline.Token;
            await client.ConnectAsync(IPAddress.Loopback, int.Parse(ticket.Split(':')[0]), ct);
            using var stream = client.GetStream();
            async Task<string> Send(DisplayReport report)
            {
                var data = JsonSerializer.SerializeToUtf8Bytes(report, JsonSerializerOptions.Web);
                var size = new byte[2];
                BinaryPrimitives.WriteUInt16BigEndian(size, (ushort)data.Length);
                await stream.WriteAsync(size, ct);
                await stream.WriteAsync(data, ct);
                await stream.ReadExactlyAsync(size, ct);
                var reply = new byte[BinaryPrimitives.ReadUInt16BigEndian(size)];
                await stream.ReadExactlyAsync(reply, ct);
                return Encoding.UTF8.GetString(reply);
            }
            using (File.Open(Path.Combine(root, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
            {
                Assert.Equal("{}", await Send(display));
                var current = session.CurrentReading()!;
                Assert.Equal("open", current.Line);
                Assert.True(current.CanReplace);
                Assert.True(session.Verified(current));
                Assert.False(session.Verified(current with { Revision = current.Revision + 1 }));
                Assert.False(session.Verified(current with { Line = null }));
                Assert.False(session.Verified(current with { Request = "other" }));
                await Send(display with { Session = "old", Revision = 19 });
                await Send(display with { ProjectId = "other", Revision = 20 });
                Assert.Equal(current, session.CurrentReading());
                Assert.Equal(Path.Combine(root, "story"), session.Workbench()!.Current!.Folder);
                Assert.NotNull(session.TryDisplayText(current, "#line:x"));
                Assert.Null(session.TryDisplayText(current, "한 번만"));
                Assert.False(session.CurrentReading()!.CanReplace);
                using var edit = JsonDocument.Parse(await Send(display));
                Assert.Equal(10, edit.RootElement.EnumerateObject().Count());
                Assert.Equal(project.ProjectId, edit.RootElement.GetProperty("projectId").GetString());
                Assert.Equal(1234, edit.RootElement.GetProperty("pid").GetInt32());
                Assert.Equal(2, edit.RootElement.GetProperty("version").GetInt32());
                Assert.Equal("한 번만", edit.RootElement.GetProperty("text").GetString());
                await Send(display with { Edit = 1, Result = "applied" });
                Assert.Contains("화면에만", session.CurrentReading()!.Message);
                var ack = session.CurrentReading()!;
                string file = Path.Combine(root, "game/script", "open.yarn");
                string original = File.ReadAllText(file);
                File.WriteAllText(file, original.Replace("open", "gone"));
                Assert.NotNull(session.TryDisplayText(ack, "이미 사라진 줄"));
                Assert.Null(session.CurrentReading(true)!.Line);
                File.WriteAllText(file, original);
                Assert.True(session.PreviewLine(root, "open").Ok);
                var raw = File.ReadAllText(Path.Combine(root, PlayerLink.RequestFileName));
                Assert.DoesNotContain("한 번만", raw);
                Assert.DoesNotContain(display.Session, raw);
                using var req = JsonDocument.Parse(raw);
                await Send(display);
                Assert.Null(session.CurrentReading()!.Line);
                await Send(display with { Request = req.RootElement.GetProperty("studioRequest").GetString(), Mode = "previewLine" });
                Assert.True(session.CurrentReading()!.Preview);
                Assert.Equal("open", session.CurrentReading()!.Line);
            }
            Assert.Contains("잠금", session.CurrentReading()!.Message);
            bench.Starter.ExitsAtOnce = true;
            Assert.Contains("종료", session.CurrentReading()!.Message);
            Assert.True(session.Play().Ok);
            Assert.NotEqual(ticket, bench.Starter.StudioTicket);
            Assert.Null(session.CurrentReading()!.Line);
            session.OpenProject(FakeProject.Make(bench.Work, "other"));
            Assert.Null(session.CurrentReading());
        }
        finally { session.ObservePlayer(false); }
    }
}
