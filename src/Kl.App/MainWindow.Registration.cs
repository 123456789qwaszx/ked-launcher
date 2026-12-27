using Avalonia.Controls;

namespace Kl.App;

public sealed partial class MainWindow
{
    private Button RegistrationButton(CardView head)
    {
        var button = head.AddButton("파일 가져오기", () => OpenRegistration(), ButtonKind.Primary);
        button.IsEnabled = !_libraryBusy && !_assembling;
        return button;
    }

    private Control AcceptContent(Control page)
    {
        ContentRegistration.EnableDrop(page, files =>
        {
            if (files.Count == 1 && files[0].EndsWith(".kedpack", StringComparison.OrdinalIgnoreCase)) OpenPackage(files[0]);
            else if (files.Count > 0) OpenFiles(files);
        });
        return page;
    }

    internal void OpenRegistration(string? path = null) => OpenFiles(path == null ? [] : [path]);

    internal async void OpenFiles(IReadOnlyList<string> files, Kl.Core.ContentUnit? suggestion = null)
    {
        if (_libraryBusy || _assembling || OwnedWindows.OfType<ContentRegistration>().Any()) return;
        var resources = _screen == Screen.ProjectResources;
        var dialog = new ContentRegistration(_session!, resources && _resourceTab != ResourceTab.Library, suggestion)
        {
            Started = task => LibraryTask = task,
        };
        if (files.Count > 0) dialog.SelectFiles(files);
        else if (resources) dialog.Opened += (_, _) => dialog.Pick();
        await dialog.ShowDialog(this);
        if (dialog.Notice is not { } notice) return;
        SetStatus(notice);
        if (resources && _screen == Screen.ProjectResources)
        {
            if (dialog.Copied && suggestion != null) ChangeResourceTab(ResourceTab.Missing);
            else ChangeResourceTab(dialog.Copied ? ResourceTab.Project : ResourceTab.Library);
            Rebuild();
            return;
        }
        if (!dialog.Copied) SelectSource();
        _libraryFailed = dialog.Incomplete;
        _libraryNotice = notice;
        Go(Screen.Library);
    }
}
