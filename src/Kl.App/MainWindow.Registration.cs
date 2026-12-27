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

    internal async void OpenFiles(IReadOnlyList<string> files)
    {
        if (_libraryBusy || _assembling || OwnedWindows.OfType<ContentRegistration>().Any()) return;
        var dialog = new ContentRegistration(_session!)
        {
            Started = task => LibraryTask = task,
        };
        if (files.Count > 0) dialog.SelectFiles(files);
        await dialog.ShowDialog(this);
        if (dialog.Notice is not { } notice) return;
        SetStatus(notice);
        if (!dialog.Copied) SelectSource();
        _libraryFailed = dialog.Incomplete;
        _libraryNotice = notice;
        Go(Screen.Library);
    }
}
