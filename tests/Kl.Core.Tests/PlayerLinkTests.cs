namespace Kl.Core.Tests;

/// <summary>
/// 「재생」의 차례 — 잠금을 보고, 켜져 있으면 요청 파일을 쓰고, 꺼져 있으면 켠다. 진짜 플레이어를 쓰지 않는다:
/// 프로젝트는 지어낸 폴더, 프로세스는 가짜, 켜져 있음은 시험이 잠금 파일을 쥐어 만든다.
/// </summary>
public sealed class PlayerLinkTests
{
    private static readonly string Player = Path.Combine(Path.GetTempPath(), "kl-fake-player", "KedPlayer.exe");

    /// <summary>플레이어가 하듯 잠금 파일을 쥔다 — 놓을 때까지 켜져 있는 것이다.</summary>
    private static FileStream HoldLock(string project)
    {
        Directory.CreateDirectory(Path.Combine(project, ".ked"));
        return new(Path.Combine(project, PlayerLink.LockFileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    [Fact]
    public void 꺼져_있으면_그_프로젝트와_이야기로_켠다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root);
        FakeStarter starter = new();

        PlayResult result = new PlayerLink(starter).PreviewStart(project, Player, null);

        Assert.Equal(PlayOutcome.Started, result.Outcome);
        Assert.True(result.Ok);
        Assert.Contains("미리보기", result.Message);
        Assert.Equal((Player, Path.GetDirectoryName(Player)!), Assert.Single(starter.Started));
        Assert.Equal(new[] { "--project", project, "--ked-launch", "previewStart" }, Assert.Single(starter.Arguments).ToArray());
        Assert.False(File.Exists(Path.Combine(project, PlayerLink.RequestFileName)));
    }

    [Fact]
    public void 다른_프로세스의_잠금에는_요청을_보내지_않는다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root);
        FakeStarter starter = new();
        PlayerLink link = new(starter);
        string request = Path.Combine(project, PlayerLink.RequestFileName);
        Directory.CreateDirectory(Path.Combine(project, ".ked"));
        File.WriteAllText(request, """{ "line": "line:old" }""");

        PlayResult result;

        using (HoldLock(project))
        {
            Assert.True(PlayerLink.IsRunning(project));
            result = link.PreviewStart(project, null, null);
        }

        Assert.Equal(PlayOutcome.Failed, result.Outcome);
        Assert.Empty(starter.Started);
        Assert.Equal("""{ "line": "line:old" }""", File.ReadAllText(request));
        Assert.Empty(Directory.GetFiles(project, "*.tmp"));
        Assert.False(PlayerLink.IsRunning(project));
    }

    [Fact]
    public void 잠금_파일이_남아_있기만_하면_꺼져_있는_것이다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root);

        Assert.False(PlayerLink.IsRunning(project));
        Assert.False(File.Exists(Path.Combine(project, PlayerLink.LockFileName)));

        HoldLock(project).Dispose();

        Assert.False(PlayerLink.IsRunning(project));
    }

    [Fact]
    public void 방금_켠_플레이어가_아직_잠금을_쥐지_않았으면_또_켜지_않는다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root);
        string other = FakeProject.Make(temp.Root, "다른-작품");
        FakeStarter starter = new();
        PlayerLink link = new(starter);

        Assert.Equal(PlayOutcome.Started, link.PreviewStart(project, Player, null).Outcome);
        PlayResult again = link.PreviewStart(project, Player, null);

        Assert.Equal(PlayOutcome.Starting, again.Outcome);
        Assert.False(again.Ok);
        Assert.Single(starter.Started);

        // 다른 프로젝트는 따로 켠다. 켠 것이 죽었으면 다시 켠다.
        Assert.Equal(PlayOutcome.Started, link.PreviewStart(other, Player, null).Outcome);
        starter.ExitsAtOnce = true;
        Assert.Equal(PlayOutcome.Started, link.PreviewStart(other, Player, null).Outcome);
        Assert.Equal(3, starter.Started.Count);
    }

    [Fact]
    public void 플레이어가_없거나_켜지_못하면_까닭을_말한다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root);
        FakeStarter starter = new();
        PlayerLink link = new(starter);

        PlayResult none = link.PreviewStart(project, null, null);

        starter.Problem = "가짜가 거절했다";
        PlayResult failed = link.PreviewStart(project, Player, null);

        Assert.Equal(PlayOutcome.NoPlayer, none.Outcome);
        Assert.Contains("도구 관리에서 Player를 설치하세요.", none.Message);
        Assert.Equal(PlayOutcome.Failed, failed.Outcome);
        Assert.Contains("가짜가 거절했다", failed.Message);
        Assert.Empty(starter.Started);
    }
}
