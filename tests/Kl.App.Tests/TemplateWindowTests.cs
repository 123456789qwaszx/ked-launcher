using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Theory]
    [InlineData("classic", false)]
    [InlineData("cycle", true)]
    public void TemplatesFromConfigurationImportAndOpenAnIndependentCopy(string game, bool sample)
    {
        using Bench bench = new();
        using TempFolder temp = new();
        string path = TemplateFixture.Package(temp, game);
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 8, 2));
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "게임 구성");
                var manager = Assert.IsType<MainWindow>(bar.Manager);
                static void Click(Window window, string name) => window.GetVisualDescendants().OfType<Button>()
                    .Single(b => b.Content as string == name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Click(manager, "게임 템플릿");
                var dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                HeadlessUi.Pump(dialog.Import(path));
                dialog.Width = sample ? 420 : 640;
                string title = sample ? "오늘의 선택" : "여름의 끝";
                var fields = dialog.GetVisualDescendants().OfType<TextBox>();
                fields.Single(b => b.Name == "WorkName").Text = title;
                fields.Single(b => b.Name == "ParentFolder").Text = bench.Work;
                HeadlessUi.Pump(Task.Delay(80));
                RenderShots.Save(dialog, sample ? "templates-narrow" : "templates");
                Click(dialog, sample ? "견본 사본 만들기" : "새 작품 만들기");
                for (int i = 0; i < 100 && manager.Templates != null; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(manager.Templates);
                Assert.Equal(title, session.Project()!.Project!.Name);
                Assert.Equal(game, session.Workbench()!.Current!.Name);
                Assert.Contains("studioHome", Assert.Single(bench.Starter.Arguments));
                Assert.Equal(!sample, manager.ToolRow.IsEnabled("미리보기"));
                HeadlessUi.Pump(Task.Delay(350));
                RenderShots.Save(manager, "work-" + game);
                manager.Close();
                HeadlessUi.Pump(Task.Delay(60));
                CheckTemplate(bar, sample ? "Cycle" : "Classic", Look.Ok);
                RenderShots.Save(bar, "toolbar-" + game);
            }
            finally { bar.Manager?.Templates?.Close(); bar.Close(); }
        });
    }
}
