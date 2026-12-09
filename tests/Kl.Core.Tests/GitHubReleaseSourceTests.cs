using System.Net;

namespace Kl.Core.Tests;

public sealed class GitHubReleaseSourceTests
{
    /// <summary>GitHub의 답을 본뜬 것 — 런처가 보는 칸만.</summary>
    private const string Listing = """
        [
          { "tag_name": "v0.3.0", "draft": true, "prerelease": false, "html_url": "https://example.test/r/v0.3.0",
            "assets": [ { "name": "release.json", "browser_download_url": "https://example.test/d/v0.3.0/release.json" } ] },
          { "tag_name": "v0.2.0-rc1", "draft": false, "prerelease": true, "html_url": "https://example.test/r/rc",
            "assets": [ { "name": "release.json", "browser_download_url": "https://example.test/d/rc/release.json" } ] },
          { "tag_name": "v0.1.0", "draft": false, "prerelease": false, "html_url": "https://example.test/r/v0.1.0",
            "assets": [ { "name": "release.json", "browser_download_url": "https://example.test/d/v0.1.0/release.json" },
                        { "name": "tool.zip", "browser_download_url": "https://example.test/d/v0.1.0/tool.zip" } ] },
          { "tag_name": "v0.2.0", "draft": false, "prerelease": false, "html_url": "https://example.test/r/v0.2.0",
            "assets": [ { "name": "release.json", "browser_download_url": "https://example.test/d/v0.2.0/release.json" },
                        { "name": "plain.zip", "browser_download_url": "http://example.test/not-https.zip" } ] },
          { "tag_name": "v0.0.9", "draft": false, "prerelease": false, "html_url": "https://example.test/r/v0.0.9",
            "assets": [ { "name": "old.zip", "browser_download_url": "https://example.test/d/v0.0.9/old.zip" } ] },
          { "tag_name": "nightly", "draft": false, "prerelease": false, "html_url": "https://example.test/r/nightly", "assets": [] }
        ]
        """;

    [Fact]
    public void 답에서_볼_것만_높은_판부터_고른다()
    {
        IReadOnlyList<ReleaseEntry> entries = GitHubReleaseSource.ParseReleases(Listing);

        Assert.Equal(new[] { "v0.2.0", "v0.1.0" }, entries.Select(e => e.Tag).ToArray());
        Assert.Equal("https://example.test/r/v0.2.0", entries[0].PageUrl);
        Assert.Equal("https://example.test/d/v0.2.0/release.json", entries[0].ManifestLocation);
        Assert.False(entries[0].Assets.ContainsKey("plain.zip"), "https가 아닌 주소는 받지 않는다.");
        Assert.Equal("https://example.test/d/v0.1.0/tool.zip", entries[1].Assets["tool.zip"]);
    }

    [Fact]
    public async Task 새_목록을_받으면_ETag와_함께_답한다()
    {
        StubHandler handler = new(request =>
        {
            HttpResponseMessage response = new(HttpStatusCode.OK) { Content = new StringContent(Listing) };
            response.Headers.TryAddWithoutValidation("ETag", "\"abc\"");
            return response;
        });

        ListingResult result = await Source(handler).ListAsync("some-tool", null, CancellationToken.None);

        Assert.Equal(ListingStatus.Fresh, result.Status);
        Assert.Equal("\"abc\"", result.ETag);
        Assert.Equal(2, result.Entries.Count);

        HttpRequestMessage sent = Assert.Single(handler.Requests);
        Assert.Equal("https://api.github.com/repos/fake-owner/some-tool/releases?per_page=30", sent.RequestUri!.ToString());
        Assert.Contains("ked-launcher/1.2.3", sent.Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task 바뀌지_않았으면_받아_둔_것을_쓰라고_답한다()
    {
        StubHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.NotModified));

        ListingResult result = await Source(handler).ListAsync("some-tool", "\"abc\"", CancellationToken.None);

        Assert.Equal(ListingStatus.NotModified, result.Status);
        Assert.Equal("\"abc\"", Assert.Single(handler.Requests).Headers.IfNoneMatch.ToString());
    }

    [Fact]
    public async Task 횟수가_막히면_다시_물을_때를_알린다()
    {
        StubHandler handler = new(_ =>
        {
            HttpResponseMessage response = new(HttpStatusCode.Forbidden);
            response.Headers.TryAddWithoutValidation("X-RateLimit-Reset", "1800000000");
            return response;
        });

        ListingResult result = await Source(handler).ListAsync("some-tool", null, CancellationToken.None);

        Assert.Equal(ListingStatus.RateLimited, result.Status);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1800000000), result.RetryAt);
    }

    [Fact]
    public async Task 닿지_못하거나_없으면_던지지_않고_상태로_답한다()
    {
        ListingResult offline = await Source(new StubHandler(_ => throw new HttpRequestException("끊겼다")))
            .ListAsync("some-tool", null, CancellationToken.None);
        ListingResult missing = await Source(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)))
            .ListAsync("some-tool", null, CancellationToken.None);
        ListingResult broken = await Source(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>") }))
            .ListAsync("some-tool", null, CancellationToken.None);

        Assert.Equal(ListingStatus.Offline, offline.Status);
        Assert.Equal(ListingStatus.NotFound, missing.Status);
        Assert.Equal(ListingStatus.Offline, broken.Status);
    }

    [Fact]
    public async Task 받기는_진행을_알리고_파일에_쓴다()
    {
        using TempFolder temp = new();
        byte[] bytes = new byte[200_000];
        Random.Shared.NextBytes(bytes);
        StubHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        List<DownloadProgress> seen = [];
        string path = Path.Combine(temp.Root, "out.bin");

        await Source(handler).DownloadAsync("https://example.test/d/tool.zip", path, new Collect(seen), CancellationToken.None);

        Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
        Assert.Equal(new DownloadProgress(bytes.Length, bytes.Length), seen[^1]);
    }

    [Fact]
    public async Task 받다가_끊기면_까닭과_함께_던진다()
    {
        using TempFolder temp = new();
        StubHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<ReleaseSourceException>(
            () => Source(handler).DownloadAsync("https://example.test/d/tool.zip", Path.Combine(temp.Root, "out.bin"), null, CancellationToken.None));
    }

    private static GitHubReleaseSource Source(HttpMessageHandler handler) => new("fake-owner", new ToolVersion(1, 2, 3), handler);

    private sealed class Collect(List<DownloadProgress> seen) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => seen.Add(value);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }
}
