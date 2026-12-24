using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void GameEditorFromProjectEditsWithPointerAndKeysAndKeepsStory()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var path = TemplateFixture.Package(temp, "classic");
        TemplateFixture.EnableEditor(path);
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 8, 2));
        var item = session.InstallTemplate(path);
        Assert.Null(item.Problem);
        var project = session.CreateTemplateProject(item.Package!, bench.Work, "작품").Project!;
        session.OpenProject(project.Folder);
        Assert.True(session.SelectStory(project.Folder, "classic"));
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { Width = 1280, Height = 800 };
            w.Show();
            Assert.DoesNotContain("화면 설정…", w.ProjectDetails.Buttons);
            w.OpenEditor(project, session.SelectedPlayer(project));
            Dispatcher.UIThread.RunJobs();
            var editor = Assert.IsType<GameEditorPage>(w.Editor);
            TextBox Box(string name) => editor.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == name);
            var margin = Box("DialogueBottom");
            var font = Box("DialogueSize");
            void Press(Key key, PhysicalKey physical, RawInputModifiers mods = RawInputModifiers.None)
            {
                w.KeyPress(key, mods, physical, null);
                w.KeyRelease(key, mods, physical, null);
                Dispatcher.UIThread.RunJobs();
            }
            Assert.Equal("46", margin.Text);
            margin.Focus();
            margin.Text = "";
            Press(Key.S, PhysicalKey.S, RawInputModifiers.Control);
            Assert.False(File.Exists(Path.Combine(project.Folder, "game/ui/overrides.json")));
            margin.Text = "75";
            Press(Key.Enter, PhysicalKey.Enter);
            Assert.Equal("75", margin.Text);
            Assert.True(editor.Unsaved);
            ClickTemplate(w, "게임에서 확인");
            ClickTemplate(w.OwnedWindows.Single(), "취소");
            Assert.True(editor.Unsaved);
            Assert.Empty(bench.Starter.Started);
            Assert.False(File.Exists(Path.Combine(project.Folder, "game/ui/overrides.json")));
            Assert.False(TemplateButton(w, "대사 미리보기").IsVisible);
            ClickTemplate(w, "기본값 비교");
            Assert.Equal("46", margin.Text);
            Assert.False(font.IsEffectivelyEnabled);
            ClickTemplate(w, "수정본 보기");
            Assert.Equal("75", margin.Text);
            w.Width = 1008;
            w.Height = 620;
            HeadlessUi.Pump(Task.Delay(40));
            var port = editor.GetVisualDescendants().OfType<Canvas>().Single(c => c.Name == "DialogueViewport");
            var scale = Math.Min((port.Bounds.Width - 32) / 1600, (port.Bounds.Height - 32) / 900);
            var p = port.TranslatePoint(new Rect(port.Bounds.Size).Center + new Vector(0, (690 - 75 - 450 + 20) * scale), w)!.Value;
            var q = p - new Vector(5, 20);
            w.MouseDown(p, MouseButton.Left);
            w.MouseMove(q);
            Assert.Equal((75 + Math.Round(20 / scale)).ToString(), margin.Text);
            Press(Key.Escape, PhysicalKey.Escape);
            w.MouseUp(q, MouseButton.Left);
            Assert.Equal("75", margin.Text);
            w.MouseDown(p, MouseButton.Left);
            w.MouseMove(q);
            w.MouseUp(q, MouseButton.Left);
            Assert.NotEqual("75", margin.Text);
            Press(Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Equal("75", margin.Text);
            font.Focus();
            font.Text = "35";
            Press(Key.Enter, PhysicalKey.Enter);
            editor.SetPicture(null);
            editor.SetPicture(Path.Combine(TemplateFixture.Dialogue, "Editor/dialogue.json"));
            editor.SetPicture(Directory.GetFiles(Path.Combine(TemplateFixture.Dialogue, "all/game/ui/images")).Single());
            var restore = editor.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "글자 크기 복원");
            restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("27", font.Text);
            Press(Key.S, PhysicalKey.S, RawInputModifiers.Control);
            Assert.False(editor.Unsaved);
            var saved = session.OpenDialogue(project, session.SelectedPlayer(project)).Document!.Draft.Saved;
            Assert.Equal(75, saved.Bottom);
            Assert.NotNull(saved.Image);
            Assert.Null(saved.Size);
            var views = editor.GetVisualDescendants().OfType<ComboBox>();
            var sample = views.Single(c => c.Name == "DialogueSample");
            sample.SelectedIndex = 1;
            views.Single(c => c.Name == "DialogueAspect").SelectedIndex = 1;
            ClickTemplate(w, "100%");
            sample.SelectedIndex = 2;
            ClickTemplate(w, "맞춤");
            Assert.False(editor.Unsaved);
            margin.Focus();
            margin.Text = "93";
            editor.Focus();
            ClickTemplate(w, "‹  프로젝트");
            ClickTemplate(w.OwnedWindows.Single(), "취소");
            Assert.True(editor.Unsaved);
            Assert.Equal("93", margin.Text);
            ClickTemplate(w, "‹  프로젝트");
            ClickTemplate(w.OwnedWindows.Single(), "저장 안 함");
            Assert.Equal(75, session.OpenDialogue(project, session.SelectedPlayer(project)).Document!.Draft.Saved.Bottom);
            Assert.Null(w.Editor);
            Assert.Equal("classic", session.Workbench()!.Current!.Name);
            Assert.DoesNotContain("화면 설정", w.WorkbenchHead.Buttons);
            w.Close();
        });
    }
}
