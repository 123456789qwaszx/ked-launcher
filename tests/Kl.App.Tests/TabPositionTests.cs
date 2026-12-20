#if K05_MODULES
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Ked.Studio.Contract;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    // 이전 화면의 콜백을 일부러 쥐고 있다가 새 화면이 열린 뒤 보낸다.
    private sealed class TestPackages : IStudioPackages
    {
        public string Mount(Tool tool, Action<IModule<Control>, string> mount)
        {
            mount(new TestModule(tool), "1.0.0");
            return "";
        }
    }

    private sealed class TestModule(Tool tool) : IModule<Control>
    {
        public Tool Tool => tool;
        public IView<Control> Open(Project project, Action<Change> notify, PlayerPort player)
            => new TestTab(tool, project, notify, player);
    }

    private sealed class TestTab : IView<Control>, IUsageLinks
    {
        public TextBox Input { get; } = new() { Text = "시험 입력" };
        public Border Canvas { get; } = new() { Height = 1800, Width = 1900 };
        public ScrollViewer Scroll { get; } = new();
        public Control Body { get; }
        public bool ReadOnly => true;
        public bool Closed { get; private set; }
        public string? Line { get; private set; }
        public Func<string, string?, string?> Usage { get; private set; } = null!;
        public PlayerPort Player { get; }
        public Action<long, bool> Notify { get; }

        public TestTab(Tool tool, Project project, Action<Change> notify, PlayerPort player)
        {
            Player = player;
            Notify = (revision, saved) => notify(new(project, tool, new(), "test", revision, saved));
            Scroll.Content = Canvas;
            DockPanel.SetDock(Input, Dock.Top);
            Body = new DockPanel { Children = { Input, Scroll } };
        }

        public void BindUsage(Func<string, string?, string?> open) => Usage = open;
        public bool Activate(Target? target)
        {
            if (target == null) return true;
            if (target.Line is not ("first" or "second")) return false;
            Line = target.Line;
            Scroll.Offset = default;
            return true;
        }
        public ViewState Deactivate() => new();
        public bool TryClose(CloseChoice choice, CancellationToken cancellation) => true;
        public void Dispose() => Closed = true;
    }

    private static void WithTabs(Action<MainWindow, string, string> check)
    {
        using Bench bench = new();
        var session = bench.Open();
        string a = FakeProject.Make(bench.Work, "one", "첫 작품");
        string b = FakeProject.Make(bench.Work, "two", "둘째 작품");
        FakeProject.AddStory(a, "day");
        FakeProject.AddStory(b, "day");
        session.OpenProject(a);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { Packages = new TestPackages() };
            w.Show();
            try { check(w, a, b); }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void 탭_복귀는_화면과_위치를_유지하고_명시한_대상만_이동한다()
    {
        WithTabs((w, _, _) =>
        {
            w.Nav.Click("연출");
            var timeline = Assert.IsType<TestTab>(w.ActiveView);
            Assert.True(w.MoveModule(new Target("first")));
            var transform = new MatrixTransform(new Matrix(1.5, 0, 0, 1.5, 80, -40));
            timeline.Canvas.RenderTransform = transform;
            Assert.True(timeline.Input.Focus());
            timeline.Input.CaretIndex = 2;
            timeline.Scroll.Offset = new Vector(0, 200);
            w.UpdateLayout();
            Assert.Equal(200, timeline.Scroll.Offset.Y);
            w.Nav.Click("리소스");
            var assets = Assert.IsType<TestTab>(w.ActiveView);
            timeline.Scroll.Offset = default;
            w.Nav.Click("연출");
            Dispatcher.UIThread.RunJobs();
            Assert.Same(timeline, w.ActiveView);
            Assert.Equal("first", timeline.Line);
            Assert.Equal(200, timeline.Scroll.Offset.Y);
            Assert.Same(transform, timeline.Canvas.RenderTransform);
            Assert.True(timeline.Input.IsFocused);
            Assert.Equal(2, timeline.Input.CaretIndex);
            w.Nav.Click("리소스");
            Assert.NotNull(assets.Usage("night", "second"));
            Assert.NotNull(assets.Usage("day", null));
            Assert.NotNull(assets.Usage("day", "missing"));
            Assert.Same(assets, w.ActiveView);
            Assert.Equal("first", timeline.Line);
            Assert.Null(assets.Usage("day", "second"));
            Dispatcher.UIThread.RunJobs();
            Assert.Same(timeline, w.ActiveView);
            Assert.Equal("second", timeline.Line);
            Assert.Equal(0, timeline.Scroll.Offset.Y);
            Assert.NotNull(assets.Usage("day", "first"));
            Assert.Equal("second", timeline.Line);
        });
    }

    [Fact]
    public void 같은_작품을_다시_열어도_이전_화면의_저장_이동_재생은_받지_않는다()
    {
        WithTabs((w, a, b) =>
        {
            w.Nav.Click("리소스");
            var old = Assert.IsType<TestTab>(w.ActiveView);
            old.Notify(2, true);
            Assert.True(w.LastChange?.Saved);
            old.Notify(1, false);
            Assert.Equal(2, w.LastChange!.Revision);
            w.OpenProjectFolder(b);
            Assert.True(old.Closed);
            w.Nav.Click("리소스");
            old.Notify(3, false);
            Assert.Null(w.LastChange);
            Assert.NotNull(old.Usage("day", "first"));
            w.OpenProjectFolder(a);
            w.Nav.Click("리소스");
            var current = Assert.IsType<TestTab>(w.ActiveView);
            Assert.NotSame(old, current);
            current.Notify(1, true);
            string? note = w.ModuleNote;
            var status = w.StatusText;
            old.Notify(99, false);
            Assert.NotNull(old.Usage("day", "second"));
            Assert.False(old.Player.Send(new Stand("test", null, null, null, null, null)).Ok);
            Assert.Equal("현재 작품이 바뀌었습니다.", old.Player.Inspect().Problem);
            Assert.Same(current, w.ActiveView);
            Assert.Equal(1, w.LastChange!.Revision);
            Assert.Equal(note, w.ModuleNote);
            Assert.Equal(status, w.StatusText);
        });
    }
}
#endif
