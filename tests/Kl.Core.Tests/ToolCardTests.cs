namespace Kl.Core.Tests;

/// <summary>툴 화면의 줄이 보일 것 — 상태 칸의 말 · 짝의 흐린 한 줄 · 길잡이의 점. 화면 없이 본다.</summary>
public sealed class ToolCardTests
{
    [Theory]
    [InlineData(CardStatus.UpToDate, "최신")]
    [InlineData(CardStatus.UpdateAvailable, "업데이트 가능")]
    [InlineData(CardStatus.NotInstalledAvailable, "미설치")]
    [InlineData(CardStatus.NotInstalledUnknown, "확인 필요")]
    [InlineData(CardStatus.NotReleased, "출시 전")]
    [InlineData(CardStatus.NotInstalledNoPackage, "설치본 없음")]
    public void 상태_칸의_말(CardStatus status, string expected)
        => Assert.Equal(expected, Card("ked-fake-tool", "Fake", status, available: new ToolVersion(0, 2, 0)).StateText);

    [Fact]
    public void 짝이_다른_툴은_흐린_한_줄로_모인다()
    {
        ToolCard stager = Card("ked-fake-stager", "Story Tools", CardStatus.UpToDate, warnings: ["짝이 다르다 — …"], parts: ["연출 코어"]);
        ToolCard rigger = Card("ked-fake-rigger", "Character Rig", CardStatus.UpToDate, warnings: ["짝이 다르다 — …"], parts: ["연출 코어"]);
        ToolCard writer = Card("ked-fake-writer", "Story Director", CardStatus.UpToDate);

        Assert.Null(ToolCard.PinSummary([writer]));
        Assert.Equal("연출 코어 버전 차이 · Story Tools ↔ Character Rig", ToolCard.PinSummary([writer, stager, rigger]));
    }

    [Fact]
    public void 길잡이의_점은_깔린_툴이_없으면_할_일_새_판이_있으면_알림()
    {
        ToolCard none = Card("a", "A", CardStatus.NotInstalledAvailable, available: new ToolVersion(0, 1, 0));
        ToolCard latest = Card("b", "B", CardStatus.UpToDate);
        ToolCard update = Card("c", "C", CardStatus.UpdateAvailable, available: new ToolVersion(0, 2, 0));

        Assert.Equal(ToolsAttention.NothingInstalled, ToolCard.Attention([none]));
        Assert.Equal(ToolsAttention.None, ToolCard.Attention([none, latest]));
        Assert.Equal(ToolsAttention.Update, ToolCard.Attention([none, latest, update]));
        Assert.Equal(ToolsAttention.None, ToolCard.Attention([]));
    }

    private static ToolCard Card(
        string tool, string title, CardStatus status, ToolVersion? available = null, IReadOnlyList<string>? warnings = null, IReadOnlyList<string>? parts = null)
    {
        bool installed = status is CardStatus.UpToDate or CardStatus.UpdateAvailable;
        ToolVersion version = new(0, 1, 0);

        return new ToolCard(
            tool, title, null, status, installed ? [version] : [], installed ? version : null, available,
            null, warnings ?? [], null, [], null)
        {
            PinParts = parts ?? [],
        };
    }
}
