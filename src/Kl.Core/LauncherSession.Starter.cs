namespace Kl.Core;

public sealed partial class LauncherSession
{
    public InstalledTemplate[] ProjectTemplates() => TemplateList()
        .Select(entry => entry.Package).OfType<InstalledTemplate>().ToArray();
}
