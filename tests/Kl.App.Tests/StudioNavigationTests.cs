#if K05_MODULES
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void 길잡이는_폭과_높이에_맞추고_키보드로_접어도_선택과_초점을_유지한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, "first", "첫 작품");
        FakeProject.AddStory(project, "chapter");
        var session = bench.Open();
        session.OpenProject(project);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { Width = 1440, Height = 900 };
            w.Show();
            Button Named(string label) => w.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == label);
            void Check(int width, bool descriptions)
            {
                Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
                var bar = w.ProjectToggle.GetVisualAncestors().OfType<Border>().First(b => b.Height == 65);
                Assert.Equal(width, bar.TranslatePoint(default, w)!.Value.X);
                var hint = Named("스토리").GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "이야기 쓰기");
                Assert.Equal(descriptions, hint.IsEffectivelyVisible);
                Assert.Equal(Screen.Workbench, w.Screen);
                Assert.Equal(project, session.Project()!.Project!.Folder);
            }
            try
            {
                Check(206, true);
                w.Height = 720;
                Check(206, false);
                w.Width = 1280;
                Check(84, false);
                var fold = Named("길잡이 펼치기");
                Assert.True(fold.Focus());
                w.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
                w.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
                Check(206, false);
                Assert.True(fold.IsFocused);
                Assert.Same(fold, Named("길잡이 접기"));
                w.Width = 820;
                w.Height = 520;
                Check(84, false);
                Assert.False(w.OnKey(Key.B, KeyModifiers.Control | KeyModifiers.Shift));
                var last = Named("도구");
                Assert.True(last.TranslatePoint(default, w)!.Value.Y + last.Bounds.Height <= w.ClientSize.Height);
                w.Width = 1280;
                Check(206, false);
                var story = Named("스토리");
                Assert.True(story.Focus());
                Assert.False(w.OnKey(Key.B, KeyModifiers.Control));
                Assert.True(w.OnKey(Key.B, KeyModifiers.Control | KeyModifiers.Shift));
                Check(84, false);
                Assert.True(story.IsFocused);
                Assert.True(w.OnKey(Key.Down, KeyModifiers.None));
                Assert.True(Named("리소스").IsFocused);
                Assert.True(w.OnKey(Key.End, KeyModifiers.None));
                Assert.True(last.IsFocused);
                Assert.True(w.OnKey(Key.Home, KeyModifiers.None));
                Assert.True(Named("프로젝트").IsFocused);
                Assert.Equal(Screen.Workbench, w.Screen);
                Assert.Equal("현재 화면", AutomationProperties.GetItemStatus(Named("프로젝트")));
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void 작은_작업대에서_도구와_목록을_전환해도_이야기를_바꾸지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, "two", "두 이야기");
        FakeProject.AddStory(project, "first");
        FakeProject.AddStory(project, "second");
        var session = bench.Open();
        session.OpenProject(project);
        string? current = session.Workbench()!.Current?.Name;
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { Width = 820, Height = 520 };
            w.Show();
            RadioButton Option(string s) => w.GetVisualDescendants().OfType<RadioButton>().Single(b => b.Content as string == s);
            try
            {
                Dispatcher.UIThread.RunJobs();
                var story = Assert.Single(w.StoryViews).Root;
                Assert.True(story.IsEffectivelyVisible);
                RenderShots.Save(w, "studio-list");
                Option("프로젝트 도구").IsChecked = true;
                Assert.False(story.IsEffectivelyVisible);
                Assert.False(Option("이야기 목록").IsChecked);
                RenderShots.Save(w, "studio-project-tools");
                Option("이야기 목록").IsChecked = true;
                Assert.True(story.IsEffectivelyVisible);
                Assert.Equal(current, session.Workbench()!.Current?.Name);
                w.Width = 1280;
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(w.GetVisualDescendants().OfType<RadioButton>());
                Assert.True(Assert.Single(w.StoryViews).Root.IsEffectivelyVisible);
            }
            finally { w.Close(); }
        });
    }
}
#endif
