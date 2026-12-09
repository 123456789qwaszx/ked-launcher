namespace Kl.Core.Tests;

public sealed class PinCheckTests
{
    private static ReleaseManifest Tool(string tool, string name, string? commit, string part = "presentation-core")
        => ReleaseManifest.Parse(Fake.Manifest(tool, "0.1.0", name, commit, part), tool, new ToolVersion(0, 1, 0)).Manifest!;

    [Fact]
    public void 같은_커밋이면_어긋나지_않는다()
    {
        var result = PinCheck.Run(new Dictionary<string, ReleaseManifest>
        {
            ["a"] = Tool("a", "A", "1234567a"),
            ["b"] = Tool("b", "B", "1234567a"),
        });

        Assert.Empty(result);
    }

    [Fact]
    public void 같은_부품에_다른_커밋이면_양쪽_모두에_알린다()
    {
        var result = PinCheck.Run(new Dictionary<string, ReleaseManifest>
        {
            ["a"] = Tool("a", "A", "1111111a"),
            ["b"] = Tool("b", "B", "2222222b"),
            ["c"] = Tool("c", "C", "1111111a"),
        });

        PinMismatch a = Assert.Single(result["a"]);
        Assert.Equal("1111111a", a.Commit);
        Assert.Equal(new PinOther("B", "2222222b"), Assert.Single(a.Others));

        PinMismatch b = Assert.Single(result["b"]);
        Assert.Equal(new[] { "A", "C" }, b.Others.Select(o => o.Name).Order().ToArray());

        Assert.Equal(new PinOther("B", "2222222b"), Assert.Single(Assert.Single(result["c"]).Others));
    }

    [Fact]
    public void 부품이_다르면_견주지_않는다()
    {
        var result = PinCheck.Run(new Dictionary<string, ReleaseManifest>
        {
            ["director"] = Tool("director", "D", "5cc9a285", "progression-core"),
            ["rig"] = Tool("rig", "R", "7847bf63"),
        });

        Assert.Empty(result);
    }

    [Fact]
    public void 짝이_없는_툴은_견주지_않는다()
    {
        var result = PinCheck.Run(new Dictionary<string, ReleaseManifest>
        {
            ["a"] = Tool("a", "A", null),
            ["b"] = Tool("b", "B", "2222222b"),
        });

        Assert.Empty(result);
    }

    [Fact]
    public void 줄여_적은_커밋은_앞머리로_견준다()
    {
        Assert.True(PinCheck.SameCommit("7847bf63", "7847bf63aa00112233445566778899aabbccddee"));
        Assert.True(PinCheck.SameCommit("7847BF63", "7847bf6"));
        Assert.False(PinCheck.SameCommit("7847bf63", "7847bf64"));
    }

    [Fact]
    public void 부품과_저장소의_이름을_사람의_말로()
    {
        Assert.Equal("연출 코어", PinCheck.PartLabel("presentation-core"));
        Assert.Equal("진행 코어", PinCheck.PartLabel("progression-core"));
        Assert.Equal("something-else", PinCheck.PartLabel("something-else"));
        Assert.Equal("런타임", PinCheck.RepoLabel("ked-presentation-runtime"));
    }
}
