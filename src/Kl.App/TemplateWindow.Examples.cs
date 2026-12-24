using Avalonia.Controls;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private async void OpenExample(string family)
    {
        if (_session == null) return;
        var window = new Window
        {
            Title = $"{family} · 화면 편집 연습", Width = 1280, Height = 800, MinWidth = 800, MinHeight = 540,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Body,
        };
        GameEditorPage page;
        try { page = new GameEditorPage(window, _session, "화면 편집 연습", family, _session.OpenExample(family), window.Close); }
        catch (Exception e) when (e is IOException or ArgumentException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            SetStatus("편집 견본을 열 수 없습니다 · " + e.Message);
            return;
        }
        window.Content = page;
        window.KeyDown += (_, e) => { if (!e.Handled) e.Handled = page.HandleKey(e.Key, e.KeyModifiers); };
        bool asking = false, leaving = false;
        window.Closing += (_, e) =>
        {
            if (leaving || !page.Unsaved) return;
            e.Cancel = true;
            if (asking) return;
            asking = true;
            Dispatcher.UIThread.Post(async () =>
            {
                leaving = await page.CanLeave();
                asking = false;
                if (leaving) window.Close();
            });
        };
        await window.ShowDialog(this);
    }
}
