using Avalonia.Controls;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private async void OpenExample(string family, UserTemplate? item = null)
    {
        if (_session == null) return;
        var window = new Window
        {
            Title = item == null ? $"{family} · 화면 편집 연습" : item.Name + " · 편집본", Width = 1280, Height = 800, MinWidth = 800, MinHeight = 540,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Body,
        };
        GameEditorPage page;
        try { page = new GameEditorPage(window, _session, item?.Name ?? "화면 편집 연습", family, item == null ? _session.OpenExample(family) : _session.OpenUserTemplate(item), window.Close); }
        catch (Exception e) when (e is IOException or ArgumentException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            SetStatus("편집 화면을 열 수 없습니다 · " + e.Message);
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
