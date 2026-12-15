using Avalonia.Controls;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private Button RegistrationButton(CardView head, bool market, bool primary)
    {
        var button = head.AddButton(market ? "마켓 등록" : "파일 가져오기", () => OpenRegistration(market),
            primary ? ButtonKind.Primary : ButtonKind.Outline);
        button.IsEnabled = !_libraryBusy && !_marketBusy;
        return button;
    }

    private Control AcceptContent(Control page, bool market)
    {
        ContentRegistration.EnableDrop(page, files =>
        {
            if (files.Count != 1) { SetStatus("그림, 소리 또는 원고 파일을 한 개씩 끌어 놓으세요."); return; }
            OpenRegistration(market, path: files[0]);
        });
        return page;
    }

    internal async void OpenRegistration(bool market, LibraryItem? item = null, string? path = null)
    {
        if (_libraryBusy || _marketBusy) return;
        var dialog = new ContentRegistration(_session!, market, item)
        {
            Started = task => { if (market) MarketTask = task; else LibraryTask = task; },
        };
        if (path != null) dialog.SelectFile(path);
        bool done = await dialog.ShowDialog<bool>(this);
        if (dialog.Notice is not { } notice) return;
        SetStatus(notice);
        _libraryQuery = "";
        _fromProject = false;
        _libraryNotice = null;
        if (market && done)
        {
            _marketQuery = "";
            _marketNote = notice;
            Go(Screen.Market);
        }
        else
        {
            _libraryFailed = !done;
            _libraryNotice = notice;
            Go(Screen.Library);
        }
    }
}
