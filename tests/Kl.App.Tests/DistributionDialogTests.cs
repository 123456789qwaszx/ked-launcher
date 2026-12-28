using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void 선택_배정과_ZIP_저장_조건을_구분하고_같은_작품의_리소스를_연다()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var template = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var project = session.CreateTemplateProject(template, bench.Work, "푸른 항구").Project!;
        // 테스트용 Classic에는 화자와 장면이 없어 미배정 상태를 확인할 배역을 한 명 만든다.
        var manuscript = project.Story!.Manuscript!;
        var story = JsonNode.Parse(File.ReadAllBytes(manuscript))!;
        story["speakers"] = JsonNode.Parse("""[{"name":"하린","characterId":"harin"}]""");
        File.WriteAllText(manuscript, story.ToJsonString());
        session.OpenProject(project.Folder);
        var export = Directory.CreateDirectory(Path.Combine(bench.Paths.Root, "export"));
        File.WriteAllText(Path.Combine(export.FullName, "KedStart.exe"), "start");

        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, refreshOnOpen: false);
            window.Show();
            try
            {
                window.ProjectDetails.Click("검사 및 배포…");
                var dialog = Assert.IsType<DistributionDialog>(window.Distribution);
                HeadlessUi.Pump(dialog.Operation);
                Assert.Contains(dialog.ProjectActions.Lines, line => line.Contains("배정은 선택 사항"));
                Assert.Contains(dialog.ProjectActions.Lines, line => line.Contains("배역 · 하린") && line.Contains("미배정"));
                Assert.DoesNotContain(dialog.ProjectActions.Lines, line => line.Contains("배정 0 /") || line.Contains("초안 없음"));
                Assert.DoesNotContain("자료 가져오기", dialog.ProjectActions.Buttons);
                RenderShots.Save(dialog, "inspection-optional");

                dialog.ProjectActions.Click("Windows ZIP 배포…");
                HeadlessUi.Pump(dialog.Operation);
                Assert.Contains(dialog.Actions.Lines, line => line.Contains("저장 전 확인 필요"));
                Assert.False(dialog.Actions.IsEnabled("ZIP 저장 위치…"));
                var title = dialog.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "ExportTitle");
                title.Text = "";
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(dialog.Actions.Lines, line => line.Contains("이름을 입력하세요"));
                title.Text = "배포본";
                dialog.Actions.Click("프로젝트 검사");
                HeadlessUi.Pump(dialog.Operation);
                dialog.ProjectActions.Click("프로젝트 리소스");
                Dispatcher.UIThread.RunJobs();
                HeadlessUi.Pump(window.LoadingResources);
                Assert.Equal(Screen.ProjectResources, window.Screen);
                Assert.Contains(project.Name, window.ResourceHead.Lines);
            }
            finally { window.Close(); }
        });
    }
}
