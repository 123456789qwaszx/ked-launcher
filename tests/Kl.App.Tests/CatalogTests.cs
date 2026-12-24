using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void CatalogScreenshotsOpenWithoutPlayerOrProjectAndReturnToSelection()
    {
        using Bench bench = new();
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "새 프로젝트");
                var w = Assert.IsType<MainWindow>(bar.Manager);
                void Capture(string name)
                {
                    if (!RenderShots.Enabled) return;
                    HeadlessUi.Pump(Task.Delay(130));
                    RenderShots.Save(w, name);
                }
                Assert.Equal(Screen.Projects, w.Screen);
                w.DownloadedTemplates!.Click("템플릿 둘러보기");
                Assert.Equal(Screen.Templates, w.Screen);
                Assert.Empty(w.OwnedWindows);
                var row = w.TemplateRows.Single(t => t.Tool == CatalogTemplate.Classic);
                Assert.Contains("선택지", row.Lines);
                Assert.Single(row.Buttons);
                Assert.Empty(row.Root.GetVisualDescendants().OfType<Image>());
                Capture("catalog");
                row.Open();
                Assert.DoesNotContain("이 템플릿으로 만들기…", w.TemplateHead.Buttons);
                Assert.DoesNotContain("체험하기", w.TemplateHead.Buttons);
                Assert.Contains("템플릿 가져오기…", w.TemplateHead.Buttons);
                Capture("catalog-detail");
                if (RenderShots.Enabled)
                {
                    Assert.Equal(8, w.TemplateHead.Buttons.Count(b => b.EndsWith(" 확대")));
                    var tile = w.GetVisualDescendants().OfType<Button>()
                        .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == "타이틀 확대");
                    void Click(Button button) => button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    Click(tile);
                    var viewer = w.OwnedWindows.Single();
                    Assert.Equal("타이틀", viewer.Title);
                    RenderShots.Save(viewer, "catalog-preview");
                    Assert.True(viewer.Width <= w.Bounds.Width * .8);
                    Assert.True(viewer.Height <= w.Bounds.Height * .8);
                    Button Arrow(string label) => viewer.GetVisualDescendants().OfType<Button>()
                        .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == label);
                    Click(Arrow("다음 스크린샷"));
                    Assert.Equal("대화창", viewer.Title);
                    Click(Arrow("이전 스크린샷"));
                    Assert.Equal("타이틀", viewer.Title);
                    viewer.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
                    Assert.Equal("대화창", viewer.Title);
                    viewer.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
                    Assert.Equal("타이틀", viewer.Title);
                    viewer.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                    Assert.Empty(w.OwnedWindows);
                }
                w.Width = 820;
                w.Height = 520;
                Capture("catalog-narrow");
                Assert.True(w.OnKey(Key.Escape, KeyModifiers.None));
                w.TemplateRows[1].Open();
                Assert.Contains("Cycle", w.TemplateHead.Lines);
                Assert.DoesNotContain("타이틀 확대", w.TemplateHead.Buttons);
                Assert.True(w.OnKey(Key.Left, KeyModifiers.Alt));
                Assert.Equal(2, w.TemplateRows.Count);
                Assert.Empty(session.TemplateList());
                Assert.Empty(session.RecentProjects);
                Assert.Empty(bench.Starter.Started);
                Assert.Null(w.Editor);
            }
            finally { bar.Manager?.Close(); bar.Close(); }
        });
    }

    [Fact]
    public void CatalogCreatesIndependentProjectBeforeOpeningEditor()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var path = TemplateFixture.Package(temp, "classic");
        TemplateFixture.EnableEditor(path);
        Assert.Null(session.InstallTemplate(path).Problem);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                Assert.True(w.OnKey(Key.N, KeyModifiers.Control));
                Assert.Equal(Screen.Projects, w.Screen);
                Assert.Contains(CatalogTemplate.Classic, w.DownloadedTemplates!.Buttons);
                Assert.DoesNotContain(CatalogTemplate.Cycle, w.DownloadedTemplates.Buttons);
                Assert.Null(session.Project());
                Assert.Null(w.Editor);
                w.DownloadedTemplates.Click(CatalogTemplate.Classic);
                var form = Assert.IsType<TemplateWindow>(w.Templates);
                Dispatcher.UIThread.RunJobs();
                var fields = form.GetVisualDescendants().OfType<TextBox>();
                fields.Single(t => t.Name == "WorkName").Text = "새 방송";
                fields.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                ClickTemplate(form, "만들고 편집하기");
                for (int i = 0; i < 100 && w.Editor == null; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.NotNull(w.Editor);
                Assert.Equal(Path.Combine(bench.Work, "새 방송"), session.Project()!.Project!.Folder);
                Assert.Equal("classic", session.Workbench()!.Current!.Name);
                Assert.Empty(bench.Starter.Started);
                w.LeaveEditor(false);
                Assert.Equal(Screen.Workbench, w.Screen);
            }
            finally { w.Templates?.Close(); w.Close(); }
        });
    }
}
