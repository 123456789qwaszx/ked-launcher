namespace Kl.App;

public sealed partial class MainWindow
{
    private async void OpenExample(string family)
    {
        if (_session != null) SetStatus(await _session.EditTemplateAsync(family, null));
    }
}
