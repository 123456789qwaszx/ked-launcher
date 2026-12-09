namespace Kl.Core.Tests;

public sealed class ReleaseCatalogTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.FromHours(9));

    [Fact]
    public async Task 가장_높은_읽을_수_있는_판을_고른다()
    {
        using TempFolder temp = new();
        string source = temp.Sub("source");
        Fake.Release(source, Fake.Tool, "0.1.0");
        Fake.Release(source, Fake.Tool, "0.10.0");
        Fake.Release(source, Fake.Tool, "0.9.0");

        ToolReleases releases = await Catalog(temp, source).RefreshAsync(Fake.Tool, CancellationToken.None);

        Assert.Equal(new ToolVersion(0, 10, 0), releases.Latest!.Version);
        Assert.Equal("v0.10.0", releases.Entry!.Tag);
        Assert.NotNull(releases.ManifestJson);
        Assert.Null(releases.Problem);
        Assert.Equal(Now, releases.CheckedAt);
    }

    [Fact]
    public async Task 깨진_판은_건너뛰고_까닭을_남긴다()
    {
        using TempFolder temp = new();
        string source = temp.Sub("source");
        Fake.Release(source, Fake.Tool, "0.1.0");
        Fake.Release(source, Fake.Tool, "0.2.0", manifestJson: "{ broken");
        Fake.Release(source, Fake.Tool, "0.3.0", manifestJson: Fake.Manifest("other-tool", "0.3.0"));

        ToolReleases releases = await Catalog(temp, source).RefreshAsync(Fake.Tool, CancellationToken.None);

        Assert.Equal(new ToolVersion(0, 1, 0), releases.Latest!.Version);
        Assert.Equal(2, releases.Skipped.Count);
        Assert.StartsWith("v0.3.0 — ", releases.Skipped[0]);
        Assert.StartsWith("v0.2.0 — ", releases.Skipped[1]);
        Assert.False(releases.NeedsNewerLauncher);
    }

    [Fact]
    public async Task 더_새_형식의_판은_런처가_낡았다고_알리고_읽을_수_있는_판을_보인다()
    {
        using TempFolder temp = new();
        string source = temp.Sub("source");
        Fake.Release(source, Fake.Tool, "0.1.0");
        Fake.Release(source, Fake.Tool, "0.2.0", manifestJson: Fake.Manifest(Fake.Tool, "0.2.0", format: "ked-release/2"));

        ToolReleases releases = await Catalog(temp, source).RefreshAsync(Fake.Tool, CancellationToken.None);

        Assert.True(releases.NeedsNewerLauncher);
        Assert.Equal(new ToolVersion(0, 1, 0), releases.Latest!.Version);
        Assert.Empty(releases.Skipped);
    }

    [Fact]
    public async Task 낸_판이_없으면_없다고_답한다()
    {
        using TempFolder temp = new();
        string source = temp.Sub("source");
        Directory.CreateDirectory(Path.Combine(source, Fake.Tool));

        ToolReleases releases = await Catalog(temp, source).RefreshAsync(Fake.Tool, CancellationToken.None);

        Assert.Null(releases.Latest);
        Assert.Null(releases.Problem);
    }

    [Fact]
    public async Task 닿지_못하면_받아_둔_것으로_답한다()
    {
        using TempFolder temp = new();
        string source = temp.Sub("source");
        Fake.Release(source, Fake.Tool, "0.1.0");
        await Catalog(temp, source).RefreshAsync(Fake.Tool, CancellationToken.None);

        SwitchSource offline = new(new ListingResult(ListingStatus.Offline, [], Detail: "끊겼다"));
        ToolReleases releases = await new ReleaseCatalog(offline, new LauncherPaths(temp.Sub("launcher")), () => Now.AddHours(1))
            .RefreshAsync(Fake.Tool, CancellationToken.None);

        Assert.Equal(new ToolVersion(0, 1, 0), releases.Latest!.Version);
        Assert.Contains("끊겼다", releases.Problem);
        Assert.Equal(Now, releases.CheckedAt);
    }

    [Fact]
    public async Task 받아_둔_것도_없으면_모른다고_답한다()
    {
        using TempFolder temp = new();
        SwitchSource limited = new(new ListingResult(ListingStatus.RateLimited, [], RetryAt: Now.AddMinutes(30)));

        ToolReleases releases = await new ReleaseCatalog(limited, new LauncherPaths(temp.Sub("launcher")), () => Now)
            .RefreshAsync(Fake.Tool, CancellationToken.None);

        Assert.Null(releases.Latest);
        Assert.Null(releases.CheckedAt);
        Assert.Contains("막았다", releases.Problem);
    }

    [Fact]
    public async Task 바뀌지_않았다는_답에는_받아_둔_것을_쓰고_확인한_때만_고친다()
    {
        using TempFolder temp = new();
        string source = temp.Sub("source");
        Fake.Release(source, Fake.Tool, "0.1.0");
        LauncherPaths paths = new(temp.Sub("launcher"));
        SwitchSource first = new(await new FolderReleaseSource(source).ListAsync(Fake.Tool, null, CancellationToken.None) with { ETag = "\"e1\"" });
        await new ReleaseCatalog(first, paths, () => Now).RefreshAsync(Fake.Tool, CancellationToken.None);

        SwitchSource second = new(new ListingResult(ListingStatus.NotModified, []));
        ToolReleases releases = await new ReleaseCatalog(second, paths, () => Now.AddHours(2)).RefreshAsync(Fake.Tool, CancellationToken.None);

        Assert.Equal("\"e1\"", second.AskedWith);
        Assert.Equal(new ToolVersion(0, 1, 0), releases.Latest!.Version);
        Assert.Equal(Now.AddHours(2), releases.CheckedAt);
        Assert.Null(releases.Problem);
    }

    [Fact]
    public async Task 받아_둔_것만_읽을_때는_묻지_않는다()
    {
        using TempFolder temp = new();
        string source = temp.Sub("source");
        Fake.Release(source, Fake.Tool, "0.1.0");
        await Catalog(temp, source).RefreshAsync(Fake.Tool, CancellationToken.None);

        SwitchSource never = new(new ListingResult(ListingStatus.Offline, []));
        ReleaseCatalog catalog = new(never, new LauncherPaths(temp.Sub("launcher")), () => Now);

        Assert.Equal(new ToolVersion(0, 1, 0), catalog.Cached(Fake.Tool).Latest!.Version);
        Assert.Null(catalog.Cached("never-seen").Latest);
        Assert.Equal(0, never.Asked);
    }

    private static ReleaseCatalog Catalog(TempFolder temp, string source)
        => new(new FolderReleaseSource(source), new LauncherPaths(temp.Sub("launcher")), () => Now);

    /// <summary>목록의 답을 정해 주는 가짜 — 읽기는 파일에서.</summary>
    private sealed class SwitchSource(ListingResult listing) : IReleaseSource
    {
        public int Asked { get; private set; }

        public string? AskedWith { get; private set; }

        public Task<ListingResult> ListAsync(string tool, string? etag, CancellationToken cancellation)
        {
            Asked++;
            AskedWith = etag;
            return Task.FromResult(listing);
        }

        public Task<string> ReadTextAsync(string location, CancellationToken cancellation) => Task.FromResult(File.ReadAllText(location));

        public Task DownloadAsync(string location, string destinationPath, IProgress<DownloadProgress>? progress, CancellationToken cancellation)
            => throw new NotSupportedException();
    }
}
