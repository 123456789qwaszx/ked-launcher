namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [EditorFact]
    public async Task InstalledEditorReturnsSavedMargin()
    {
        var root = Environment.GetEnvironmentVariable("KED_TE_INTERACTIVE")!;
        var live = new LauncherSession(new(root), new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(temp.Root), starter, new(0, 9, 1));
        Assert.Empty(live.TemplateList());
        Assert.Empty(live.UserTemplates());
        TemplateFixture.EnableEditor(classic);
        var game = live.InstallTemplate(classic);
        Assert.Null(game.Problem);
        var item = live.CreateUserTemplate(game.Package!, "여름 검증 " + Guid.NewGuid().ToString("N")[..6]);
        var result = await live.EditTemplateAsync("Classic", item);
        Assert.Equal("편집본을 저장했습니다.", result);
        Assert.NotNull(live.OpenUserTemplate(item).Draft.Saved.Bottom);
        Assert.Empty(live.Releases(item));
    }
}

public sealed class EditorFactAttribute : FactAttribute
{
    public EditorFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("KED_TE_INTERACTIVE") == null)
            Skip = "Requires an isolated Launcher root with the editor installed. Change margin, save and close.";
    }
}
