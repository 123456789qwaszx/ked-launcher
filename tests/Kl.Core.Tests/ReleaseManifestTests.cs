namespace Kl.Core.Tests;

public sealed class ReleaseManifestTests
{
    private static readonly ToolVersion V010 = new(0, 1, 0);

    [Fact]
    public void 바른_것을_읽는다()
    {
        string hash = new('a', 64);
        ManifestRead read = ReleaseManifest.Parse(Fake.Manifest(Fake.Tool, "0.1.0", sha256: hash), Fake.Tool, V010);

        Assert.Equal(ManifestProblem.None, read.Problem);
        ReleaseManifest manifest = read.Manifest!;
        Assert.Equal("Fake Tool", manifest.Name);
        Assert.Equal("지어낸 툴", manifest.Summary);
        Assert.Equal(V010, manifest.Version);

        ReleasePackage package = manifest.Packages[ToolInstaller.Platform];
        Assert.Equal($"{Fake.Tool}-v0.1.0.zip", package.Asset);
        Assert.Equal(Fake.Run, package.Run);
        Assert.Equal(hash, package.Sha256);

        ReleasePin pin = Assert.Single(manifest.Pins);
        Assert.Equal(new ReleasePin("ked-presentation-runtime", "presentation-core", "aaaaaaa1"), pin);
        Assert.Equal(new[] { "fake/1" }, manifest.Reads.ToArray());
        Assert.Equal(new[] { "fake-out/1" }, manifest.Writes.ToArray());
    }

    [Fact]
    public void 짝과_형식은_없어도_된다()
    {
        string json = $$"""
            { "format": "ked-release/1", "tool": "{{Fake.Tool}}", "name": "N", "version": "0.1.0",
              "packages": { "win-x64": { "asset": "a.zip", "run": "bin/Run.exe" } } }
            """;

        ReleaseManifest manifest = ReleaseManifest.Parse(json, Fake.Tool, V010).Manifest!;

        Assert.Empty(manifest.Pins);
        Assert.Empty(manifest.Reads);
        Assert.Null(manifest.Summary);
        Assert.Equal("bin/Run.exe", manifest.Packages["win-x64"].Run);
    }

    [Fact]
    public void 모르는_칸은_무시한다()
    {
        string json = Fake.Manifest(Fake.Tool, "0.1.0").Replace("\"summary\"", "\"later\": { \"x\": 1 }, \"summary\"");

        Assert.Equal(ManifestProblem.None, ReleaseManifest.Parse(json, Fake.Tool, V010).Problem);
    }

    [Fact]
    public void 더_새_형식은_거절이_아니라_런처가_낡은_것이다()
    {
        ManifestRead read = ReleaseManifest.Parse(Fake.Manifest(Fake.Tool, "0.1.0", format: "ked-release/2"), Fake.Tool, V010);

        Assert.Equal(ManifestProblem.NewerFormat, read.Problem);
        Assert.Null(read.Manifest);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void 꼴이_아닌_것은_거절한다(string json)
    {
        Assert.Equal(ManifestProblem.Invalid, ReleaseManifest.Parse(json, Fake.Tool, V010).Problem);
    }

    [Fact]
    public void 자리가_말하는_툴과_판이_아니면_거절한다()
    {
        string json = Fake.Manifest(Fake.Tool, "0.1.0");

        Assert.Equal(ManifestProblem.Invalid, ReleaseManifest.Parse(json, "other-tool", V010).Problem);
        Assert.Equal(ManifestProblem.Invalid, ReleaseManifest.Parse(json, Fake.Tool, new ToolVersion(0, 2, 0)).Problem);
        Assert.Equal(ManifestProblem.Invalid, ReleaseManifest.Parse(Fake.Manifest(Fake.Tool, "0.1.0", format: "something/1"), Fake.Tool, V010).Problem);
    }

    [Theory]
    [InlineData("../evil.exe")]
    [InlineData("bin/../../evil.exe")]
    [InlineData("/abs/evil.exe")]
    [InlineData("C:/evil.exe")]
    [InlineData("\\\\server\\share\\evil.exe")]
    [InlineData("")]
    public void 푼_폴더_밖을_가리키는_여는_파일은_거절한다(string run)
    {
        string json = Fake.Manifest(Fake.Tool, "0.1.0", run: run.Replace("\\", "\\\\"));

        ManifestRead read = ReleaseManifest.Parse(json, Fake.Tool, V010);

        Assert.Equal(ManifestProblem.Invalid, read.Problem);
        Assert.Contains("run", read.Reason);
    }

    [Fact]
    public void 틀린_지문과_짝은_거절한다()
    {
        Assert.Equal(ManifestProblem.Invalid, ReleaseManifest.Parse(Fake.Manifest(Fake.Tool, "0.1.0", sha256: "abc"), Fake.Tool, V010).Problem);
        Assert.Equal(ManifestProblem.Invalid, ReleaseManifest.Parse(Fake.Manifest(Fake.Tool, "0.1.0", commit: "abc"), Fake.Tool, V010).Problem);
        Assert.Equal(ManifestProblem.Invalid, ReleaseManifest.Parse(Fake.Manifest(Fake.Tool, "0.1.0", commit: "zzzzzzzz"), Fake.Tool, V010).Problem);
    }

    [Fact]
    public void zip의_이름은_파일_이름이어야_한다()
    {
        string json = Fake.Manifest(Fake.Tool, "0.1.0").Replace($"{Fake.Tool}-v0.1.0.zip", "../other.zip");

        Assert.Equal(ManifestProblem.Invalid, ReleaseManifest.Parse(json, Fake.Tool, V010).Problem);
    }
}
