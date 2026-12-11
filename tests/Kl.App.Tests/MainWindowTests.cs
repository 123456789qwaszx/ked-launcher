using Avalonia.Threading;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

/// <summary>
/// 툴 화면이 세션의 카드를 그리고, 누른 것이 세션에 닿는가. 릴리스는 지어낸 폴더, 프로세스는 가짜다 —
/// 네트워크도 진짜 툴도 쓰지 않는다. <c>KL_RENDER_DIR</c>이 있으면 장면을 그림으로 낸다.
/// </summary>
public sealed class MainWindowTests
{
    private const string Writer = "ked-fake-writer";
    private const string Stager = "ked-fake-stager";
    private const string Rigger = "ked-fake-rigger";
    private const string Empty = "ked-fake-empty";

    [Fact]
    public async Task 카드는_상태에_맞는_글과_단추를_보인다()
    {
        using Bench bench = new(Writer, Stager, Rigger, Empty);
        Directory.CreateDirectory(Path.Combine(bench.Source, Empty));
        Fake.Release(bench.Source, Writer, "0.7.0", name: "Story Director", commit: "5cc9a285", part: "progression-core");
        Fake.Release(bench.Source, Stager, "0.1.0", name: "Story Tools", commit: "7847bf63");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(Stager, null, CancellationToken.None);
        Fake.Release(bench.Source, Stager, "0.2.0", name: "Story Tools", commit: "7847bf63");
        await session.RefreshAsync(CancellationToken.None);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            window.Go(Screen.Tools);

            try
            {
                IReadOnlyList<CardView> cards = window.CardViews;
                Assert.Equal(new[] { Writer, Stager, Rigger, Empty }, cards.Select(c => c.Tool).ToArray());

                // 깔리지 않았고 받을 판이 있다.
                Assert.Equal("Story Director", cards[0].Lines[0]);
                Assert.Contains("받을 판 0.7.0", cards[0].Lines);
                Assert.Contains("런타임 진행 코어 5cc9a285", cards[0].Lines);   // ⋯ 안의 짝
                Assert.Equal(new[] { "받기" }, cards[0].Buttons.ToArray());
                Assert.Null(cards[0].VersionPicker);

                // 깔려 있고 새 판이 있다 — 「실행」은 ⋯ 안의 「프로젝트 없이 열기」다.
                Assert.Contains("새 판 0.2.0", cards[1].Lines);
                Assert.Equal(new[] { "받기", "프로젝트 없이 열기", "이 판 지우기…" }, cards[1].Buttons.ToArray());
                Assert.Equal("0.1.0", cards[1].VersionPicker!.SelectedItem as string);
                Assert.False(cards[1].VersionPicker!.IsEnabled);   // 깔린 판이 하나다

                // 확인하지 못했다 — 저장소 이름으로 보이고 단추가 없다.
                Assert.Equal(Rigger, cards[2].Lines[0]);
                Assert.Empty(cards[2].Buttons);
                Assert.Contains("받을 판을 모른다", cards[2].Lines);
                Assert.Contains(cards[2].Lines, line => line.StartsWith("새 판을 확인하지 못했다"));

                // 확인했는데 낸 판이 없다 — 까닭을 늘어놓지 않는다.
                Assert.Equal(new[] { Empty, "—", "아직 낸 판이 없다" }, cards[3].Lines.ToArray());
                Assert.Empty(cards[3].Buttons);

                // 새 판이 있다 — 길잡이의 「툴」에 점.
                Assert.True(window.ToolsDotVisible);
                Assert.Null(window.PinNotice);

                RenderShots.Save(window, "tools-states");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 받기를_누르면_깔리고_프로젝트_없이_열기는_인자_없이_연다()
    {
        using Bench bench = new(Stager);
        Fake.Release(bench.Source, Stager, "0.1.0", name: "Story Tools");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            window.Go(Screen.Tools);

            try
            {
                HeadlessUi.Pump(window.InstallAsync(Stager));

                CardView card = Assert.Single(window.CardViews);
                Assert.Contains("최신", card.Lines);
                Assert.Equal(new[] { "프로젝트 없이 열기", "이 판 지우기…" }, card.Buttons.ToArray());
                Assert.Equal("Story Tools — 깔았다", window.StatusText);
                Assert.Empty(window.Downloading);
                Assert.False(window.ToolsDotVisible);

                card.Click("프로젝트 없이 열기");

                Assert.EndsWith(Fake.Run, Assert.Single(bench.Starter.Started).File);
                Assert.Empty(bench.Starter.Arguments[0]);
                Assert.Equal("Story Tools — 프로젝트 없이 열었다", window.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 깔린_판이_둘이면_고르는_칸이_서고_지우기는_그_줄에서_한_번_더_묻는다()
    {
        using Bench bench = new(Stager);
        Fake.Release(bench.Source, Stager, "0.1.0", name: "Story Tools");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(Stager, null, CancellationToken.None);
        Fake.Release(bench.Source, Stager, "0.2.0", name: "Story Tools");
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(Stager, null, CancellationToken.None);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            window.Go(Screen.Tools);

            try
            {
                CardView card = Assert.Single(window.CardViews);
                Assert.Equal("0.2.0", card.VersionPicker!.SelectedItem as string);
                RenderShots.Save(window, "tools-two-versions");

                card.VersionPicker.SelectedItem = "0.1.0";
                Dispatcher.UIThread.RunJobs();
                card = Assert.Single(window.CardViews);
                Assert.Equal("0.1.0", card.VersionPicker!.SelectedItem as string);

                // 「이 판 지우기…」는 곧바로 지우지 않고 그 줄에서 한 번 더 묻는다.
                card.Click("이 판 지우기…");
                card = Assert.Single(window.CardViews);
                Assert.Contains("판 0.1.0을 지운다 — 툴의 설정은 남는다", card.Lines);
                Assert.Contains("지우기", card.Buttons);
                RenderShots.Save(window, "tools-remove-ask");

                card.Click("그만두기");
                card = Assert.Single(window.CardViews);
                Assert.DoesNotContain("지우기", card.Buttons);
                Assert.Equal(2, session.Cards()[0].InstalledVersions.Count);

                card.Click("이 판 지우기…");
                Assert.Single(window.CardViews).Click("지우기");
                card = Assert.Single(window.CardViews);
                Assert.Equal("0.2.0", card.VersionPicker!.SelectedItem as string);
                Assert.Single(session.Cards()[0].InstalledVersions);
                Assert.Equal("Story Tools 0.1.0 — 지웠다", window.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 짝이_다르면_목록_아래에_흐린_한_줄로_모인다()
    {
        using Bench bench = new(Stager, Rigger);
        Fake.Release(bench.Source, Stager, "0.1.0", name: "Story Tools", commit: "7847bf63");
        Fake.Release(bench.Source, Rigger, "0.1.0", name: "Character Rig", commit: "8c89b42c");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(Stager, null, CancellationToken.None);
        await session.InstallAsync(Rigger, null, CancellationToken.None);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            window.Go(Screen.Tools);

            try
            {
                // 짝은 넘어가기로 정한 일 — 줄마다 경고하지 않고 목록 아래에 흐린 한 줄로 모은다.
                CardView pins = window.PinNotice!;
                Assert.Equal("연출 코어의 짝이 다른 툴이 있다 — Story Tools ↔ Character Rig. 동작에는 탈이 없다", pins.Lines[0]);
                Assert.Equal(new[] { "자세히" }, pins.Buttons.ToArray());
                Assert.DoesNotContain(window.CardViews[0].Lines, line => line.StartsWith("짝이 다르다"));

                pins.Click("자세히");
                pins = window.PinNotice!;
                Assert.Contains(pins.Lines, line => line.StartsWith("Story Tools — 짝이 다르다") && line.Contains("Character Rig"));
                Assert.Contains(pins.Lines, line => line.StartsWith("Character Rig — 짝이 다르다") && line.Contains("Story Tools"));

                RenderShots.Save(window, "tools-pin-notice");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 처음이면_읽기와_쓰는_법은_tools_json의_주소를_연다()
    {
        using Bench bench = new(Stager, Rigger);
        ToolsFile tools = new("fake-owner", [Stager, Rigger], "https://example.com/start",
            new Dictionary<string, string> { [Stager] = "https://example.com/stager" });
        LauncherSession session = bench.Open(tools);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            window.Go(Screen.Tools);

            try
            {
                Assert.True(window.GuideButton.IsVisible);
                Assert.Contains("처음이면 읽기 ↗", window.Nav.Buttons);
                window.GuideButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                Assert.Equal(new[] { "https://example.com/start" }, bench.Starter.Opened.ToArray());

                // 설명서는 깔기 전에도 연다 — 적어 둔 툴에만 선다.
                Assert.Equal(new[] { "쓰는 법 ↗" }, window.CardViews[0].Buttons.ToArray());
                Assert.Empty(window.CardViews[1].Buttons);
                window.CardViews[0].Click("쓰는 법 ↗");
                Assert.Equal("https://example.com/stager", bench.Starter.Opened[^1]);

                RenderShots.Save(window, "tools-guides");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void tools_json을_읽지_못하면_까닭만_보인다()
    {
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(null, "tools.json을 읽지 못했다 — 없다", refreshOnOpen: false);
            window.Show();

            try
            {
                Assert.Empty(window.CardViews);
                Assert.Equal("tools.json을 읽지 못했다 — 없다", window.StatusText);
                Assert.False(window.GuideButton.IsVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private sealed class Bench : IDisposable
    {
        private readonly TempFolder _temp = new();
        private readonly string[] _tools;

        public Bench(params string[] tools)
        {
            _tools = tools;
            Source = _temp.Sub("source");
            Paths = new LauncherPaths(_temp.Sub("launcher"));
        }

        public string Source { get; }

        public LauncherPaths Paths { get; }

        public FakeStarter Starter { get; } = new();

        public LauncherSession Open(ToolsFile? tools = null)
            => new(Paths, tools ?? Fake.Tools(_tools), new FolderReleaseSource(Source), Starter, new ToolVersion(0, 1, 0));

        public void Dispose() => _temp.Dispose();
    }
}
