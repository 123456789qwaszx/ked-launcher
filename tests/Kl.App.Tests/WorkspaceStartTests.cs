using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartupOpensStudioAndStartsTheSelectedGameOnce(bool explicitWorkspace)
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player, "Player");
        Bundle(bench, "0.1.0", "day");
        Assert.Null(session.OpenSample().Problem);
        HeadlessUi.Run(() =>
        {
            var bar = Assert.IsType<CompanionWindow>(WorkspaceStart.CreateWindow(
                explicitWorkspace ? ["--workspace"] : [], bench.Open(), null));
            bar.Show();
            try
            {
                Assert.Null(bar.Manager);
                Assert.Equal(["--project", bench.Paths.SampleProject], Assert.Single(bench.Starter.Arguments));
                CheckTemplate(bar, "정통 비주얼 노벨", Look.Ok);
                if (!explicitWorkspace) RenderShots.Save(bar, "startup");
            }
            finally { bar.Close(); }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StartupWithoutProjectOpensManagerOnlyWhenRequested(bool manage)
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var bar = Assert.IsType<CompanionWindow>(WorkspaceStart.CreateWindow(
                manage ? ["--manage"] : [], bench.Open(), null));
            bar.Show();
            try
            {
                Assert.Equal(manage, bar.Manager?.IsVisible == true);
                Assert.Empty(bench.Starter.Started);
                CheckTemplate(bar, "플레이할 게임이 없습니다", CompanionWindow.TemplateWarning, "게임 가져오기");
                if (!manage) RenderShots.Save(bar, "startup-empty");
            }
            finally { bar.Close(); }
        });
    }

    [Fact]
    public void StartupHonorsExplicitClassicMode()
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var window = WorkspaceStart.CreateWindow(["--classic"], bench.Open(), null);
            try { Assert.IsType<MainWindow>(window); }
            finally { window.Close(); }
        });
    }
}
