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
    public void CatalogTrialsRunWithoutPlayerOrProjectAndReturnToSelection()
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
                Assert.Equal(Screen.Templates, w.Screen);
                Assert.Empty(w.OwnedWindows);
                var row = w.TemplateRows.Single(t => t.Tool == CatalogTemplate.Classic);
                Assert.Contains("선택지", row.Lines);
                Assert.Single(row.Buttons);
                Assert.Empty(row.Root.GetVisualDescendants().OfType<Image>());
                Capture("catalog");
                row.Open();
                Assert.DoesNotContain("이 템플릿으로 만들기…", w.TemplateHead.Buttons);
                Assert.DoesNotContain("화면 편집 연습…", w.TemplateHead.Buttons);
                Capture("catalog-detail");
                w.TemplateHead.Click("체험하기");
                w.TemplateHead.Click("방송에 연결한다");
                Assert.Contains("청취자", w.TemplateHead.Lines);
                w.TemplateHead.Click("다른 선택 보기");
                Assert.Contains("서하", w.TemplateHead.Lines);
                w.TemplateHead.Click("Cycle 체험 비교");
                w.TemplateHead.Click("청취자와 통화하기");
                w.TemplateHead.Click("사연 읽기");
                w.Width = 820;
                w.Height = 520;
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("1회차 · 3일차", w.TemplateHead.Lines);
                Capture("catalog-trial");
                w.TemplateHead.Click("사연 읽기");
                Assert.Contains(w.TemplateHead.Lines, t => t.Contains("통화 1회"));
                w.TemplateHead.Click("다음 회차 시작");
                Assert.Contains("2회차 · 1일차", w.TemplateHead.Lines);
                Assert.True(w.OnKey(Key.Escape, KeyModifiers.None));
                Assert.Contains("Cycle", w.TemplateHead.Lines);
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
                w.TemplateRows[0].Open();
                w.TemplateHead.Click("체험하기");
                Assert.Null(session.Project());
                Assert.Null(w.Editor);
                w.TemplateHead.Click("이 템플릿으로 만들기…");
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
