namespace Kl.Core.Tests;

public sealed class ToolVersionTests
{
    [Theory]
    [InlineData("0.1.0", 0, 1, 0)]
    [InlineData("12.34.56", 12, 34, 56)]
    public void 판_번호를_읽는다(string text, int major, int minor, int patch)
    {
        Assert.True(ToolVersion.TryParse(text, out ToolVersion version));
        Assert.Equal(new ToolVersion(major, minor, patch), version);
        Assert.Equal(text, version.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("1.2.x")]
    [InlineData("01.2.3")]
    [InlineData("1.2.3-rc1")]
    [InlineData(" 1.2.3")]
    [InlineData("+1.2.3")]
    [InlineData("v1.2.3")]
    public void 판_번호가_아닌_것은_읽지_않는다(string text)
    {
        Assert.False(ToolVersion.TryParse(text, out _));
    }

    [Fact]
    public void 태그는_v로_시작한다()
    {
        Assert.True(ToolVersion.TryParseTag("v0.7.0", out ToolVersion version));
        Assert.Equal(new ToolVersion(0, 7, 0), version);
        Assert.False(ToolVersion.TryParseTag("0.7.0", out _));
        Assert.False(ToolVersion.TryParseTag("release-1", out _));
    }

    [Fact]
    public void 차례는_글자가_아니라_수로_견준다()
    {
        Assert.True(new ToolVersion(0, 9, 0) < new ToolVersion(0, 10, 0));
        Assert.True(new ToolVersion(1, 0, 0) > new ToolVersion(0, 99, 99));
        Assert.True(new ToolVersion(0, 1, 2) > new ToolVersion(0, 1, 1));
        Assert.True(new ToolVersion(0, 1, 1) >= new ToolVersion(0, 1, 1));
    }
}
