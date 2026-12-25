namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StarterAndSampleGetFreshProjectIdentity(bool sample)
    {
        var package = Install(classic);
        var first = Create(package, "첫 작품", sample);
        var second = Create(package, "둘째 작품", sample);
        Assert.NotEqual(first.ProjectId, second.ProjectId);
        Assert.Equal(first.Template, second.Template);
        Assert.Equal(package.Fingerprint, second.Template.Fingerprint);
        Assert.NotNull(first.Story?.Manuscript);
        Assert.False(File.Exists(Path.Combine(first.Folder, "ked-player.json")));
        Assert.False(File.Exists(Path.Combine(first.Folder, "ked-template.required")));
        Assert.NotNull(session.CreateTemplateProject(package, temp.Root, "첫 작품").Problem);
        Assert.NotNull(session.CreateTemplateProject(package, first.Folder, "중첩").Problem);
        Assert.NotNull(session.CreateTemplateProject(package, temp.Root, "../escape").Problem);
        Assert.Equal(first.ProjectId, KedProject.Read(first.Folder).Project!.ProjectId);
    }
}
