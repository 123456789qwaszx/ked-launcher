using System.IO.Pipes;
using System.Text.Json;
using WB = Ked.Workbench;

namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyWorkbenchMayRecoverPendingStaging(bool olderWords)
    {
        var root = Create(Install(classic)).Folder;
        var settings = Path.Combine(temp.Root, "settings.json");
        var game = Directory.EnumerateFiles(Path.Combine(root, "game/script"), "*.yarn").First();
        var folder = Directory.CreateDirectory(Path.Combine(root, "story/staging")).FullName;
        var stage = Path.Combine(folder, Path.GetFileName(game));
        var delivery = Directory.CreateDirectory(Path.Combine(root, "story/exported")).FullName;
        File.WriteAllText(Path.Combine(delivery, ".delivered.json"), "{}");
        File.Copy(game, stage, true);
        File.WriteAllText(Path.Combine(folder, ".composed.json"), "{}");
        if (olderWords) File.AppendAllText(stage, "\n// 검토 중");
        var receipt = Path.Combine(root, "story/.ked-sync.json");
        File.WriteAllText(receipt, "");
        StorySync.RenameCopy(root);
        var basis = new Dictionary<string,string> { ["story/staging/" + Path.GetFileName(stage)] = CastingBatch.Fingerprint(stage)! };
        if (olderWords) File.WriteAllBytes(Path.Combine(root, "story/.ked-stage-basis.json"), JsonSerializer.SerializeToUtf8Bytes(basis));
        StorySync.CheckCurrent(root);
        File.AppendAllText(stage, "\n// 연출 수정");
        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root));
        Assert.False(session.StartGame(root).Ok);
        Assert.NotNull(session.DescribeWorkbench(root, settings).Player);
        File.AppendAllText(game, "\n// 외부 출력 변경");
        Assert.Null(session.DescribeWorkbench(root, settings).Player);
    }

    [Theory]
    [InlineData("PreviewStart", false)]
    [InlineData("Install", true)]
    [InlineData("GetState", false)]
    public async Task WorkbenchV2WireRoundTrip(string action, bool launcher)
    {
        var project = Create(Install(classic));
        var spec = session.DescribeWorkbench(project.Folder, Path.Combine(temp.Root, "settings.json"));
        bool discover = action == "GetState";
        var command = new WB.Command(2, discover ? null : spec.Id, discover ? null : project.ProjectId,
            WB.Start.NewId(), action, new(launcher ? "writer" : null, Environment.TickCount64 + 2000));
        var status = new WB.Status(spec.Id, spec.ProjectId, spec.ProjectHash, spec.Root, true, "Closed", false, false, false);
        using var stream = new MemoryStream();
        await WB.Wire.Write(stream, command, default);
        Assert.Equal(stream.Length - 4, System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(stream.ToArray()));
        using var packet = JsonDocument.Parse(stream.ToArray().AsMemory(4));
        Assert.Equal(["version","session","projectId","request","action","payload"],
            packet.RootElement.EnumerateObject().Select(p => p.Name));
        stream.Position = 0;
        var call = await WB.Wire.Read<WB.Command>(stream, default);
        Assert.Equal(command, call);
        var response = new WB.Response(2, call.Session, call.ProjectId, call.Request, true, status, null);
        stream.SetLength(0);
        await WB.Wire.Write(stream, response, default);
        stream.Position = 0;
        Assert.Equal(response, await WB.Wire.Read<WB.Response>(stream, default));
    }

    [Theory]
    [InlineData("classic", "previewStart")]
    [InlineData("cycle", "schedule")]
    public void WorkbenchV2SessionIsBoundToProjectAndConsumedOnce(string family, string feature)
    {
        var project = Create(Install(family == "classic" ? classic : cycle));
        var start = session.DescribeWorkbench(project.Folder, Path.Combine(temp.Root, "설정 파일.json"));
        Assert.True(start.OpenHome);
        Assert.Equal(project.ProjectId, start.ProjectId);
        Assert.Equal(2, start.Version);
        Assert.Contains(feature, start.Features);
        Assert.Equal(WB.Binary.Capture(start.Player!.Path), start.Player);
        Assert.All(start.Tools, tool =>
        {
            Assert.Null(tool.Program);
            Assert.NotNull(tool.Problem);
        });
        var file = Path.Combine(temp.Root, "session.json");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(start, WB.Wire.Json);
        using var json = JsonDocument.Parse(bytes);
        Assert.False(json.RootElement.TryGetProperty("story", out _));
        Assert.False(json.RootElement.TryGetProperty("binding", out _));
        Assert.False(json.RootElement.GetProperty("tools")[0].TryGetProperty("target", out _));
        File.WriteAllBytes(file, bytes);
        string ticket = CastingFile.Hash(bytes);
        Assert.Throws<InvalidDataException>(() => WB.Start.Read(file, new string('0', 64)));
        Assert.Equal(start.Id, WB.Start.Read(file, ticket).Id);
        Assert.ThrowsAny<IOException>(() => WB.Start.Read(file, ticket));
        Assert.Throws<InvalidDataException>(() => (start with { Expires = WB.Start.Now }).Validate());
        Assert.Throws<InvalidDataException>(() => (start with { ProjectId = WB.Start.NewId() }).Validate());
        File.AppendAllText(Path.Combine(project.Folder, KedProject.FileName), " ");
        Assert.Throws<InvalidDataException>(start.Validate);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkbenchV2PipesBindRequestToSessionAndProject(bool launcher)
    {
        string id = WB.Start.NewId(), project = WB.Start.NewId();
        string pipe = WB.Wire.Pipe(temp.Root, launcher);
        Assert.StartsWith(launcher ? "ked-launcher-wb2-" : "ked-workbench-v2-", pipe);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var status = new WB.Status(id, project, new string('a', 64), temp.Root, true, "Closed", false, false, false);
        var server = WB.Control.Listen(pipe, cmd => Task.FromResult(cmd.Session == id && cmd.ProjectId == project
            ? status : status with { Result = "blocked" }), stop.Token);
        try
        {
            var call = new WB.Command(2, id, project, WB.Start.NewId(), launcher ? "Follow" : "PreviewStart", new());
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await client.ConnectAsync(stop.Token);
            await WB.Wire.Write(client, call with { Payload = new(null, Environment.TickCount64 + 3000) }, stop.Token);
            var reply = await WB.Wire.Read<WB.Response>(client, stop.Token);
            Assert.Equal(call.Request, reply.Request);
            Assert.True(reply.Ok);
            Assert.Null(await WB.Control.Send(pipe, call)); // 이미 처리된 요청 ID
            Assert.Equal(status, await WB.Control.Send(pipe, call with { Request = WB.Start.NewId() }));
            Assert.Null(await WB.Control.Send(pipe, call with { Request = WB.Start.NewId(), ProjectId = WB.Start.NewId() }));
            Assert.Null(await WB.Control.Send(pipe, call with { Request = WB.Start.NewId(), Session = WB.Start.NewId() }));
        }
        finally
        {
            await stop.CancelAsync();
            await server;
        }
    }

    [Theory]
    [InlineData("studioHome")]
    [InlineData("previewStart")]
    [InlineData("previewLine")]
    [InlineData("stand")]
    [InlineData("seek")]
    public void TemplateLaunchV2UsesOnlyIntentArguments(string intent)
    {
        var project = Create(Install(classic));
        var root = project.Folder;
        var result = intent switch
        {
            "studioHome" => session.StartGame(root),
            "previewStart" => session.Play(),
            "stand" => session.ShowStand(root, new("actor", "a", "02", "pier", "other")),
            _ => session.PreviewLine(root, "open", intent == "seek" ? 600000 : null)
        };
        Assert.True(result.Ok, result.Message);
        string[] extra = intent switch
        {
            "previewLine" => ["--preview-line", "line:open"],
            "seek" => ["--preview-line", "line:open", "--at-us", "600000"],
            "stand" => ["--stand", "actor:a:02", "--background", "pier", "--beside", "other"],
            _ => []
        };
        Assert.Equal(["--project", root, "--ked-launch", intent, .. extra], Assert.Single(starter.Arguments));
        Assert.True(Directory.Exists(Path.Combine(root, ".ked")));
        Assert.False(File.Exists(Path.Combine(root, "player-request.json")));
        session.ObservePlayer(false);
    }
}
