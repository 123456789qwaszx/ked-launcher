namespace Kl.Core.Tests;

public sealed class ToolInstallerTests
{
    private static readonly ToolVersion V010 = new(0, 1, 0);

    [Fact]
    public async Task 받아서_풀고_release_json을_곁에_쓴다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0", withHash: true);
        List<DownloadProgress> seen = [];

        InstallResult result = await bench.InstallLatest(new Collect(seen));

        Assert.Equal(InstallOutcome.Installed, result.Outcome);
        string directory = bench.Paths.VersionDirectory(Fake.Tool, V010);
        Assert.Equal("fake 0.1.0", File.ReadAllText(Path.Combine(directory, Fake.Run)));
        Assert.True(File.Exists(Path.Combine(directory, "data", "readme.txt")));

        InstalledVersion installed = Assert.Single(new InstalledTools(bench.Paths).List(Fake.Tool));
        Assert.Equal(V010, installed.Version);
        Assert.Equal(directory, installed.Directory);

        Assert.NotEmpty(seen);
        Assert.Equal(seen[^1].Total, seen[^1].Received);
        bench.AssertNoLeftovers();
    }

    [Fact]
    public async Task 같은_판을_다시_받지_않는다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0");
        await bench.InstallLatest();

        InstallResult again = await bench.InstallLatest();

        Assert.Equal(InstallOutcome.AlreadyInstalled, again.Outcome);
    }

    [Fact]
    public async Task 손상된_동일_버전은_설치_성공으로_간주하거나_덮지_않는다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0");
        string folder = Directory.CreateDirectory(bench.Paths.VersionDirectory(Fake.Tool, V010)).FullName;
        string file = Path.Combine(folder, Fake.Run);
        File.WriteAllText(file, "original");
        Assert.Equal(InstallOutcome.Failed, (await bench.InstallLatest()).Outcome);
        Assert.Equal("original", File.ReadAllText(file));
        Directory.Move(folder, folder + "-backup");
        Assert.Equal(InstallOutcome.Installed, (await bench.InstallLatest()).Outcome);
        File.Delete(file);
        Assert.Equal(InstallOutcome.Failed, (await bench.InstallLatest()).Outcome);
    }

    [Fact]
    public async Task 새_판을_받아도_옛_판은_남는다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0");
        await bench.InstallLatest();
        Fake.Release(bench.Source, Fake.Tool, "0.2.0");

        InstallResult result = await bench.InstallLatest();

        Assert.Equal(InstallOutcome.Installed, result.Outcome);
        Assert.Equal(
            new[] { new ToolVersion(0, 2, 0), V010 },
            new InstalledTools(bench.Paths).List(Fake.Tool).Select(i => i.Version).ToArray());
        Assert.Equal("fake 0.1.0", File.ReadAllText(Path.Combine(bench.Paths.VersionDirectory(Fake.Tool, V010), Fake.Run)));
    }

    [Fact]
    public async Task 지문이_다르면_깔지_않는다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0", manifestJson: Fake.Manifest(Fake.Tool, "0.1.0", sha256: new string('0', 64)));

        InstallResult result = await bench.InstallLatest();

        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.Contains("지문", result.Reason);
        Assert.Empty(new InstalledTools(bench.Paths).List(Fake.Tool));
        bench.AssertNoLeftovers();
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("a/../../escape.txt")]
    [InlineData("/abs.txt")]
    [InlineData("..\\escape.txt")]
    public async Task 폴더_밖을_가리키는_꾸러미는_통째로_거절한다(string entry)
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0", extraEntries: entry);

        InstallResult result = await bench.InstallLatest();

        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.Contains("밖을 가리킨다", result.Reason);
        Assert.Empty(new InstalledTools(bench.Paths).List(Fake.Tool));
        Assert.False(File.Exists(Path.Combine(bench.Paths.ToolsDirectory, "escape.txt")));
        Assert.False(File.Exists(Path.Combine(bench.Paths.ToolDirectory(Fake.Tool), "escape.txt")));
        bench.AssertNoLeftovers();
    }

    [Fact]
    public async Task 여는_파일이_없는_꾸러미는_거절한다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0", withRunFile: false);

        InstallResult result = await bench.InstallLatest();

        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.Contains(Fake.Run, result.Reason);
        bench.AssertNoLeftovers();
    }

    [Fact]
    public async Task 이_PC용이_없거나_zip이_붙지_않았으면_까닭을_말한다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0", manifestJson: Fake.Manifest(Fake.Tool, "0.1.0", platform: "osx-arm64"));
        InstallResult noPlatform = await bench.InstallLatest();

        string directory = Fake.Release(bench.Source, Fake.Tool, "0.2.0");
        File.Delete(Path.Combine(directory, $"{Fake.Tool}-v0.2.0.zip"));
        InstallResult noAsset = await bench.InstallLatest();

        Assert.Contains("이 PC용", noPlatform.Reason);
        Assert.Contains("붙어 있지 않다", noAsset.Reason);
    }

    [Fact]
    public async Task 받는_중에_취소하면_흔적이_없다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0");
        using CancellationTokenSource cancel = new();

        InstallResult result = await bench.InstallLatest(new CancelOnFirst(cancel), cancel.Token);

        Assert.Equal(InstallOutcome.Canceled, result.Outcome);
        Assert.Empty(new InstalledTools(bench.Paths).List(Fake.Tool));
        bench.AssertNoLeftovers();
    }

    [Fact]
    public async Task 끊긴_흔적은_켤_때_치운다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0");
        await bench.InstallLatest();
        Directory.CreateDirectory(bench.Paths.DownloadsDirectory);
        File.WriteAllText(Path.Combine(bench.Paths.DownloadsDirectory, "x.zip.part"), "반쯤");
        Directory.CreateDirectory(bench.Paths.VersionDirectory(Fake.Tool, new ToolVersion(0, 2, 0)) + ".partial");

        bench.Installer.CleanLeftovers();

        bench.AssertNoLeftovers();
        Assert.Single(new InstalledTools(bench.Paths).List(Fake.Tool));
    }

    [Fact]
    public async Task 판을_지운다()
    {
        using Bench bench = new();
        Fake.Release(bench.Source, Fake.Tool, "0.1.0");
        await bench.InstallLatest();

        RemoveResult removed = bench.Installer.Remove(Fake.Tool, V010);
        RemoveResult again = bench.Installer.Remove(Fake.Tool, V010);

        Assert.True(removed.Ok);
        Assert.True(again.Ok);
        Assert.Empty(new InstalledTools(bench.Paths).List(Fake.Tool));
        bench.AssertNoLeftovers();
    }

    [Fact]
    public void 런처가_깔지_않은_폴더는_깔린_것이_아니다()
    {
        using Bench bench = new();
        Directory.CreateDirectory(bench.Paths.VersionDirectory(Fake.Tool, V010));
        Directory.CreateDirectory(Path.Combine(bench.Paths.ToolDirectory(Fake.Tool), "notes"));
        string mismatched = bench.Paths.VersionDirectory(Fake.Tool, new ToolVersion(0, 3, 0));
        Directory.CreateDirectory(mismatched);
        File.WriteAllText(Path.Combine(mismatched, "release.json"), Fake.Manifest(Fake.Tool, "0.9.9"));

        Assert.Empty(new InstalledTools(bench.Paths).List(Fake.Tool));
        Assert.Empty(new InstalledTools(bench.Paths).List("never-installed"));
    }

    private sealed class Bench : IDisposable
    {
        private readonly TempFolder _temp = new();

        public Bench()
        {
            Source = _temp.Sub("source");
            Paths = new LauncherPaths(_temp.Sub("launcher"));
            Releases = new FolderReleaseSource(Source);
            Installer = new ToolInstaller(Releases, Paths);
        }

        public string Source { get; }

        public LauncherPaths Paths { get; }

        public FolderReleaseSource Releases { get; }

        public ToolInstaller Installer { get; }

        public async Task<InstallResult> InstallLatest(IProgress<DownloadProgress>? progress = null, CancellationToken cancellation = default)
        {
            ListingResult listing = await Releases.ListAsync(Fake.Tool, null, CancellationToken.None);
            ReleaseEntry entry = listing.Entries[0];
            string json = await Releases.ReadTextAsync(entry.ManifestLocation, CancellationToken.None);
            ReleaseManifest manifest = ReleaseManifest.Parse(json, Fake.Tool, entry.Version).Manifest!;
            return await Installer.InstallAsync(Fake.Tool, entry, manifest, json, progress, cancellation);
        }

        public void AssertNoLeftovers()
        {
            if (Directory.Exists(Paths.DownloadsDirectory))
            {
                Assert.Empty(Directory.GetFiles(Paths.DownloadsDirectory));
            }

            if (Directory.Exists(Paths.ToolDirectory(Fake.Tool)))
            {
                Assert.Empty(Directory.GetDirectories(Paths.ToolDirectory(Fake.Tool), "*.partial"));
            }
        }

        public void Dispose() => _temp.Dispose();
    }

    private sealed class Collect(List<DownloadProgress> seen) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => seen.Add(value);
    }

    private sealed class CancelOnFirst(CancellationTokenSource cancel) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => cancel.Cancel();
    }
}
