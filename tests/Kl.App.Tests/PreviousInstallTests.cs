using System.Text.Json.Nodes;
using Avalonia.Input;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Theory]
    [InlineData("Market", true)]
    [InlineData("rigger", true)]
    [InlineData("Market", false)]
    public async Task 이전_화면과_설치가_남아도_사용할_도구만_관리하고_로컬_자료를_보존한다(string last, bool available)
    {
        using var bench = new Bench();
        var paths = bench.Paths;
        const string old = "ked-motion-tool-characterRig";
        var locations = new ProgramLocations(Path.Combine(paths.Root, "programs"));
        var version = new ToolVersion(1, 0, 0);
        string previous = Directory.CreateDirectory(paths.VersionDirectory(old, version)).FullName;
        File.WriteAllText(Path.Combine(previous, LauncherPaths.ManifestFileName), Fake.Manifest(old, "1.0.0"));
        File.WriteAllText(Path.Combine(previous, Fake.Run), "keep");
        Assert.Null(locations.Write("rigger", Path.Combine(previous, Fake.Run)));
        var partial = Directory.CreateDirectory(previous + ".partial").FullName;
        File.WriteAllText(Path.Combine(partial, "personal.txt"), "keep");
        var damaged = Directory.CreateDirectory(paths.VersionDirectory(Stager, version)).FullName;
        File.WriteAllText(Path.Combine(damaged, LauncherPaths.ManifestFileName), "{");
        string legacyCli = Path.Combine(damaged, "st.exe");
        File.WriteAllText(legacyCli, "previous installation");
        Assert.Null(locations.Write("st", legacyCli));
        Fake.Release(bench.Source, old, "2.0.0");
        Fake.Release(bench.Source, Writer, "1.0.0", name: "Story Director");
        Fake.Release(bench.Source, Stager, "1.0.1", name: "Story Tools");
        Fake.Release(bench.Source, Player, "1.0.0", name: "Player");
        Fake.Release(bench.Source, Assets, "1.0.0", name: "Story Assets");
        File.WriteAllText(paths.ToolsFile, $$"""
            { "format": "ked-launcher-tools/1", "owner": "local",
              "tools": ["{{Writer}}","{{Stager}}","{{old}}","{{Player}}","{{Assets}}"],
              "roles": {"writer":"{{Writer}}","stager":"{{Stager}}","rigger":"{{old}}","player":"{{Player}}","assets":"{{Assets}}"},
              "programs": {"st":{"tool":"{{Stager}}","file":"st.exe"}, "rigger":{"tool":"{{old}}","file":"Mt.App.exe"} },
              "guides": {"{{old}}":"https://example.com/old"}, "guide":"https://example.com/start" }
            """);
        LauncherSession Open() => new(paths, ToolsFile.Read(paths.ToolsFile), new FolderReleaseSource(bench.Source),
            bench.Starter, version, locations: locations);

        var initial = Open();
        await initial.RefreshAsync(CancellationToken.None);
        Assert.True((await initial.InstallAsync(Writer, null, CancellationToken.None)).Ok);
        string source = FakeProject.Make(bench.Work, "source");
        string motion = FakeProject.AddMotions(source, "wave");
        var item = Assert.Single(initial.ProjectContents(source).Items);
        var pack = initial.StoreContent(source, item).Item!;
        var credit = new Listing("손 흔들기", "테스트 작가", "이름 표시");
        Assert.Null(initial.ListLocally(pack, credit, confirmed: true).Problem);
        File.Delete(Path.Combine(paths.LibraryDirectory, pack.FileName));
        Assert.Null(initial.Collect(Assert.Single(initial.MarketContents().Items)).Problem);
        string project = FakeProject.Make(bench.Work, "current", "봄의 기록");
        FakeProject.AddStory(project, "chapter", staging: true, game: true);
        Assert.Null(initial.ApplyContent(project, pack).Problem);
        File.WriteAllText(Path.Combine(project, "game", "motions.json"), """{"schema":"motions/2","motions":[]}""");
        File.WriteAllText(Path.Combine(project, "game", "emojis.json"), """{"emojis":[]}""");
        initial.OpenProject(project);
        if (!available) Directory.Move(project, Path.Combine(bench.Work, "moved"));

        // 기존 런처는 마지막 화면을 저장하지 않는다. 추가 필드가 있는 설정도 안전하게 무시해야 한다.
        var state = JsonNode.Parse(File.ReadAllText(paths.StateFile))!;
        state["lastScreen"] = last;
        state["screen"] = last;
        state["picked"]![old] = version.ToString();
        File.WriteAllText(paths.StateFile, state.ToJsonString());
        string[] folders = [paths.ToolsDirectory, paths.LibraryDirectory, Path.Combine(paths.Root, "market"), bench.Work];
        var originals = folders.SelectMany(root => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            .Append(paths.ToolsFile).Append(locations.FileOf("rigger")).ToDictionary(path => path, File.ReadAllBytes);
        Assert.Contains(originals.Keys, path => Path.GetFileName(path) == "ked-sources.json");
        Assert.Contains(motion, originals.Keys);

        var session = Open();
        Assert.False(session.Run(Stager).Ok);
        Assert.False((await session.InstallAsync(Stager, null, CancellationToken.None)).Ok);
        Assert.False(session.Run(old).Ok);
        Assert.NotNull(session.Pick(old, version));
        Assert.False(session.Remove(old, version).Ok);
        Assert.False((await session.InstallAsync(old, null, CancellationToken.None)).Ok);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false) { Width = 1440, Height = 900 };
            window.Show();
            try
            {
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.DoesNotContain("모션 편집", window.ProjectDetails.Buttons);
                Assert.DoesNotContain("마켓", window.Nav.Buttons);
                Assert.False(window.OnKey(Key.M, KeyModifiers.Control));
                Assert.False(window.OnKey(Key.R, KeyModifiers.Control));
                window.Nav.Click("설정");
                window.SettingsHead.Click("도구 관리…");
                HeadlessUi.Pump(window.RefreshAsync());
                Assert.Equal(new[] { Writer, Player }, window.CardViews.Select(c => c.Tool));
                Assert.False(window.ToolsDotVisible);
                Assert.Null(window.PinNotice);
                Assert.Null(window.SelfNoticeText);
                Assert.DoesNotContain(session.Cards(), card => card.Status == CardStatus.UpdateAvailable);
                Assert.DoesNotContain(session.Cards(), c => c.Tool == Stager);
                Assert.Equal(version, session.Cards().Single(c => c.Tool == Writer).Picked);
                if (available && last == "Market") RenderShots.Save(window, "K074-tools");
                OpenMaterials(window);
                Assert.Contains("파일 가져오기", window.LibraryHead.Buttons);
                Assert.Contains("패키지 열기…", window.LibraryHead.Buttons);
                Assert.Equal(credit, Assert.Single(session.StudioContents().Items).Source);
                Assert.DoesNotContain("마켓 등록", Assert.Single(window.LibraryRows).Buttons);
                if (available && last == "Market") RenderShots.Save(window, "K074-library");
            }
            finally { window.Close(); }
        });
        Assert.Empty(bench.Starter.Started);
        Assert.False(File.Exists(paths.CacheFile(Stager)));
        Assert.Equal(legacyCli, locations.Read("st"));
        Assert.Equal("previous installation", File.ReadAllText(legacyCli));
        Assert.False(File.Exists(paths.CacheFile(old)));
        Assert.Equal(version, LauncherState.Load(paths.StateFile).Picked(old));
        Assert.Equal(project, Assert.Single(Open().RecentProjects));
        foreach (var (path, bytes) in originals) Assert.Equal(bytes, File.ReadAllBytes(path));
    }
}
