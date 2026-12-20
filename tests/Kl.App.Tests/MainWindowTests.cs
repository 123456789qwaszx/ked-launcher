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
    public async Task 일괄_업데이트는_설치한_툴만_비교하고_정리는_선택한_버전을_보호한다()
    {
        using Bench bench = new(Writer, Stager, Rigger);
        void AddRelease(string tool, string version, string name, string summary, string commit = "aaaaaaa1")
        {
            string manifest = Fake.Manifest(tool, version, name, commit).Replace("지어낸 툴", summary);
            Fake.Release(bench.Source, tool, version, manifestJson: manifest);
        }

        AddRelease(Writer, "0.7.0", "Story Director", "이야기 구성과 대사 집필");
        AddRelease(Stager, "0.2.0", "Story Tools", "장면 연출과 미리보기");
        AddRelease(Rigger, "0.3.0", "Character Rig", "캐릭터 모션 편집");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(Writer, null, CancellationToken.None);
        await session.InstallAsync(Stager, null, CancellationToken.None);
        AddRelease(Writer, "0.8.0", "Story Director", "이야기 구성과 대사 집필", "bbbbbbb2");
        AddRelease(Stager, "0.3.0", "Story Tools", "장면 연출과 미리보기");
        await session.RefreshAsync(CancellationToken.None);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            window.Go(Screen.Tools);
            try
            {
                RenderShots.Save(window, "tools-manage");
                Assert.Equal(2, ToolChange.Updates(session.Cards()).Count);
                window.CardViews[0].Click("업데이트");
                Assert.Contains(window.ToolsHead.Lines, line => line.Contains("연출 코어 버전 차이"));
                window.ToolsHead.Click("취소");
                Assert.Equal("0.7.0", session.Cards()[0].Picked.ToString());
                window.ToolsHead.Click("모두 업데이트");
                Assert.DoesNotContain(window.ToolsHead.Lines, line => line.Contains("Character Rig"));
                RenderShots.Save(window, "tools-review");
                HeadlessUi.Pump(window.ApplyChangesAsync());
                Assert.Equal("0.8.0", session.Cards()[0].Picked.ToString());
                Assert.Equal("0.3.0", session.Cards()[1].Picked.ToString());
                Assert.Null(session.Cards()[2].Picked);
                Assert.Empty(window.Downloading);
                Assert.Contains("2/2", window.StatusText);
                window.Width = 820;
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(window, "tools-820");

                window.ToolsHead.Click("이전 버전 정리");
                Assert.Equal(2, session.Cards()[0].InstalledVersions.Count);
                window.ToolsHead.Click("취소");
                Assert.Equal(2, session.Cards()[0].InstalledVersions.Count);
                ToolChange previous = ToolChange.Cleanup(session.Cards())[0];
                window.CardViews[0].VersionPicker!.SelectedItem = "0.7.0";
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("이전 버전 사용 중", window.CardViews[0].Lines);
                Assert.False(session.RemoveOldVersion(previous).Ok);
                window.ToolsHead.Click("이전 버전 정리");
                Assert.DoesNotContain(window.ToolsHead.Lines, line => line.Contains("Story Director"));
                HeadlessUi.Pump(window.ApplyChangesAsync());
                Assert.Equal(2, session.Cards()[0].InstalledVersions.Count);
                Assert.Equal("0.3.0", Assert.Single(session.Cards()[1].InstalledVersions).ToString());
                Assert.DoesNotContain("이전 버전 정리", window.ToolsHead.Buttons);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 업데이트_하나가_실패해도_다른_툴을_설치하고_실패한_툴의_선택은_유지한다()
    {
        using Bench bench = new(Writer, Stager);
        LauncherSession session = bench.Open();
        foreach (string tool in new[] { Writer, Stager })
        {
            Fake.Release(bench.Source, tool, "0.1.0", name: tool);
        }
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(Writer, null, CancellationToken.None);
        await session.InstallAsync(Stager, null, CancellationToken.None);
        string broken = Fake.Release(bench.Source, Writer, "0.2.0", name: Writer, withRunFile: false);
        Fake.Release(bench.Source, Stager, "0.2.0", name: Stager);
        await session.RefreshAsync(CancellationToken.None);
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            window.Go(Screen.Tools);
            try
            {
                window.ToolsHead.Click("모두 업데이트");
                HeadlessUi.Pump(window.ApplyChangesAsync());
                Assert.Contains("1/2", window.StatusText);
                Assert.Contains(window.ToolsHead.Lines, line => line.Contains(Writer));
                Assert.Equal("0.1.0", session.Cards()[0].Picked.ToString());
                Assert.Equal("0.2.0", session.Cards()[1].Picked.ToString());
                Assert.Contains(window.CardViews[0].Lines, line => line.Contains("0.2.0 설치 실패") && line.Contains(Fake.Run));
                Assert.DoesNotContain("다시 시도", window.CardViews[1].Buttons);
                window.CardViews[0].Click("프로젝트 없이 열기");
                Assert.EndsWith(Path.Combine(Writer, "0.1.0", Fake.Run), Assert.Single(bench.Starter.Started).File);

                File.Delete(Assert.Single(Directory.GetFiles(broken, "*.zip")));
                Fake.Release(bench.Source, Writer, "0.2.0", name: Writer);
                window.CardViews[0].Click("다시 시도");
                HeadlessUi.Pump(window.ApplyChangesAsync());
                Assert.Contains("1/1", window.StatusText);
                Assert.DoesNotContain("다시 시도", window.CardViews[0].Buttons);
                Assert.DoesNotContain(window.CardViews[0].Lines, line => line.Contains("설치 실패"));
                Assert.All(session.Cards(), card => Assert.Equal("0.2.0", card.Picked.ToString()));
            }
            finally
            {
                window.Close();
            }
        });
    }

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
                Assert.Contains("0.7.0", cards[0].Lines);
                Assert.Contains("런타임 진행 코어 5cc9a285", cards[0].Lines);   // ⋯ 안의 짝
                Assert.Equal(new[] { "설치" }, cards[0].Buttons.ToArray());
                Assert.Null(cards[0].VersionPicker);

                // 깔려 있고 새 판이 있다 — 「실행」은 ⋯ 안의 「프로젝트 없이 열기」다.
                Assert.Contains("업데이트 가능", cards[1].Lines);
                Assert.Equal(new[] { "업데이트", "프로젝트 없이 열기", "이 버전 삭제…" }, cards[1].Buttons.ToArray());
                Assert.Equal("0.1.0", cards[1].VersionPicker!.SelectedItem as string);
                Assert.False(cards[1].VersionPicker!.IsEnabled);   // 깔린 판이 하나다

                // 확인하지 못했다 — 저장소 이름으로 보이고 단추가 없다.
                Assert.Equal(Rigger, cards[2].Lines[0]);
                Assert.Empty(cards[2].Buttons);
                Assert.Contains("확인 필요", cards[2].Lines);
                Assert.Contains(cards[2].Lines, line => line.StartsWith("업데이트 확인 실패"));

                // 확인했는데 낸 판이 없다 — 까닭을 늘어놓지 않는다.
                Assert.Equal(new[] { Empty, "—", "—", "출시 전" }, cards[3].Lines.ToArray());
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
                Assert.Equal(new[] { "프로젝트 없이 열기", "이 버전 삭제…" }, card.Buttons.ToArray());
                Assert.Equal("Story Tools — 설치 완료", window.StatusText);
                Assert.Empty(window.Downloading);
                Assert.False(window.ToolsDotVisible);

                card.Click("프로젝트 없이 열기");

                Assert.EndsWith(Fake.Run, Assert.Single(bench.Starter.Started).File);
                Assert.Empty(bench.Starter.Arguments[0]);
                Assert.Equal("Story Tools — 프로젝트 없이 실행", window.StatusText);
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
                card.Click("이 버전 삭제…");
                card = Assert.Single(window.CardViews);
                Assert.Contains("0.1.0 버전을 삭제합니다. 도구 설정은 유지됩니다.", card.Lines);
                Assert.Contains("삭제", card.Buttons);
                RenderShots.Save(window, "tools-remove-ask");

                card.Click("취소");
                card = Assert.Single(window.CardViews);
                Assert.DoesNotContain("삭제", card.Buttons);
                Assert.Equal(2, session.Cards()[0].InstalledVersions.Count);

                card.Click("이 버전 삭제…");
                Assert.Single(window.CardViews).Click("삭제");
                card = Assert.Single(window.CardViews);
                Assert.Equal("0.2.0", card.VersionPicker!.SelectedItem as string);
                Assert.Single(session.Cards()[0].InstalledVersions);
                Assert.Equal("Story Tools 0.1.0 — 삭제 완료", window.StatusText);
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
                Assert.Equal("연출 코어 버전 차이 · Story Tools ↔ Character Rig", pins.Lines[0]);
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
                Assert.Contains("사용 가이드", window.Nav.Buttons);
                window.GuideButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                Assert.Equal(new[] { "https://example.com/start" }, bench.Starter.Opened.ToArray());

                // 설명서는 깔기 전에도 연다 — 적어 둔 툴에만 선다.
                Assert.Equal(new[] { "사용 가이드" }, window.CardViews[0].Buttons.ToArray());
                Assert.Empty(window.CardViews[1].Buttons);
                window.CardViews[0].Click("사용 가이드");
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
