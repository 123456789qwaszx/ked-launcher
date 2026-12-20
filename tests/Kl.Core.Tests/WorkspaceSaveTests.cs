using System.Text.Json;

namespace Kl.Core.Tests;

public class WorkspaceSaveTests
{
    [Fact]
    public void OnlyAHeldDryRunCanOfferBackup()
    {
        JsonElement Plan(bool dryRun, string name) => JsonSerializer.SerializeToElement(new
        {
            dryRun, errors = Array.Empty<string>(), notes = Array.Empty<string>(),
            files = new[] { new { change = "held", name } }
        });
        Assert.Equal(["opening.yarn"], LauncherSession.InspectComposition(Plan(true,"opening.yarn"),true,1).Conflicts);
        Assert.Throws<InvalidDataException>(() => LauncherSession.InspectComposition(Plan(false,"a.yarn"),false,1));
        Assert.Throws<InvalidDataException>(() => LauncherSession.InspectComposition(Plan(true,"dir/a.yarn"),true,1));
        Assert.Throws<InvalidDataException>(() => LauncherSession.InspectComposition(Plan(true,"a.json"),true,1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovedBeatsRequireManualReview(bool dryRun)
    {
        var data = JsonSerializer.SerializeToElement(new
        {
            dryRun, errors = Array.Empty<string>(), files = Array.Empty<string>(),
            notes = new[] { new { beatsMoved = true, kind = "review", line = "a" } }
        });
        Assert.Throws<InvalidDataException>(() => LauncherSession.InspectComposition(data,dryRun,0));
    }
}
