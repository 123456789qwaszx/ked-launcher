namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstTitleRequiresDirectLaunchAndIsOfferedOnce(bool manage)
    {
        Install(classic);
        var chosen = Install(cycle);
        TemplateFixture.First(paths, chosen);
        Assert.Equal(StartAction.NewProject, session.Startup().Action);
        Assert.False(File.Exists(paths.StateFile));
        var plan = session.BeginStartup(manage);
        Assert.Equal(manage ? StartAction.NewProject : StartAction.PlaySample, plan.Action);
        Assert.Equal(manage ? null : chosen.Fingerprint, plan.Game?.Fingerprint);
        Assert.Equal(StartAction.NewProject, session.BeginStartup(false).Action);
        Assert.Equal(StartAction.NewProject, NewSession().BeginStartup(false).Action);
        Assert.Empty(session.RecentProjects);
        Assert.False(Directory.Exists(paths.SamplesDirectory));
        Assert.Empty(starter.Started);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("version")]
    [InlineData("fingerprint")]
    [InlineData("opt-out")]
    [InlineData("invalid")]
    [InlineData("extra")]
    [InlineData("none")]
    public void NeverInfersDefaultFromInstalledOrderOrInvalidConfig(string problem)
    {
        var game = Install(classic);
        string file = TemplateFixture.First(paths, game, problem != "opt-out");
        string json = File.ReadAllText(file);
        if (problem == "none") File.Delete(file);
        else File.WriteAllText(file, problem switch
        {
            "id" => json.Replace(game.Manifest.TemplateId, "ked-template-cycle"),
            "version" => json.Replace(game.Manifest.Version, "1.0.1"),
            "fingerprint" => json.Replace(game.Fingerprint, new string('0', 64)),
            "invalid" => "{",
            "extra" => json[..^1] + ",\"executable\":\"Player.exe\"}",
            _ => json
        });
        Assert.Equal(StartAction.NewProject, session.BeginStartup(false).Action);
        Assert.Empty(starter.Arguments);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("""{"format":"ked-launcher-state/1","picked":{},"projects":[null]}""")]
    public void BrokenStateIsNeverAFirstRunAndWindowPlacementCannotOverwriteIt(string json)
    {
        TemplateFixture.First(paths, Install(classic));
        File.WriteAllText(paths.StateFile, json);
        var opened = NewSession();
        Assert.Equal(StartAction.RecoverState, opened.BeginStartup(false).Action);
        opened.RememberWindow(new(0, 0, 800, 600, false));
        Assert.Equal(json, File.ReadAllText(paths.StateFile));
        Assert.Empty(starter.Started);
    }

    [Fact]
    public void SampleHistoryBlocksFirstRunEvenWithoutState()
    {
        TemplateFixture.First(paths, Install(classic));
        string draft = Path.Combine(temp.Sub("launcher/samples/previous"), "draft.txt");
        File.WriteAllText(draft, "edit");
        Assert.Equal(StartAction.NewProject, session.BeginStartup(false).Action);
        Assert.Equal("edit", File.ReadAllText(draft));
        Assert.Empty(starter.Started);
    }

    [Fact]
    public void ProjectThenRepairThenRelocationTakePrecedenceOverAnySample()
    {
        var original = Install(classic);
        TemplateFixture.First(paths, Install(cycle));
        var project = Create(original);
        Assert.Equal(StartAction.OpenProject, NewSession().BeginStartup(false).Action);
        Assert.Null(session.RemoveTemplate(original.Manifest.TemplateId, original.Manifest.Version));
        Assert.Equal(StartAction.RepairProject, NewSession().BeginStartup(false).Action);
        Directory.Move(project.Folder, project.Folder + "-moved");
        var next = NewSession();
        Assert.Equal(StartAction.FindProject, next.BeginStartup(false).Action);
        Assert.Equal(project.Folder, Assert.Single(next.RecentProjects));
        Assert.Empty(starter.Arguments);
    }

    [Fact]
    public void DisplayUsesOnlyHealthyCandidatesAndRejectsStaleCopies()
    {
        Assert.Equal(StartAction.NewProject, session.Startup().Action);
        var good = Install(classic);
        var bad = Install(cycle);
        string folder = Path.Combine(paths.Root, "templates", bad.Manifest.TemplateId, bad.Manifest.Version);
        File.Delete(Manifest(folder));
        var list = session.TemplateList();
        Assert.Same(list, session.TemplateList(refresh: false));
        Assert.Equal(2, list.Count);
        Assert.Equal(StartAction.NewProject, session.Startup().Action);
        Assert.True(CatalogTemplate.From(list).Single(t => t.Id == CatalogTemplate.Cycle).NeedsRepair);
        string exe = Path.Combine(paths.Root, "templates", good.Manifest.TemplateId, good.Manifest.Version, good.Manifest.Executable);
        File.AppendAllText(exe, "changed");
        Assert.False(session.PlayTemplateSample(good).Ok);
        Assert.Equal(StartAction.RepairInstall, session.Startup().Action);
        Assert.Null(session.CreateTemplateProject(good, temp.Root, "변경됨").Project);
        Assert.Empty(starter.Started);
        Assert.Null(session.RemoveTemplate(good.Manifest.TemplateId, good.Manifest.Version));
        Assert.Equal(StartAction.RepairInstall, session.Startup().Action);
        Assert.Null(session.RemoveTemplate(bad.Manifest.TemplateId, bad.Manifest.Version));
        Assert.Equal(StartAction.NewProject, session.Startup().Action);
    }
}
