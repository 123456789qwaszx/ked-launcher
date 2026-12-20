using Avalonia.Input.Platform;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Input;
using Avalonia.Threading;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

/// <summary>
/// 프로젝트 선택, 이야기 편집과 비교 재생, 도구 실행 경로를 확인한다.
/// 프로젝트 · 릴리스는 지어낸 폴더, 프로세스는 가짜다. <c>KL_RENDER_DIR</c>이 있으면 장면을 그림으로 낸다.
/// </summary>
public sealed partial class ProjectWindowTests
{
    private const string Writer = "ked-fake-writer";
    private const string Stager = "ked-fake-stager";
    private const string Rigger = "ked-fake-rigger";
    private const string Player = "ked-fake-player";
    private const string Assets = "ked-fake-assets";

    [Fact]
    public void 작품_내보내기는_포함_파일과_조건을_확인한_뒤에_가능하다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work, "draft", "테스트 작품");
        FakeProject.AddStory(root, "day", manuscript: false, game: true);
        var game = Path.Combine(root, "game", "story", "day");
        File.WriteAllText(Directory.GetFiles(game).Single(), """{"StartEpisodeId":"one","Nodes":[{"EpisodeId":"one","DialogueEntryId":"Start","NextOptions":[]}]}""");
        File.WriteAllText(Path.Combine(game, "test.yarn"), "title: Start\n---\n안녕 #line:hello\n===\n");
        var exe = Path.Combine(bench.Work, "MyPlayer.exe");
        File.WriteAllText(exe, "external");
        var item = session.RegisterPlayer("my-player", "1.0.0", "0.6", exe).Item!;
        Assert.Null(session.ApplyContent(root, item).Problem);
        var view = session.OpenProject(root).Project!;
        Assert.Null(session.SelectPlayer(view, session.SelectedPlayer(view), item.Player));
        var export = Directory.CreateDirectory(Path.Combine(bench.Paths.Root, "export"));
        File.WriteAllText(Path.Combine(export.FullName, "KedStart.exe"), "start");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.OpenProjectFolder(root);
                window.WorkbenchHead.Click("작품 내보내기");
                var dialog = Assert.IsType<DistributionDialog>(window.Distribution);
                HeadlessUi.Pump(dialog.Operation);
                Assert.False(dialog.Actions.IsEnabled("ZIP 저장 위치…"));
                dialog.Confirm.IsChecked = true;
                Assert.True(dialog.Actions.IsEnabled("ZIP 저장 위치…"));
                RenderShots.Save(dialog, "export-dialog");
                dialog.StartExport(bench.Work);
                HeadlessUi.Pump(dialog.Operation);
                Assert.True(File.Exists(Path.Combine(bench.Work, "테스트 작품.zip")));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 조합에서_Player를_바꾸면_마지막_선택만_저장된다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var draft = FakeProject.Make(bench.Work, "draft");
        var story = FakeProject.AddStory(draft, "moon");
        File.WriteAllText(Path.Combine(story, "moon.vnproject.json"), """{"files":[]}""");
        Assert.Null(session.StoreContent(draft, new("stories/moon")).Problem);
        var exe = Path.Combine(bench.Work, "player.exe");
        File.WriteAllText(exe, "sample");
        Assert.Null(session.RegisterPlayer("first", "1.0.0", "0.6", exe).Problem);
        Assert.Null(session.RegisterPlayer("second", "2.0.0", "0.7", exe).Problem);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.Nav.Click("마켓");
                window.MarketHead.Click("보관함");
                window.LibraryHead.Click("새 작품 만들기");
                window.MarketRows.Single(r => r.Tool == "stories/moon").Click("선택");
                window.MarketRows.Single(r => r.Tool.Contains("first@")).Click("선택");
                window.MarketRows.Single(r => r.Tool.Contains("second@")).Click("선택");
                Assert.Contains("선택", window.MarketRows.Single(r => r.Tool.Contains("first@")).Buttons);
                window.StudioName.Text = "선택 시험";
                Dispatcher.UIThread.RunJobs();
                window.StartStudio(bench.Work);
                HeadlessUi.Pump(window.MarketTask);
                var view = session.Project()!.Project!;
                Assert.Equal("second", session.SelectedPlayer(view).Template!.Id);
                Assert.Equal("0.7", view.Player);
                Assert.Single(session.ProjectPlayers(view).Items);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public async Task 작품별로_Player를_고정하고_기본값으로_돌린다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work, "sample", player: "0.1");
        FakeProject.AddStory(root, "scene", game: true);
        await bench.InstallAsync(session, Player, "Player", "0.1.0");
        await bench.InstallAsync(session, Player, "Player", "0.2.0");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.OpenProjectFolder(root);
                window.WorkbenchHead.Click("Player 템플릿");
                var dialog = Assert.IsType<PlayerDialog>(window.Players);
                RenderShots.Save(dialog, "player-selection");
                Assert.Equal(2, dialog.Rows.Count);
                var older = dialog.Rows.Single(r => r.Tool.Contains("@0.1.0"));
                older.Click("보관함에 담기");
                Assert.Equal("0.1.0", Assert.Single(session.LibraryContents().Items).Player!.Version);
                older.Click("사용");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("0.1.0", session.SelectedPlayer(session.Project()!.Project!).Template!.Version);
                Assert.True(session.Play("scene").Ok);
                Assert.Contains("0.1.0", Assert.Single(bench.Starter.Started).File);
                bench.Starter.ExitsAtOnce = true;
                window.WorkbenchHead.Click("Player 템플릿");
                window.Players!.Actions.Click("런처 기본값 사용");
                Dispatcher.UIThread.RunJobs();
                Assert.Null(session.SelectedPlayer(session.Project()!.Project!).Template);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 마켓에서_담고_원고와_재료를_골라_새_작품을_연다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string draft = FakeProject.Make(bench.Work, "draft");
        var story = FakeProject.AddStory(draft, "festival");
        File.WriteAllText(Path.Combine(story, "festival.vnproject.json"), """{"files":[]}""");
        foreach (string asset in new[] { "audio/theme.wav", "portraits/maru/a/02.png", "backgrounds/street.png" })
        {
            string path = Path.Combine(draft, "assets", asset);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "sample");
        }
        foreach (var unit in session.ProjectContents(draft).Items)
        {
            var item = session.StoreContent(draft, unit).Item!;
            var title = unit.Kind switch { "인물" => "마루", "소리" => "장터의 오후", "원고" => "축제 전날", _ => "장터 거리" };
            Assert.Null(session.ListLocally(item, new(title, "KED 시연", "개인 제작 연습용")).Problem);
            File.Delete(Path.Combine(bench.Paths.LibraryDirectory, item.FileName));
        }
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.Nav.Click("마켓");
                Assert.Equal(4, window.MarketRows.Count);
                RenderShots.Save(window, "platform-market");
                window.MarketSearch.Text = "마루";
                Dispatcher.UIThread.RunJobs();
                Assert.Single(window.MarketRows);
                Assert.DoesNotContain("새 작품 만들기", window.MarketHead.Buttons);
                ClearMissingSearch(window, window.MarketSearch);
                Assert.Equal(4, window.MarketRows.Count);
                for (int i = 0; i < 4; i++)
                {
                    window.MarketRows[i].Click("보관함에 담기");
                    HeadlessUi.Pump(window.MarketTask);
                    Assert.False(window.MarketRows[i].IsEnabled("보유 중"));
                }
                window.MarketHead.Click("보관함");
                Assert.Equal(4, window.LibraryRows.Count);
                Assert.All(window.LibraryRows, row => Assert.DoesNotContain("마켓 등록", row.Buttons));
                window.LibraryHead.Click("새 작품 만들기");
                Assert.False(window.MarketHead.IsEnabled("저장 위치 선택…"));
                for (int i = 0; i < 4; i++) window.MarketRows[i].Click("선택");
                window.StudioName.Text = "첫 번째 이야기";
                Dispatcher.UIThread.RunJobs();
                Assert.True(window.MarketHead.IsEnabled("저장 위치 선택…"));
                RenderShots.Save(window, "platform-studio");
                window.Width = 820;
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(window, "platform-narrow");
                window.StartStudio(bench.Work);
                HeadlessUi.Pump(window.MarketTask);
                Assert.Equal(Screen.Workbench, window.Screen);
                var project = session.Project()!.Project!;
                Assert.Equal("첫 번째 이야기", project.Name);
                Assert.Equal(4, session.ProjectContents(project.Folder).Items.Count);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 배정_창에서_창고와_작품의_재료를_섞어_저장하고_다시_연다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string project = FakeProject.Make(bench.Work, "sample", "축제 전날");
        string other = FakeProject.Make(bench.Work, "other");
        var folder = FakeProject.AddStory(project, "festival_eve");
        File.WriteAllText(Path.Combine(folder, "festival_eve.vnproject.json"), """
            {"speakers":[{"name":"하린","characterId":"harin"},{"name":"시구레","characterId":"sigure"},{"name":"카스미","characterId":"kasmi"}],
            "chapters":[{"chapterId":"festival_eve","episodes":[{"sceneId":"교실"},{"sceneId":"교무실 앞"}]}]}
            """);
        foreach (var path in new[] { "portraits/harin/a/01.png", "portraits/sigure/b/03.png", "portraits/kasmi/a/02.png",
            "backgrounds/school_sunset.png", "backgrounds/hallway.png", "audio/piano.wav", "audio/spring.wav" })
        {
            var dest = Path.Combine(path.Contains("harin") ? other : project, "assets", path);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllBytes(dest, Convert.FromBase64String(path.EndsWith(".png")
                ? "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="
                : "UklGRiYAAABXQVZFZm10IBAAAAABAAEAQB8AAIA+AAACABAAZGF0YQIAAAAAAA=="));
        }
        Assert.Null(session.StoreContent(other, new ContentUnit("assets/portraits/harin")).Problem);
        session.OpenProject(project);
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                RenderShots.Save(window, "casting-workbench");
                window.WorkbenchHead.Click("프로젝트 검사");
                HeadlessUi.Pump(window.CheckingProduction);
                var check = Assert.IsType<ProductionDialog>(window.Production);
                Assert.Contains(check.Actions.Lines, l => l.Contains("내보내기 필요"));
                Assert.Contains(check.Actions.Lines, l => l.Contains("배역 · 하린"));
                Assert.False(check.Actions.IsEnabled("미리보기"));
                RenderShots.Save(check, "production-check");
                check.Actions.Click("캐릭터·배경 설정");
                Dispatcher.UIThread.RunJobs();
                HeadlessUi.Pump(window.LoadingCasting);
                var dialog = Assert.IsType<CastingDialog>(window.Casting);
                dialog.Actions.Click("캐릭터 키로 채우기");
                Assert.Equal(7, dialog.Picks.Count);
                Assert.NotNull(Assert.IsType<CastingOption>(dialog.Picks["speaker/하린"].SelectedItem).Package);
                foreach (var (key, picker) in dialog.Picks.Where(p => !p.Key.StartsWith("speaker/")))
                    picker.SelectedIndex = key.Contains("교실") ? 2 : 1;
                Assert.False(dialog.Actions.IsEnabled("연출 초안 적용"));
                Assert.Contains("저장 전 변경 7개", dialog.StateLabel.Text);
                RenderShots.Save(dialog, "casting");
                dialog.Width = 620;
                dialog.Height = 480;
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(dialog, "casting-small");
                dialog.Actions.Click("배정만 저장");
                HeadlessUi.Pump(dialog.Saving);
                Assert.True(File.Exists(Path.Combine(project, "assets/portraits/harin/a/01.png")));
                Assert.True(File.Exists(Path.Combine(folder, "casting.json")));
                window.ToolRow.Click("캐릭터·배경 설정");
                HeadlessUi.Pump(window.LoadingCasting);
                var again = Assert.IsType<CastingDialog>(window.Casting);
                Assert.Contains("미반영", again.StateLabel.Text);
                RenderShots.Save(again, "casting-pending");
                Assert.All(again.Picks.Values, pick => Assert.IsType<CastingOption>(pick.SelectedItem));
                Assert.Null(Assert.IsType<CastingOption>(again.Picks["speaker/하린"].SelectedItem).Package);
                again.Picks["background/festival_eve_교실.yarn"].SelectedIndex = 1;
                Assert.Contains("변경 1개", again.StateLabel.Text);
                RenderShots.Save(again, "casting-replace");
                again.Actions.Click("배정만 저장");
                HeadlessUi.Pump(again.Saving);
                window.ToolRow.Click("캐릭터·배경 설정");
                HeadlessUi.Pump(window.LoadingCasting);
                var undo = Assert.IsType<CastingDialog>(window.Casting);
                undo.Actions.Click("이전 배정 불러오기");
                Assert.Equal(2, undo.Picks["background/festival_eve_교실.yarn"].SelectedIndex);
                Assert.Contains("변경 1개", undo.StateLabel.Text);
                undo.Actions.Click("취소");
                Assert.Contains("hallway", session.LoadCasting(project, "festival_eve").Plan!.Saved["background/festival_eve_교실.yarn"]);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public async Task 빈_마켓에서_원고를_담아_등록하고_그_원고로_새_작품을_만든다()
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Writer, "Story Director");
        await bench.InstallAsync(session, Stager, "Story Tools");
        await bench.InstallAsync(session, Rigger, "Character Rig");
        await bench.InstallAsync(session, Player, "Player");
        await bench.InstallAsync(session, Assets, "Story Assets");
        var source = FakeProject.Make(bench.Work, "draft", "여름의 기록");
        var story = FakeProject.AddStory(source, "festival", staging: true, game: true);
        var manuscript = Path.Combine(story, "festival.vnproject.json");
        File.WriteAllText(manuscript, """{"files":[]}""");
        session.OpenProject(source);
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                Assert.Empty(window.StoryViews);
                RenderShots.Save(window, "single-project");
                window.Nav.Click("마켓");
                window.MarketHead.Click("프로젝트에서 담기");
                Assert.Equal(Screen.Library, window.Screen);
                var row = Assert.Single(window.LibraryRows, r => r.Tool.Contains("festival"));
                row.Click("보관함에 담기");
                HeadlessUi.Pump(window.LibraryTask);
                window.Nav.Click("마켓");
                Assert.DoesNotContain("프로젝트에서 담기", window.MarketHead.Buttons);
                window.MarketHead.Click("보관함");
                Assert.Single(window.LibraryRows).Click("마켓 등록");
                Dispatcher.UIThread.RunJobs();
                var listing = Assert.Single(window.OwnedWindows);
                var fields = listing.GetVisualDescendants().OfType<TextBox>().ToArray();
                Assert.Equal(3, fields.Length);
                var submit = Assert.Single(listing.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "이 PC에 등록");
                Assert.False(submit.IsEnabled);
                fields[0].Text = "축제 전날";
                fields[1].Text = "시나리오 작가";
                fields[2].Text = "   ";
                Dispatcher.UIThread.RunJobs();
                Assert.False(submit.IsEnabled);
                fields[2].Text = "개인 연습용";
                Dispatcher.UIThread.RunJobs();
                Assert.True(submit.IsEnabled);
                RenderShots.Save(listing, "listing");
                submit.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                HeadlessUi.Pump(window.MarketTask);
                window.Nav.Click("마켓");
                var offer = Assert.Single(window.MarketRows);
                Assert.Contains("축제 전날", offer.Lines);
                Assert.False(offer.IsEnabled("보유 중"));
                window.MarketHead.Click("새 작품 만들기");
                Assert.Single(window.MarketRows).Click("선택");
                window.StudioName.Text = "여름 축제";
                Dispatcher.UIThread.RunJobs();
                Assert.True(window.MarketHead.IsEnabled("저장 위치 선택…"));
                window.StartStudio(bench.Work);
                HeadlessUi.Pump(window.MarketTask);
                Assert.Equal(Screen.Workbench, window.Screen);
                var project = session.Project()!.Project!;
                Assert.Equal("여름 축제", project.Name);
                Assert.NotEqual(source, project.Folder);
                Assert.Equal("원고", Assert.Single(session.ProjectContents(project.Folder).Items).Kind);
                Assert.Equal("""{"files":[]}""", File.ReadAllText(manuscript));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public async Task 설치한_Player_견본만_추가하고_받을_때까지_보관함은_비워_둔다()
    {
        using Bench bench = new();
        var session = bench.Open();
        Assert.NotEmpty(session.AddMarketSample().Problems);
        await bench.InstallAsync(session, Player, "Player");
        Bundle(bench, "0.1.0", "dune_bazaar");
        var bundled = Path.Combine(bench.Paths.VersionDirectory(Player, new ToolVersion(0, 1, 0)), LauncherSession.SampleFolderName);
        File.WriteAllText(Path.Combine(bundled, "stories/dune_bazaar/dune_bazaar.vnproject.json"), """{"files":[]}""");
        foreach (string path in new[] { "portraits/maru/a/01.png", "portraits/seori/b/02.png",
            "backgrounds/bazaar_street_day.png", "backgrounds/tent_inside_day.png", "audio/bazaar_theme.wav" })
        {
            var file = Path.Combine(bundled, "assets", path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "sample");
        }
        var original = FakeProject.Make(bench.Work, "personal", "내 작품");
        session.OpenProject(original);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.Nav.Click("마켓");
                RenderShots.Save(window, "sample-offer");
                window.MarketHead.Click("견본 추가");
                HeadlessUi.Pump(window.MarketTask);
                Assert.Equal(6, window.MarketRows.Count);
                Assert.Empty(session.LibraryContents().Items);
                Assert.Equal(original, session.Project()!.Project!.Folder);
                Assert.Empty(session.AddMarketSample().Items);
                Assert.Empty(Directory.GetFiles(Path.Combine(bench.Paths.Root, "market")));
                Assert.Single(window.MarketRows, r => r.Lines.Contains("모래 시장")).Click("보관함에 담기");
                HeadlessUi.Pump(window.MarketTask);
                Assert.Equal("KED 견본", Assert.Single(session.StudioContents().Items).Source!.Creator);
                Assert.Contains("새 작품 만들기", window.MarketHead.Buttons);
            }
            finally { window.Close(); }
        });
    }

    private static Button FindButton(Window dialog, string label) =>
        Assert.Single(dialog.GetVisualDescendants().OfType<Button>(), b => b.Content as string == label);

    private static void Press(Window dialog, string label)
    {
        var button = FindButton(dialog, label);
        Assert.True(button.IsEnabled);
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void 프로젝트_없이_마켓에_그림을_등록하고_파일_오류를_수정한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string image = Path.Combine(bench.Work, "여름 바다.png");
        File.WriteAllText(image, "incomplete");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.Nav.Click("마켓");
                window.MarketHead.Click("마켓 등록");
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<ContentRegistration>(Assert.Single(window.OwnedWindows));
                Assert.False(FindButton(dialog, "이 PC에 등록").IsEnabled);
                dialog.SelectFile(image);
                Dispatcher.UIThread.RunJobs();
                TextBox Field(string name) => dialog.GetVisualDescendants().OfType<TextBox>().Single(t => AutomationProperties.GetName(t) == name);
                Assert.Equal("여름_바다", Field("저장 이름").Text);
                Assert.Equal("여름 바다", Field("표시할 제목").Text);
                Field("창작자").Text = "연우";
                Field("이용 조건과 표시 방법").Text = "개인 연습용";
                Field("저장 이름").Text = "../invalid";
                Dispatcher.UIThread.RunJobs();
                Assert.False(FindButton(dialog, "이 PC에 등록").IsEnabled);
                Field("저장 이름").Text = "summer_sea";
                Dispatcher.UIThread.RunJobs();
                Press(dialog, "이 PC에 등록");
                HeadlessUi.Pump(window.MarketTask);
                Assert.Same(dialog, Assert.Single(window.OwnedWindows));
                Assert.Contains("파일 형식", dialog.Error);
                Assert.Equal("연우", Field("창작자").Text);
                Assert.Empty(session.LibraryContents().Items);
                File.WriteAllBytes(image, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
                Field("표시할 제목").Text = "여름 바다 · 오후";
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(dialog, "direct-register");
                Press(dialog, "이 PC에 등록");
                HeadlessUi.Pump(window.MarketTask);
                Assert.Empty(window.OwnedWindows);
                var offer = Assert.Single(session.MarketContents().Items);
                Assert.Equal("assets/backgrounds/summer_sea.png", offer.Item.Unit.Target);
                Assert.Equal("여름 바다 · 오후", offer.Info.Title);
                Assert.Equal(offer.Item, Assert.Single(session.LibraryContents().Items));
                Assert.False(Assert.Single(window.MarketRows).IsEnabled("보유 중"));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 보관함에서_단일_인물_가져오기를_취소하고_원고를_보관한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string story = Path.Combine(bench.Work, "festival.vnproject.json");
        File.WriteAllText(story, """{"files":[]}""");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.Nav.Click("보관함");
                window.LibraryHead.Click("파일 가져오기");
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<ContentRegistration>(Assert.Single(window.OwnedWindows));
                dialog.SelectFile("face.png");
                var choice = dialog.GetVisualDescendants().OfType<ComboBox>().Single();
                choice.SelectedItem = "인물";
                Dispatcher.UIThread.RunJobs();
                Assert.True(FindButton(dialog, "보관함에 담기").IsEnabled);
                dialog.SelectFile("wrong.jpg");
                Assert.False(FindButton(dialog, "보관함에 담기").IsEnabled);
                Press(dialog, "취소");
                Assert.Empty(session.LibraryContents().Items);
                window.OpenRegistration(false, path: story);
                Dispatcher.UIThread.RunJobs();
                dialog = Assert.IsType<ContentRegistration>(Assert.Single(window.OwnedWindows));
                var fields = dialog.GetVisualDescendants().OfType<TextBox>().Select(AutomationProperties.GetName).ToList();
                Assert.Contains("저장 이름", fields);
                Assert.DoesNotContain("창작자", fields);
                Assert.DoesNotContain("이용 조건과 표시 방법", fields);
                RenderShots.Save(dialog, "direct-import");
                Press(dialog, "보관함에 담기");
                HeadlessUi.Pump(window.LibraryTask);
                Assert.Empty(session.MarketContents().Items);
                Assert.Contains("마켓 등록", Assert.Single(window.LibraryRows).Buttons);
                Assert.True(window.LibraryHead.IsEnabled("새 작품 만들기"));
                Assert.Null(session.Project()?.Project);
                window.Nav.Click("마켓");
                window.MarketHead.Click("마켓 등록");
                Dispatcher.UIThread.RunJobs();
                dialog = Assert.IsType<ContentRegistration>(Assert.Single(window.OwnedWindows));
                var menu = Assert.IsType<MenuFlyout>(FindButton(dialog, "보관함에서 선택").Flyout);
                Assert.IsType<MenuItem>(Assert.Single(menu.Items)).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                foreach (var text in dialog.GetVisualDescendants().OfType<TextBox>())
                {
                    if (AutomationProperties.GetName(text) == "창작자") text.Text = "유진";
                    if (AutomationProperties.GetName(text) == "이용 조건과 표시 방법") text.Text = "연습용";
                }
                Dispatcher.UIThread.RunJobs();
                Press(dialog, "이 PC에 등록");
                HeadlessUi.Pump(window.MarketTask);
                Assert.Equal("festival", Assert.Single(session.MarketContents().Items).Info.Title);
                window.Nav.Click("보관함");
                var row = Assert.Single(window.LibraryRows);
                Assert.DoesNotContain("마켓 등록", row.Buttons);
                Assert.Contains("마켓 등록됨", row.Lines);
            }
            finally { window.Close(); }
        });
    }

    private static void ClearMissingSearch(MainWindow window, TextBox search)
    {
        search.Text = "검색결과없음";
        Dispatcher.UIThread.RunJobs();
        var clear = Assert.Single(window.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "검색 지우기");
        clear.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("", search.Text);
        Assert.True(search.IsFocused);
    }

    [Fact]
    public void 빈_보관함에서_폴더를_열어_에셋만_담으면_원고를_안내한다()
    {
        using Bench bench = new();
        string empty = FakeProject.Make(bench.Work, "empty", "빈 프로젝트");
        string art = FakeProject.Make(bench.Work, "art", "배경 모음");
        var bg = Directory.CreateDirectory(Path.Combine(art, "assets", "backgrounds"));
        File.WriteAllText(Path.Combine(bg.FullName, "sea.png"), "sample");
        LauncherSession session = bench.Open();
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.Nav.Click("마켓");
                Assert.Contains("프로젝트 폴더 선택…", window.MarketHead.Buttons);
                Assert.DoesNotContain("새 작품 만들기", window.MarketHead.Buttons);
                window.MarketHead.Click("보관함");
                Assert.Contains("패키지 열기…", window.LibraryHead.Buttons);
                Assert.DoesNotContain("마켓 둘러보기", window.LibraryHead.Buttons);
                window.OpenLibrarySource(bench.Work);
                Assert.Equal(Screen.Library, window.Screen);
                Assert.NotEmpty(window.StatusText);
                window.OpenLibrarySource(empty);
                Assert.Contains("다른 프로젝트 열기…", window.LibraryHead.Buttons);
                Assert.Empty(window.LibraryRows);
                window.OpenLibrarySource(art);
                Assert.Single(window.LibraryRows).Click("보관함에 담기");
                HeadlessUi.Pump(window.LibraryTask);
                window.LibraryHead.Click("보관한 항목");
                Assert.Contains("마켓 등록", Assert.Single(window.LibraryRows).Buttons);
                Assert.DoesNotContain("새 작품 만들기", window.LibraryHead.Buttons);
                Assert.Contains(window.LibraryHead.Lines, line => line.Contains("원고 한 편"));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 창고에서_원고와_재료를_찾고_다른_작품으로_복사한다()
    {
        using Bench bench = new();
        string source = FakeProject.Make(bench.Work, "summer", "여름의 기록");
        string target = FakeProject.Make(bench.Work, "night", "별이 내리는 밤");
        string story = FakeProject.AddStory(source, "chapter_01");
        File.WriteAllText(Path.Combine(story, "chapter_01.vnproject.json"), """{"files":[]}""");
        foreach (string file in new[] { "assets/backgrounds/school_sunset.png", "assets/audio/piano.wav",
            "assets/portraits/서리/a/01.png", "assets/portraits/서리/b/02.png", "motions/nod.motion-authoring.json" })
        {
            string path = Path.Combine(source, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "sample");
        }
        LauncherSession session = bench.Open();
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.Nav.Click("보관함");
                Assert.True(window.LibraryHead.IsEnabled("프로젝트 폴더 선택…"));
                window.OpenProjectFolder(target);
                window.OpenProjectFolder(source);
                window.Nav.Click("보관함");
                window.LibraryHead.Click("프로젝트에서 담기");
                Assert.Equal(5, window.LibraryRows.Count);
                RenderShots.Save(window, "library-source");
                ClearMissingSearch(window, window.LibrarySearch);
                Assert.Equal(5, window.LibraryRows.Count);
                window.LibrarySearch.Text = "인물";
                Dispatcher.UIThread.RunJobs();
                Assert.Single(window.LibraryRows).Click("보관함에 담기");
                HeadlessUi.Pump(window.LibraryTask);
                Assert.Contains("담았습니다", window.StatusText);
                foreach (var unit in session.ProjectContents(source).Items.Where(u => u.Kind != "인물"))
                    Assert.Null(session.StoreContent(source, unit).Problem);
                window.LibraryHead.Click("보관한 항목");
                Assert.All(window.LibraryRows, row => Assert.False(row.IsEnabled("같은 이름 있음")));
                window.LibraryHead.Click("별이 내리는 밤");
                Assert.Equal(5, window.LibraryRows.Count);
                RenderShots.Save(window, "library");
                window.Width = 820;
                window.Height = 610;
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(window, "library-820");
                window.LibraryRows.Single(r => r.Tool.EndsWith("/서리")).Click("꺼내기");
                HeadlessUi.Pump(window.LibraryTask);
                Assert.Contains("별이 내리는 밤", window.StatusText);
                Assert.True(File.Exists(Path.Combine(target, "assets/portraits/서리/a/01.png")));
                Assert.False(window.LibraryRows.Single(r => r.Tool.EndsWith("/서리")).IsEnabled("같은 이름 있음"));
                window.LibraryHead.Click("프로젝트 편집");
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.Equal(target, session.Project()!.Project!.Folder);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public async Task 폴더를_놓고_이야기로_찾고_고정하고_경로를_복사한다()
    {
        using Bench bench = new();
        string one = FakeProject.Make(bench.Work, "moon", "달빛 아래의 약속", player: "0.1");
        string two = FakeProject.Make(bench.Work, "station", "마지막 열차", player: "0.2");
        string three = FakeProject.Make(bench.Work, "garden", "새벽의 정원");
        FakeProject.AddStory(one, "01. 프롤로그");
        FakeProject.AddStory(two, "03. 오래된 편지");
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Player, "Player");
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                Assert.False(window.DropProjectFolders([]));
                Assert.True(window.DropProjectFolders([one]));
                Assert.Equal(Screen.Workbench, window.Screen);
                window.Go(Screen.Projects);
                Assert.True(window.DropProjectFolders([three, two, bench.Work]));
                Assert.Equal(3, window.ProjectRows.Count);
                window.ProjectRows[1].Open();
                window.Go(Screen.Projects);
                window.ProjectRows[2].Click("상단에 고정");
                Assert.Equal(one, window.ProjectRows[0].Tool);
                Assert.Equal(two, session.Project()!.Project!.Folder);
                Assert.NotNull(window.ProjectRows[0].Root.ContextFlyout);
                HeadlessUi.Pump(window.CopyProjectPathAsync(one));
                var text = window.Clipboard!.TryGetTextAsync();
                HeadlessUi.Pump(text);
                Assert.Equal(one, text.GetAwaiter().GetResult());
                window.Navigate(Screen.Projects);
                RenderShots.Save(window, "projects-pinned");
                window.Width = 820;
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(window, "projects-820");
                window.ProjectSearch.Text = "편지";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(two, Assert.Single(window.ProjectRows).Tool);
                window.ProjectSearch.Text = "";
                Dispatcher.UIThread.RunJobs();
                window.ProjectRows[0].Click("고정 해제");
                Assert.Equal(two, window.ProjectRows[0].Tool);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 처음_켜면_빈_상태가_새로_만들기_견본_폴더_추가를_보이고_툴이_없으면_툴로_먼저_안내한다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                Assert.Equal(Screen.Projects, window.Screen);
                CardView empty = window.ProjectsEmpty!;
                Assert.Equal(new[] { "도구 관리 열기", "새 프로젝트", "견본 열기", "폴더 추가" }, empty.Buttons.ToArray());
                Assert.Contains("아직 프로젝트가 없습니다", empty.Lines);
                Assert.Empty(window.ProjectRows);

                RenderShots.Save(window, "projects-empty");

                // 견본은 플레이어에 든다 — 플레이어가 없으면 까닭을 말하고 그대로다.
                empty.Click("견본 열기");
                Assert.Contains("도구 관리에서 Player를 먼저 설치하세요.", window.StatusText);
                Assert.Equal(Screen.Projects, window.Screen);

                // 프로젝트가 아닌 폴더를 고르면 까닭을 말하고 그대로다.
                window.OpenProjectFolder(bench.Work);
                Assert.Contains("프로젝트가 아니다", window.StatusText);
                Assert.Empty(window.ProjectRows);

                window.ProjectsEmpty!.Click("도구 관리 열기");
                Assert.Equal(Screen.Tools, window.Screen);
            }
            finally
            {
                window.Close();
            }
        });

        await bench.InstallAsync(session, Player, "Player");

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                Assert.Equal(new[] { "새 프로젝트", "견본 열기", "폴더 추가" }, window.ProjectsEmpty!.Buttons.ToArray());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 목록은_찾기로_거르고_사라진_폴더는_흐리게_까닭과_다시_찾기를_보인다()
    {
        using Bench bench = new();
        string moon = FakeProject.Make(bench.Work, "moon", "달 시장", player: "0.1");
        string sand = FakeProject.Make(bench.Work, "sand", "모래 시장");
        string lost = FakeProject.Make(bench.Work, "lost", "잃은 작품");
        string moved = Path.Combine(bench.Work, "lost-옮김");
        LauncherSession session = bench.Open();
        session.OpenProject(lost);
        session.OpenProject(sand);
        session.OpenProject(moon);
        Directory.Move(lost, moved);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                Assert.Equal(Screen.Workbench, window.Screen);   // 켜면 마지막 작업대
                window.Go(Screen.Projects);

                Assert.Equal(new[] { moon, sand, lost }, window.ProjectRows.Select(row => row.Tool).ToArray());
                Assert.Contains(window.ProjectRows[0].Lines, line => line.StartsWith("오늘 "));
                Assert.Contains("0.1 — 플레이어가 없다", window.ProjectRows[0].Lines);
                Assert.Contains("—", window.ProjectRows[1].Lines);   // player 칸이 없다

                CardView gone = window.ProjectRows[2];
                Assert.Contains("폴더가 없다", gone.Lines);
                Assert.Equal(new[] { "상단에 고정", "경로 복사", "다시 찾기…", "탐색기에서 보기", "목록에서 빼기 (폴더는 그대로)" }, gone.Buttons.ToArray());
                Assert.False(gone.IsEnabled("탐색기에서 보기"));
                Assert.Null(gone.Primary);   // 열 수 없다

                RenderShots.Save(window, "projects-list");

                window.ProjectSearch.Text = "모래";
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal(new[] { sand }, window.ProjectRows.Select(row => row.Tool).ToArray());

                window.ProjectSearch.Text = "MOON";   // 자리로도 · 대소문자를 가리지 않고
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal(new[] { moon }, window.ProjectRows.Select(row => row.Tool).ToArray());

                window.ProjectSearch.Text = "없는 것";
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Empty(window.ProjectRows);

                window.ProjectSearch.Text = string.Empty;
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal(3, window.ProjectRows.Count);

                // 「다시 찾기…」로 옮긴 자리를 고르면 그 작업대로 가고, 옛 자리는 목록에서 빠진다.
                window.RelocateProject(lost, moved);
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.Equal("잃은 작품 — 옮긴 자리를 찾았다", window.StatusText);
                window.Go(Screen.Projects);
                Assert.Equal(new[] { moved, moon, sand }, window.ProjectRows.Select(row => row.Tool).ToArray());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 프로젝트를_열면_작업대에_이야기가_보이고_단추가_맡은_툴을_연다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, "모래-시장", "견본 작품", player: "0.1");
        string staged = FakeProject.AddStory(project, "dune_bazaar", staging: true, game: true);
        string draft = FakeProject.AddStory(project, "new_tale", manuscript: false);
        string motions = FakeProject.AddMotions(project);
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Writer, "Story Director");
        await bench.InstallAsync(session, Stager, "Story Tools");
        await bench.InstallAsync(session, Rigger, "Character Rig");
        await bench.InstallAsync(session, Player, "Player");
        await bench.InstallAsync(session, Assets, "Story Assets");

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                window.OpenProjectFolder(project);

                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.Equal("견본 작품 — 열기 완료", window.StatusText);
                Assert.Equal("견본 작품", window.WorkbenchHead.Lines[0]);
                Assert.DoesNotContain(ProjectRow.ShortPath(project, 72), window.WorkbenchHead.Lines);
                Assert.Contains("플레이어 0.1.0 · 호환", window.WorkbenchHead.Lines);

                Assert.Equal("dune_bazaar", window.ToolRow.Lines[0]);
                CardView second = Assert.Single(window.StoryViews);
                Assert.Equal(new[] { "new_tale", "없음", "대사 필요", "없음" }, second.Lines);
                Assert.Equal(new[] { "비교 재생" }, second.Buttons);
                Assert.False(second.IsEnabled("비교 재생"));

                window.ToolRow.Click("미리보기");
                Assert.Equal("플레이어를 켰다 — dune_bazaar의 처음부터 튼다", window.StatusText);
                Assert.Equal(new[] { "--project", project, "--story", "dune_bazaar" }, bench.Starter.Arguments[0].ToArray());

                window.ToolRow.Click("미리보기");
                Assert.StartsWith("플레이어가 켜지는 중이다", window.StatusText);
                Assert.Single(bench.Starter.Started);

                window.ToolRow.Click("시나리오 편집");
                Assert.Equal("Story Director · 열기 완료 · dune_bazaar", window.StatusText);
                Assert.Equal(new[] { Path.Combine(staged, "dune_bazaar.vnproject.json") }, bench.Starter.Arguments[1].ToArray());
                Assert.Contains(Writer, bench.Starter.Started[1].File);

                window.ToolRow.Click("연출 편집");
                Assert.Equal("Story Tools · 열기 완료 · dune_bazaar", window.StatusText);
                Assert.Equal(new[] { staged }, bench.Starter.Arguments[2].ToArray());
                Assert.Contains(Stager, bench.Starter.Started[2].File);

                second.Open();
                window.ToolRow.Click("시나리오 편집");
                Window create = Assert.Single(window.OwnedWindows);
                Assert.True(create.GetVisualDescendants().OfType<TextBox>().Single().IsReadOnly);
                create.Close(true);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(new[] { "--init-story", draft }, bench.Starter.Arguments[3].ToArray());

                window.ToolRow.Click("모션 편집");
                Assert.Contains("cards.motion-authoring.json", window.StatusText);
                Assert.Equal(new[] { motions }, bench.Starter.Arguments[4].ToArray());
                Assert.Contains(Rigger, bench.Starter.Started[4].File);

                // 툴 줄의 「재료」 — 맡은 툴(Story Assets)에 프로젝트 폴더를 넘긴다.
                window.ToolRow.Click("에셋 관리");
                Assert.Equal("Story Assets · 열기 완료 · 견본 작품", window.StatusText);
                Assert.Equal(new[] { project }, bench.Starter.Arguments[5].ToArray());
                Assert.Contains(Assets, bench.Starter.Started[5].File);

                // 「탐색기에서 보기」 — 프로젝트 폴더를 연다.
                window.WorkbenchHead.Click("탐색기에서 보기");
                Assert.Equal(project, bench.Starter.Opened[^1]);

                RenderShots.Save(window, "workbench-stories");

                // 툴은 길잡이의 「툴」에 있다.
                window.Nav.Click("도구");
                Assert.Equal(Screen.Tools, window.Screen);
                Assert.Equal(5, window.CardViews.Count);

                // 「프로젝트 목록」는 목록으로.
                window.Nav.Click("프로젝트");
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Equal(project, Assert.Single(window.ProjectRows).Tool);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 작업할_이야기와_비교_재생을_구분하고_상단_버튼은_선택을_따른다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, "모래-시장", "모래 시장", player: "0.1");
        string first = FakeProject.AddStory(project, "a_tale", staging: true, game: true);
        string second = FakeProject.AddStory(project, "b_tale", staging: true, game: true);
        FakeProject.AddStory(project, "c_draft", manuscript: false);
        string motions = FakeProject.AddMotions(project);
        string empty = FakeProject.Make(bench.Work, "빈-작품", "빈 작품");
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Writer, "Story Director");
        await bench.InstallAsync(session, Stager, "Story Tools");
        await bench.InstallAsync(session, Rigger, "Character Rig");
        await bench.InstallAsync(session, Player, "Player");
        session.OpenProject(project);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                // 쓰기 · 재료 · 연출 · 몸짓 — 툴의 이름과 깐 판을 작게. 깔리지 않은 툴(재료)은 받으러 가라고 말한다.
                CardView row = window.ToolRow;
                Assert.Equal(new[] { "시나리오 편집", "캐릭터·배경 설정", "연출 편집", "미리보기", "에셋 관리", "모션 편집" }, row.Buttons.ToArray());
                Assert.Equal(
                    new[] { "a_tale", $"{Assets} · 설치 필요", "Character Rig · 0.1.0" },
                    row.Lines.ToArray());

                RenderShots.Save(window, "workbench-tools");

                // 이야기가 여럿 — 처음엔 틀 수 있는 첫 이야기.
                row.Click("연출 편집");
                Assert.Equal("Story Tools · 열기 완료 · a_tale", window.StatusText);
                Assert.Equal(new[] { first }, bench.Starter.Arguments[^1].ToArray());

                row.Click("모션 편집");
                Assert.Equal(new[] { motions }, bench.Starter.Arguments[^1].ToArray());

                // 둘째 이야기에서 연출을 시작하고 첫째를 비교 재생해도 쓰기는 둘째로 이어진다.
                window.StoryViews.Single(v => v.Tool == "b_tale").Open();
                window.ToolRow.Click("연출 편집");
                Assert.Equal(new[] { second }, bench.Starter.Arguments[^1].ToArray());
                window.StoryViews.Single(v => v.Tool == "a_tale").Click("비교 재생");
                Assert.Equal(new[] { "--project", project, "--story", "a_tale" }, bench.Starter.Arguments[^1].ToArray());
                Assert.Equal("b_tale", window.ToolRow.Lines[0]);
                window.ToolRow.Click("시나리오 편집");
                Assert.Equal(new[] { Path.Combine(second, "b_tale.vnproject.json") }, bench.Starter.Arguments[^1].ToArray());
            }
            finally
            {
                window.Close();
            }
        });

        // 다시 켜도 작업하던 이야기를 기억한다 — 그 이야기의 처음부터 튼다.
        File.Delete(Path.Combine(project, PlayerLink.LockFileName));
        bench.Starter.ExitsAtOnce = true;

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                Assert.Equal("b_tale", window.ToolRow.Lines[0]);
                window.ToolRow.Click("미리보기");
                Assert.Equal(new[] { "--project", project, "--story", "b_tale" }, bench.Starter.Arguments[^1].ToArray());

                // 빈 프로젝트에서는 첫 이야기 만들기만 제공한다. 공용 도구는 그대로 쓴다.
                window.OpenProjectFolder(empty);
                Assert.Equal(new[] { "에셋 관리", "모션 편집" }, window.ToolRow.Buttons);
                Assert.Empty(window.StoryViews);
                RenderShots.Save(window, "workbench-empty");
                int started = bench.Starter.Started.Count;
                window.WorkbenchHead.Click("첫 이야기 만들기");
                Window dialog = Assert.Single(window.OwnedWindows);
                Assert.Equal("첫 이야기 만들기", dialog.Title);
                TextBox input = dialog.GetVisualDescendants().OfType<TextBox>().Single();
                Assert.Equal("MainStory", input.Text);
                RenderShots.Save(dialog, "first-story");
                input.Text = "../escape";
                Dispatcher.UIThread.RunJobs();
                Assert.False(dialog.GetVisualDescendants().OfType<Button>().Single(b => b.IsDefault).IsEnabled);
                dialog.Close(false);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(started, bench.Starter.Started.Count);
                window.WorkbenchHead.Click("첫 이야기 만들기");
                Assert.Single(window.OwnedWindows).Close(true);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(new[] { "--create-story", Path.Combine(empty, "stories", "MainStory") }, bench.Starter.Arguments[^1].ToArray());

                window.ToolRow.Click("모션 편집");
                Assert.Equal(new[] { "--project=" + empty }, bench.Starter.Arguments[^1].ToArray());
                Assert.Equal("Character Rig · 열기 완료 · 새 모션 파일을 motions 폴더에 저장하세요", window.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 툴이_깔려_있지_않으면_단추가_까닭을_말한다_플레이어의_판이_낮으면_머리가_알린다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, player: "0.2");
        FakeProject.AddStory(project, "tale", game: true);
        LauncherSession session = bench.Open();

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                window.OpenProjectFolder(project);
                Assert.Contains("플레이어 설치 · 0.2 필요", window.WorkbenchHead.Lines);

                Assert.Empty(window.StoryViews);
                CardView story = window.ToolRow;
                story.Click("미리보기");
                Assert.Contains("플레이어가 설치되지 않았습니다", window.StatusText);

                Assert.False(story.IsEnabled("연출 편집"));

                // 툴 줄의 깔리지 않은 툴은 열지 않고 툴 화면의 그 줄로 간다.
                window.ToolRow.Click("에셋 관리");
                Assert.Equal(Screen.Tools, window.Screen);
                Assert.Equal($"{Assets} — 설치할 도구를 선택하세요.", window.StatusText);
                Assert.Empty(bench.Starter.Started);
            }
            finally
            {
                window.Close();
            }
        });

        await bench.InstallAsync(session, Player, "Player");

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                // 다시 켜면 마지막 작업대다.
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.Equal("지어낸 작품", window.WorkbenchHead.Lines[0]);
                Assert.Contains("플레이어 0.1.0 · 0.2 필요", window.WorkbenchHead.Lines);
                RenderShots.Save(window, "workbench-player-old");
                window.WorkbenchHead.Click("도구 관리에서 확인");
                Assert.Equal(Screen.Tools, window.Screen);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 견본을_열고_새_프로젝트를_만들고_목록에서_오간다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Player, "Player");
        Bundle(bench, "0.1.0", "dune_bazaar");
        string fresh = Path.Combine(bench.Work, "첫-작품");

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                // 고를 폴더가 없다 — 런처 폴더의 samples에 받고 그 작업대로 간다.
                window.ProjectsEmpty!.Click("견본 열기");

                string copy = bench.Paths.SampleProject;
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.StartsWith("견본 작품 — 견본을 열었습니다", window.StatusText);
                Assert.Equal(new[] { "견본 작품", "견본" }, window.WorkbenchHead.Lines.Take(2).ToArray());
                Assert.Equal("dune_bazaar", window.ToolRow.Lines[0]);
                Assert.Empty(window.StoryViews);
                RenderShots.Save(window, "workbench-single");

                window.NewProject(fresh);
                Assert.Equal("첫-작품 — 새 프로젝트를 만들었습니다", window.StatusText);
                Assert.Empty(window.StoryViews);
                Assert.Contains(window.WorkbenchHead.Lines, line => line.StartsWith("아직 이야기가 없습니다"));
                Assert.DoesNotContain("견본", window.WorkbenchHead.Lines);
                Assert.Contains("플레이어 0.1.0 · 호환", window.WorkbenchHead.Lines);

                // 목록 — 마지막에 연 것이 맨 앞. 견본 줄에는 딱지가 붙고, 견본이 목록에 있으면 「견본 열기」는 서지 않는다.
                window.Go(Screen.Projects);
                Assert.Equal(new[] { fresh, copy }, window.ProjectRows.Select(row => row.Tool).ToArray());
                Assert.Equal(new[] { "첫-작품" }, window.ProjectRows[0].Lines.Take(1).ToArray());
                Assert.Equal(new[] { "견본 작품", "견본" }, window.ProjectRows[1].Lines.Take(2).ToArray());
                Assert.DoesNotContain("견본 열기", window.ProjectsHead.Buttons);
                Assert.Contains("0.1 — 맞음", window.ProjectRows[0].Lines);

                RenderShots.Save(window, "projects-two");

                // 줄을 열면 그 작업대로.
                window.ProjectRows[1].Open();
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.Equal("견본 작품", window.WorkbenchHead.Lines[0]);

                // 목록에서 빼도 폴더는 그대로다.
                window.Go(Screen.Projects);
                window.ProjectRows[1].Click("목록에서 빼기 (폴더는 그대로)");
                Assert.Equal(new[] { copy }, window.ProjectRows.Select(row => row.Tool).ToArray());
                Assert.True(Directory.Exists(fresh));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 플레이어가_새_판이면_견본_줄이_새_견본을_알리고_받으면_옛것을_남긴다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Player, "Player");
        Bundle(bench, "0.1.0", "dune_bazaar");
        session.OpenSample();
        File.WriteAllText(Path.Combine(bench.Paths.SampleProject, "고친-것.txt"), "내가 고쳤다");
        await bench.InstallAsync(session, Player, "Player", version: "0.2.0");
        Bundle(bench, "0.2.0", "dune_bazaar", "moon_market");

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            window.Go(Screen.Projects);

            try
            {
                CardView sample = Assert.Single(window.ProjectRows);
                Assert.Contains("새 견본이 있다 — 플레이어 0.2.0의 것. 지금 견본은 지우지 않고 「옛것」으로 남긴다", sample.Lines);
                Assert.Contains("견본 새로 받기", sample.Buttons);

                RenderShots.Save(window, "projects-sample-newer");

                sample.Click("견본 새로 받기");

                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.StartsWith("견본 작품 — 새 견본을 받았다 — 옛 견본은 samples\\sample-project (옛것 ", window.StatusText);
                Assert.Equal("moon_market", Assert.Single(window.StoryViews).Tool);
                Assert.Contains(
                    Directory.GetDirectories(bench.Paths.SamplesDirectory),
                    folder => File.Exists(Path.Combine(folder, "고친-것.txt")));

                window.Go(Screen.Projects);
                Assert.DoesNotContain(window.ProjectRows[0].Lines, line => line.StartsWith("새 견본이 있다"));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 목록은_키보드로_탐색하고_제작_단축키는_처리하지_않는다()
    {
        using Bench bench = new();
        string moon = FakeProject.Make(bench.Work, "moon", "달 시장");
        string sand = FakeProject.Make(bench.Work, "sand", "모래 시장");
        string tale = FakeProject.AddStory(sand, "tale", staging: true, game: true);
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Writer, "Story Director");
        await bench.InstallAsync(session, Stager, "Story Tools");
        await bench.InstallAsync(session, Player, "Player");
        session.OpenProject(sand);
        session.OpenProject(moon);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                Assert.True(window.OnKey(Key.Left, KeyModifiers.Alt));
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Empty(window.StatusText);

                // ↓ ↓ Enter — 둘째 줄(모래 시장)을 연다.
                Assert.True(window.OnKey(Key.Down, KeyModifiers.None));
                Assert.True(window.OnKey(Key.Down, KeyModifiers.None));
                Assert.True(window.OnKey(Key.Enter, KeyModifiers.None));
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.Equal("모래 시장", window.WorkbenchHead.Lines[0]);

                foreach (Key key in new[] { Key.D1, Key.D2, Key.D3, Key.D4, Key.D5, Key.NumPad1, Key.NumPad2, Key.NumPad3, Key.NumPad4, Key.NumPad5, Key.R })
                {
                    Assert.False(window.OnKey(key, KeyModifiers.Control));
                }
                Assert.Empty(bench.Starter.Started);
                window.ToolRow.Click("연출 편집");
                Assert.Equal(new[] { tale }, bench.Starter.Arguments[^1].ToArray());
                window.ToolRow.Click("미리보기");
                Assert.Equal(new[] { "--project", sand, "--story", "tale" }, bench.Starter.Arguments[^1].ToArray());

                // 찾기 — Ctrl+F로 칸에, 글을 치고 Enter면 맞는 첫 줄. Esc는 칸을 비운다.
                window.OnKey(Key.Left, KeyModifiers.Alt);
                Assert.True(window.OnKey(Key.F, KeyModifiers.Control));
                window.ProjectSearch.Text = "달";
                Dispatcher.UIThread.RunJobs();
                Assert.Single(window.ProjectRows);
                Assert.True(window.OnKey(Key.Escape, KeyModifiers.None));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, window.ProjectRows.Count);

                window.ProjectSearch.Text = "달";
                Dispatcher.UIThread.RunJobs();
                window.ProjectSearch.Focus();
                Assert.True(window.OnKey(Key.Enter, KeyModifiers.None));
                Assert.Equal("달 시장", window.WorkbenchHead.Lines[0]);

                Assert.False(window.OnKey(Key.Q, KeyModifiers.Control));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 원고와_저작본을_고르고_내보낸_대사로_연출을_시작한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, "moonlight", "달빛 아래의 약속", player: "0.1");
        FakeProject.AddStory(project, "01. 프롤로그", staging: true, game: true);
        string draft = FakeProject.AddStory(project, "02. 호숫가에서");
        string dialogue = Directory.CreateDirectory(Path.Combine(draft, "exported", "yarn")).FullName;
        File.WriteAllText(Path.Combine(dialogue, "first.yarn"), "title: Start");
        string third = FakeProject.AddStory(project, "03. 오래된 편지");
        string extra = Path.Combine(third, "수정본.vnproject.json");
        File.WriteAllText(extra, "{}");
        FakeProject.AddStory(project, "04. 마지막 열차", manuscript: false);
        FakeProject.AddMotions(project, "idle");
        string wave = FakeProject.AddMotions(project, "wave");
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Writer, "Story Director");
        await bench.InstallAsync(session, Stager, "Story Tools");
        await bench.InstallAsync(session, Rigger, "Character Rig");
        await bench.InstallAsync(session, Player, "Player");
        await bench.InstallAsync(session, Assets, "Story Assets");
        session.OpenProject(project);
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                RenderShots.Save(window, "workbench");
                Assert.Equal(new[] { "시나리오 편집", "캐릭터·배경 설정", "연출 편집", "미리보기" },
                    window.ToolRow.Root.GetVisualDescendants().OfType<Button>()
                        .Where(button => button.Flyout is null).Select(AutomationProperties.GetName));
                window.Nav.Click("도구");
                RenderShots.Save(window, "tools-installed");
                window.Nav.Click("마켓");
                RenderShots.Save(window, "market-empty");
                window.Nav.Click("보관함");
                RenderShots.Save(window, "library-empty");
                window.LibraryHead.Click("프로젝트 편집");
                window.StoryViews.Single(v => v.Tool == "02. 호숫가에서").Open();
                Assert.False(window.ToolRow.IsEnabled("미리보기"));
                Assert.False(window.OnKey(Key.R, KeyModifiers.Control));
                Assert.Empty(bench.Starter.Started);
                window.ToolRow.Click("연출 편집");
                Assert.Equal(new[] { draft }, bench.Starter.Arguments[^1].ToArray());
                window.StoryViews.Single(v => v.Tool == "03. 오래된 편지").Open();
                window.ToolRow.Click("시나리오 편집");
                Assert.Single(bench.Starter.Started);
                Dispatcher.UIThread.RunJobs();
                window.Choices.Click(Path.GetFileName(extra));
                Assert.Equal(new[] { extra }, bench.Starter.Arguments[^1].ToArray());
                window.ToolRow.Click("모션 편집");
                window.Choices.Click(Path.GetFileName(wave));
                Assert.Equal(new[] { wave }, bench.Starter.Arguments[^1].ToArray());
                Assert.Equal("03. 오래된 편지", window.ToolRow.Lines[0]);
                Directory.Delete(third, true);
                HeadlessUi.Pump(window.RefreshAsync());
                Assert.DoesNotContain("시나리오 편집", window.ToolRow.Buttons);
                Assert.DoesNotContain("미리보기", window.ToolRow.Buttons);
                window.StoryViews.Single(v => v.Tool == "02. 호숫가에서").Open();
                window.Width = 820;
                window.Height = 520;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("02. 호숫가에서", window.ToolRow.Lines[0]);
                RenderShots.Save(window, "workbench-compact");
                window.Height = 720;
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(window, "workbench-820");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 이야기_이름이_길어도_실행_버튼_네_개가_한_줄에_들어간다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddStory(project, new string('별', 48), staging: true, game: true);
        FakeProject.AddStory(project, "둘째");
        LauncherSession session = bench.Open();
        session.OpenProject(project);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                foreach (int width in new[] { 1280, 820, 1040 })
                {
                    window.Width = width;
                    Dispatcher.UIThread.RunJobs();
                    Control toolbar = window.ToolRow.Root;
                    Button[] actions = toolbar.GetVisualDescendants().OfType<Button>().ToArray();
                    var picker = Assert.Single(toolbar.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == window.ToolRow.Lines[0]);
                    Assert.Equal(4, actions.Length);
                    Assert.All(actions, button => Assert.True(string.IsNullOrEmpty(AutomationProperties.GetAcceleratorKey(button))));
                    Assert.DoesNotContain(toolbar.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("Ctrl+") == true);
                    double right = picker.TranslatePoint(new Point(picker.Bounds.Width, 0), toolbar)!.Value.X;
                    double top = actions[0].TranslatePoint(default, toolbar)!.Value.Y;
                    foreach (Button button in actions)
                    {
                        Point position = button.TranslatePoint(default, toolbar)!.Value;
                        Assert.Equal(top, position.Y);
                        Assert.True(button.Bounds.Width > 0 && right <= position.X);
                        right = position.X + button.Bounds.Width;
                    }
                    Assert.True(right <= toolbar.Bounds.Width, $"창 너비 {width}, 버튼 끝 {right}, 도구 모음 너비 {toolbar.Bounds.Width}");
                    if (width == 1040)
                    {
                        RenderShots.Save(window, "workbench-1040");
                    }
                }
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 긴_목록에서_선택과_새로_고침은_스크롤_위치를_유지한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, "long", new string('별', 90), player: "0.2");
        for (int i = 0; i < 24; i++)
        {
            FakeProject.AddStory(project, $"{i:00}_" + new string('빛', 32));
        }
        LauncherSession session = bench.Open();
        session.OpenProject(project);
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false) { Width = 820, Height = 520 };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(window, "workbench-long");
                var scroll = window.StoryViews[0].Root.FindAncestorOfType<Avalonia.Controls.ScrollViewer>()!;
                scroll.Offset = new Avalonia.Vector(0, 520);
                Dispatcher.UIThread.RunJobs();
                string chosen = window.StoryViews[10].Tool;
                window.StoryViews[10].Open();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(520, window.StoryViews[10].Root.FindAncestorOfType<Avalonia.Controls.ScrollViewer>()!.Offset.Y);
                HeadlessUi.Pump(window.RefreshAsync());
                Assert.Equal(520, window.StoryViews[10].Root.FindAncestorOfType<Avalonia.Controls.ScrollViewer>()!.Offset.Y);
                Assert.Equal(chosen, window.ToolRow.Lines[0]);
                Assert.DoesNotContain(window.StoryViews, v => v.Tool == chosen);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task 좁은_창은_툴_줄의_작은_글을_숨기고_창의_자리와_크기를_기억한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, "sand", "모래 시장");
        FakeProject.AddStory(project, "tale", game: true);
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Player, "Player");
        session.OpenProject(project);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();

            try
            {
                Assert.False(window.IsNarrow);
                Assert.True(window.ToolSubsVisible);

                window.Width = 860;
                Dispatcher.UIThread.RunJobs();
                Assert.True(window.IsNarrow);
                Assert.False(window.ToolSubsVisible);
                Assert.Equal(new[] { "시나리오 편집", "캐릭터·배경 설정", "연출 편집", "미리보기", "에셋 관리", "모션 편집" }, window.ToolRow.Buttons.ToArray());
                RenderShots.Save(window, "workbench-narrow");

                window.Width = 1200;
                window.Height = 700;
                Dispatcher.UIThread.RunJobs();
                Assert.True(window.ToolSubsVisible);
            }
            finally
            {
                window.Close();
            }
        });

        // 닫을 때의 크기를 기억한다 — 다음 창은 그 크기로 뜬다.
        Assert.Equal(1200, session.Window!.Width);
        Assert.Equal(700, session.Window.Height);
        Assert.False(session.Window.Maximized);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);

            try
            {
                Assert.Equal(1200, window.Width);
                Assert.Equal(700, window.Height);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 안내서는_단축키의_표를_모두_적는다()
    {
        string guide = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "GUIDE.md"));

        foreach (Shortcut shortcut in MainWindow.Shortcuts)
        {
            Assert.Contains($"| {shortcut.Keys} | {shortcut.Does} | {shortcut.Where} |", guide);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task 첫_이야기는_설치한_뒤_같은_작품에서_바로_열고_중복은_거부한다(bool upgrade)
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, "작품 하나", "작품");
        LauncherSession session = bench.Open();
        session.OpenProject(project);
        if (upgrade)
        {
            Fake.Release(bench.Source, Writer, "0.9.0", Fake.Manifest(Writer, "0.9.0"));
            await session.RefreshAsync(CancellationToken.None);
            Assert.True((await session.InstallAsync(Writer, null, CancellationToken.None)).Ok);
            Assert.False(session.SupportsStoryCreation(Writer));
        }
        string manifest = Fake.Manifest(Writer, "1.0.0").Replace("\"formats\"", "\"capabilities\": [\"create-story/1\"], \"formats\"");
        Fake.Release(bench.Source, Writer, "1.0.0", manifest);
        await session.RefreshAsync(CancellationToken.None);
        Assert.False(session.CreateStory(project, "MainStory").Ok);
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.WorkbenchHead.Click("첫 이야기 만들기");
                Window dialog = Assert.Single(window.OwnedWindows);
                Assert.Contains(dialog.GetVisualDescendants().OfType<Button>(), b => b.Content as string == (upgrade ? "업데이트 후 열기" : "설치 후 열기"));
                dialog.Close(true);
                for (int i = 0; i < 500 && bench.Starter.Started.Count == 0; i++)
                {
                    Dispatcher.UIThread.RunJobs();
                    Thread.Sleep(10);
                }
                Assert.Equal(new[] { "--create-story", Path.Combine(project, "stories", "MainStory") }, Assert.Single(bench.Starter.Arguments).ToArray());
                Assert.Equal(Screen.Workbench, window.Screen);
                window.SelectCreatedStory();
                Assert.Null(session.Workbench()!.Current);
                FakeProject.AddStory(project, "A");
                FakeProject.AddStory(project, "MainStory");
                window.SelectCreatedStory();
                Assert.Equal("MainStory", bench.Open().Workbench()!.Current?.Name);
                Assert.True(session.SelectStory(project, "A"));
                window.SelectCreatedStory();
                Assert.Equal("A", session.Workbench()!.Current?.Name);
                foreach (string bad in new[] { "mainstory", "MainStory", "", "CON", "a/b", "..", "A B" })
                {
                    Assert.False(session.CreateStory(project, bad).Ok);
                }
                Assert.Single(bench.Starter.Started);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static string RepoRoot()
    {
        for (DirectoryInfo? d = new(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "KedLauncher.sln")))
            {
                return d.FullName;
            }
        }

        throw new InvalidOperationException("저장소 루트를 찾지 못했다.");
    }

    // 깐 플레이어의 묶음에 든 견본 — 그 판의 폴더 바로 아래.
    private static void Bundle(Bench bench, string version, params string[] stories)
    {
        Assert.True(ToolVersion.TryParse(version, out ToolVersion parsed));
        string bundled = FakeProject.Make(bench.Paths.VersionDirectory(Player, parsed), LauncherSession.SampleFolderName, "견본 작품", player: "0.1");

        foreach (string story in stories)
        {
            FakeProject.AddStory(bundled, story, staging: true, game: true);
        }
    }

    private sealed class Bench : IDisposable
    {
        private readonly TempFolder _temp = new();

        public Bench()
        {
            Source = _temp.Sub("source");
            Work = _temp.Sub("work");
            Paths = new LauncherPaths(_temp.Sub("launcher"));
        }

        public string Source { get; }

        /// <summary>프로젝트를 두는 곳 — 런처 폴더 밖.</summary>
        public string Work { get; }

        public LauncherPaths Paths { get; }

        public FakeStarter Starter { get; } = new();

        public LauncherSession Open()
            => new(
                Paths,
                new ToolsFile(
                    "fake-owner",
                    [Writer, Stager, Rigger, Player, Assets],
                    Roles: new Dictionary<string, string>
                    {
                        [ToolsFile.WriterRole] = Writer,
                        [ToolsFile.StagerRole] = Stager,
                        [ToolsFile.RiggerRole] = Rigger,
                        [ToolsFile.PlayerRole] = Player,
                        [ToolsFile.AssetsRole] = Assets,
                    }),
                new FolderReleaseSource(Source),
                Starter,
                new ToolVersion(0, 2, 0));

        /// <summary>지어낸 릴리스를 내고 깐다.</summary>
        public async Task InstallAsync(LauncherSession session, string tool, string name, string version = "0.1.0")
        {
            string manifest = Fake.Manifest(tool, version, name, commit: null);
            if (tool == Writer)
            {
                manifest = manifest.Replace("\"formats\"", "\"capabilities\": [\"create-story/1\"], \"formats\"");
            }
            Fake.Release(Source, tool, version, manifest);
            await session.RefreshAsync(CancellationToken.None);
            Assert.True((await session.InstallAsync(tool, null, CancellationToken.None)).Ok);
        }

        public void Dispose() => _temp.Dispose();
    }
}
