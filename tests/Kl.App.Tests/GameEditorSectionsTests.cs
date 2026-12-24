using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void BuiltInEditorsPreserveDraftAndReopenWithoutInstallingOrPlaying()
    {
        using Bench bench = new();
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 9, 0));
        HeadlessUi.Run(() =>
        {
            var library = new MainWindow(session, null, false);
            library.Show();
            void Capture(Window win, string name)
            {
                if (!RenderShots.Enabled) return;
                HeadlessUi.Pump(Task.Delay(140));
                RenderShots.Save(win, name);
            }
            library.Nav.Click("템플릿");
            Capture(library, "01-templates");
            library.TemplateRows[0].Open();
            library.TemplateHead.Click("체험하기");
            library.TemplateHead.Click("화면 편집 연습…");
            var classic = library.OwnedWindows.Single();
            Capture(classic, "02-classic");
            Assert.DoesNotContain(classic.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "새 회차 규칙");
            classic.Close();
            library.TemplateHead.Click("Cycle 체험 비교");
            library.TemplateHead.Click("화면 편집 연습…");
            var w = library.OwnedWindows.Single();
            var editor = Assert.IsType<GameEditorPage>(w.Content);
            TextBox Box(string name) => editor.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "Dialogue" + name);
            Capture(w, "03-cycle");
            var size = Box("Size");
            size.Text = "31";
            ClickTemplate(w, "날짜 표시");
            Assert.False(size.IsEffectivelyVisible);
            var date = Box("Date");
            HeadlessUi.Pump(Task.Delay(55));
            var viewport = editor.GetVisualDescendants().OfType<Canvas>().Single(c => c.Name == "DialogueViewport");
            double scale = Math.Min((viewport.Bounds.Width - 32) / 1600, (viewport.Bounds.Height - 32) / 900);
            var origin = viewport.TranslatePoint(new Rect(viewport.Bounds.Size).Center + new Vector((214 - 800) * scale, (61 - 450) * scale), w)!.Value;
            var moved = origin + new Vector(72 * scale, 72 * scale);
            w.MouseDown(origin, MouseButton.Left);
            w.MouseMove(moved);
            w.MouseUp(moved, MouseButton.Left);
            Assert.InRange(int.Parse(date.Text!), 110, 114);
            date.Text = "112";
            ClickTemplate(w, "새 회차 규칙");
            Assert.False(date.IsEffectivelyVisible);
            var rule = Box("Rule");
            rule.Text = "3";
            ClickTemplate(w, "저장");
            Assert.True(editor.Unsaved);
            Assert.Null(session.OpenExample("Cycle").Draft.Current.InitialRapport);
            rule.Text = "2";
            ClickTemplate(w, "날짜 표시");
            Assert.Equal("112", date.Text);
            w.Width = 1008;
            w.Height = 620;
            Capture(w, "04-date");
            ClickTemplate(w, "새 회차 규칙");
            Assert.Equal("2", rule.Text);
            ClickTemplate(w, "실행 취소");
            Assert.Equal("0", rule.Text);
            ClickTemplate(w, "다시 실행");
            ClickTemplate(w, "저장");
            Assert.False(editor.Unsaved);
            Capture(w, "05-rules");
            w.Close();
            library.Close();
        });
        var saved = session.OpenExample("Cycle").Draft.Saved;
        Assert.Equal(new DialogueValues(Size: 31, DateTop: 112, InitialRapport: 2), saved);
        Assert.Equal(new DialogueValues(), session.OpenExample("Classic").Draft.Saved);
        Assert.Empty(session.TemplateList());
        Assert.Empty(bench.Starter.Started);
    }
}
