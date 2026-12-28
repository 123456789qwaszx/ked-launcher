using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public async Task MissingLauncherReleaseIsReportedEvenWhenAllToolsAreAvailable()
    {
        using Bench bench = new();
        var session = bench.Open(new(0, 9, 1));
        await bench.InstallAsync(session, Writer, "Story Director");
        foreach (var (tool, name) in new[] { (Writer, "Story Director"), (Stager, "Story Tools"),
            (Player, "공용 Player"), (Assets, "Story Assets") })
            Fake.Release(bench.Source, tool, "0.2.0", Fake.Manifest(tool, "0.2.0", name, commit: null));
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.Nav.Click("설치");
                HeadlessUi.Pump(w.RefreshAsync());
                Assert.All(session.Cards(), card => Assert.False(card.CheckFailed));
                Assert.Contains("런처의 최신 버전", w.StatusText);
                Assert.Single(ToolChange.Updates(session.Cards()));
                Assert.Contains("모두 업데이트", w.ToolsHead.Buttons);
                Assert.Contains(w.ToolsHead.Lines, line => line.Contains("이미 설치한 도구에만"));
                var rows = w.CardViews.ToDictionary(row => row.Tool);
                Assert.StartsWith("스토리 · ", rows[Writer].Lines[1]);
                Assert.StartsWith("연출 · ", rows[Stager].Lines[1]);
                Assert.StartsWith("리소스 · ", rows[Assets].Lines[1]);
                Assert.Equal("비주얼 노벨 실행 및 테스트", rows[Player].Lines[1]);
                HeadlessUi.Pump(Task.Delay(80));
                RenderShots.Save(w, "l06-updates");
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void InstallationTabShowsOfflineComponentsWithoutReportingRefreshSuccess()
    {
        using Bench bench = new();
        var roles = new Dictionary<string, string>
        {
            ["writer"] = "ked-story-director", ["stager"] = "ked-story-tools",
            ["player"] = "ked-presentation-runtime", ["assets"] = "ked-story-assets",
        };
        var session = new LauncherSession(bench.Paths, new ToolsFile("test", [.. roles.Values], Roles: roles),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0,9,1), offline: true);
        Assert.True(session.Offline);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false)
                { WorkbenchExe = Path.Combine(bench.Work, "missing.exe") };
            w.Show();
            try
            {
                w.Nav.Click("설치");
                Assert.Equal(Screen.Tools, w.Screen);
                Assert.Contains("Workbench", w.ToolsHead.Lines);
                Assert.Contains("배포 폴더에서 설치…", w.ToolsHead.Buttons);
                Assert.Contains(w.ToolsHead.Lines, l => l.Contains("복원하세요"));
                w.ToolsHead.Click("새로 고침");
                Assert.Contains("오프라인", w.StatusText);
                Assert.All(w.CardViews, row => Assert.Contains("미설치", row.Lines));
                HeadlessUi.Pump(Task.Delay(90));
                RenderShots.Save(w, "l06-install");
                w.Width = 820;
                HeadlessUi.Pump(Task.Delay(100));
                RenderShots.Save(w, "l06-narrow");
                w.Nav.Click("프로젝트");
                Assert.Equal(Screen.Projects, w.Screen);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void EditorReplacementKeepsPreviousCopyAndRejectsInvalidSources()
    {
        using Bench bench = new();
        var session = bench.Open();
        var folder = bench.Work;
        foreach (var file in new[] { "KedTemplateEditor.exe", "KedTemplateEditor.dll", "Kte.Core.dll", "KedTemplateEditor.runtimeconfig.json" })
            File.WriteAllText(Path.Combine(folder, file), "first");
        Directory.CreateDirectory(Path.Combine(folder, "assets"));
        File.WriteAllText(Path.Combine(folder, "assets", "test"), "asset");
        Assert.Null(session.InstallTemplateEditor(folder));
        var target = Path.Combine(bench.Paths.ToolsDirectory, "template-editor");
        Assert.Equal("asset", File.ReadAllText(Path.Combine(target, "assets", "test")));
        Assert.Throws<InvalidDataException>(() => session.InstallTemplateEditor(target));
        Assert.Throws<InvalidDataException>(() => session.InstallTemplateEditor(bench.Paths.Root));
        string exe = Path.Combine(folder, "KedTemplateEditor.exe");
        File.Delete(exe);
        Assert.Throws<InvalidDataException>(() => session.InstallTemplateEditor(folder));
        Assert.Equal("first", File.ReadAllText(Path.Combine(target, "KedTemplateEditor.exe")));
        File.WriteAllText(exe, "second");
        var backup = session.InstallTemplateEditor(folder);
        Assert.Equal("first", File.ReadAllText(Path.Combine(backup!, "KedTemplateEditor.exe")));
        Assert.Equal("second", File.ReadAllText(Path.Combine(target, "KedTemplateEditor.exe")));
        Assert.Empty(Directory.GetDirectories(bench.Paths.ToolsDirectory, "editor-stage-*"));
    }
}
