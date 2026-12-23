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
            if (files.Count != 1) { SetStatus("그림, 소리 또는 원고 파일을 한 개씩 끌어 놓으세요."); return; }
            if (Path.GetExtension(files[0]).Equals(".kedpack", StringComparison.OrdinalIgnoreCase)) OpenPackage(files[0]);
            else OpenRegistration(files[0]);
        });
        return page;
    }

    internal async void OpenRegistration(string? path = null)
    {
        if (_libraryBusy || _assembling) return;
        var dialog = new ContentRegistration(_session!)
        {
            Started = task => LibraryTask = task,
        };
        if (path != null) dialog.SelectFile(path);
        bool done = await dialog.ShowDialog<bool>(this);
        if (dialog.Notice is not { } notice) return;
        SetStatus(notice);
        if (!dialog.Copied) SelectSource();
        _libraryFailed = !done;
        _libraryNotice = notice;
        Go(Screen.Library);
    }
}
