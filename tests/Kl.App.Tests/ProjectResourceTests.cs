using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    private static readonly byte[] ResourcePng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public void ProjectResourcesDistinguishMissingFilesFromOptionalAssignmentsAndRecoverFromTheLibrary()
    {
        using Bench bench = new();
        var session = bench.Open();
        var source = FakeProject.Make(bench.Work, "assets-source");
        var project = FakeProject.Make(bench.Work, "draft", "비가 그친 뒤");
        var story = FakeProject.AddStory(project, "opening");
        File.WriteAllText(Path.Combine(story, KedProject.ManuscriptFile), """
            {"speakers":[{"name":"주인공","characterId":"hero"}],
             "chapters":[{"chapterId":"opening","episodes":[{"sceneId":"해변"}]}]}
            """);
        File.WriteAllText(Path.Combine(story, "casting.json"), """
            {"format":"ked-casting/1","bindings":{"background/opening_해변.yarn":"assets/backgrounds/sea.png"},"outputs":{}}
            """);
        var bg = Directory.CreateDirectory(Path.Combine(source, "assets", "backgrounds"));
        File.WriteAllBytes(Path.Combine(bg.FullName, "sea.png"), ResourcePng);
        var unit = new ContentUnit("assets/backgrounds/sea.png");
        Assert.Null(session.StoreContent(source, unit).Problem);
        var original = session.OpenProject(project).Project!;
        var inventory = session.ResourcesFor(original);
        Assert.Equal(2, inventory.Unassigned.Count);
        Assert.True(Assert.Single(inventory.Uses).Missing);
        Assert.Empty(inventory.Problems);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.ProjectDetails.Click("프로젝트 리소스");
                HeadlessUi.Pump(w.LoadingResources);
                w.ResourceHead.Click("필요한 자료");
                var list = w.GetVisualDescendants().OfType<ListBox>().Single(c => c.Name == "ResourceList");
                Assert.Equal(1, list.ItemCount);
                Assert.Equal(unit.Target, w.ResourceDetail.Tool);
                Assert.DoesNotContain("파일 위치 열기", w.ResourceDetail.Buttons);
                RenderShots.Save(w, "missing-background");
                var toggle = w.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Name == "ShowUnassigned");
                toggle.IsChecked = true;
                Assert.Equal(3, list.ItemCount);
                RenderShots.Save(w, "optional-assignment");
                w.ResourceDetail.Click("내 자료에서 확인");
                Assert.DoesNotContain("파일 위치 열기", w.ResourceDetail.Buttons);
                w.ResourceDetail.Click("이 작품에 복사");
                HeadlessUi.Pump(w.LibraryTask);
                HeadlessUi.Pump(w.LoadingResources);
                Assert.False(w.ResourceDetail.IsEnabled("이 작품에 복사"));
                Assert.Equal(ResourcePng, File.ReadAllBytes(Path.Combine(project, unit.Target)));
                Assert.False(Assert.Single(session.ResourcesFor(original).Uses).Missing);
                w.ResourceHead.Click("이 프로젝트");
                Assert.Equal(unit.Target, w.ResourceDetail.Tool);
                Assert.Contains("원고 배정", w.ResourceDetail.Lines);
                Assert.True(w.ResourceDetail.IsEnabled("파일 위치 열기"));
                Assert.True(w.OnKey(Key.Escape, KeyModifiers.None));
                Assert.Equal(project, w.ProjectDetails.Tool);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void ProjectResourceLocationSelectsTheFileAndRechecksItOnClick()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = FakeProject.Make(bench.Work, "여름 이야기");
        var folder = Directory.CreateDirectory(Path.Combine(project, "assets", "backgrounds")).FullName;
        var path = Path.Combine(folder, "rain.png");
        File.WriteAllBytes(path, ResourcePng);
        session.OpenProject(project);
        Assert.NotNull(session.ShowProjectResourceLocation(project, new("assets/backgrounds/../backgrounds/rain.png")));
        Assert.Empty(bench.Starter.Started);
        Assert.Empty(bench.Starter.Opened);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.ProjectDetails.Click("프로젝트 리소스");
                HeadlessUi.Pump(w.LoadingResources);
                w.ResourceDetail.Click("파일 위치 열기");
                if (OperatingSystem.IsWindows())
                {
                    Assert.Equal("explorer.exe", Path.GetFileName(Assert.Single(bench.Starter.Started).File));
                    Assert.Equal(new[] { "/select,", path }, Assert.Single(bench.Starter.Arguments));
                }
                else Assert.Equal(folder, Assert.Single(bench.Starter.Opened));

                File.Delete(path);
                w.ResourceDetail.Click("파일 위치 열기");
                Assert.Contains("파일을 찾을 수 없습니다", w.StatusText);
                Assert.Equal(1, bench.Starter.Started.Count + bench.Starter.Opened.Count);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void ProjectPortraitLocationOpensTheActorFolder()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = FakeProject.Make(bench.Work);
        var actor = Path.Combine(project, "assets", "portraits", "harin");
        var pose = Directory.CreateDirectory(Path.Combine(actor, "a"));
        File.WriteAllBytes(Path.Combine(pose.FullName, "01.png"), ResourcePng);
        Assert.Null(session.ShowProjectResourceLocation(project, new("assets/portraits/harin")));
        Assert.Equal(actor, Assert.Single(bench.Starter.Opened));
        Assert.Empty(bench.Starter.Started);
    }

    [Fact]
    public void ProjectResourceFileAdditionDefaultsToTheProjectAndDoesNotRequireTheLibrary()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = FakeProject.Make(bench.Work, "new", "새 작품");
        var path = Path.Combine(bench.Work, "rain.png");
        File.WriteAllBytes(path, ResourcePng);
        session.OpenProject(project);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.ProjectDetails.Click("프로젝트 리소스");
                HeadlessUi.Pump(w.LoadingResources);
                Assert.DoesNotContain("캐릭터·배경 설정", w.ResourceHead.Buttons);
                w.OpenFiles([path]);
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<ContentRegistration>(Assert.Single(w.OwnedWindows));
                HeadlessUi.Pump(dialog.ReviewTask);
                Press(dialog, "이 작품에 복사");
                HeadlessUi.Pump(w.LibraryTask);
                HeadlessUi.Pump(w.LoadingResources);
                Assert.Equal(Screen.ProjectResources, w.Screen);
                Assert.Equal("assets/backgrounds/rain.png", w.ResourceDetail.Tool);
                Assert.Empty(session.LibraryContents().Items);
                var search = w.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "ResourceSearch");
                search.Text = "nothing";
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(w.ResourceDetail.Buttons);
                search.Text = "rain";
                Dispatcher.UIThread.RunJobs();
                w.ResourceDetail.Click("보관함에 담기");
                HeadlessUi.Pump(w.LibraryTask);
                HeadlessUi.Pump(w.LoadingResources);
                Assert.Single(session.LibraryContents().Items);
                w.ResourceHead.Click("내 자료");
                Assert.False(w.ResourceDetail.IsEnabled("이 작품에 복사"));
                Assert.Equal(Screen.ProjectResources, w.Screen);
            }
            finally { w.Close(); }
        });
    }
}
