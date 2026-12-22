using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

internal sealed partial class TemplateWindow
{
    private Control Examples(out Button first)
    {
        var grid = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 14 };
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(Line("편집 견본  ·  설치 없이 열기", Look.Soft, 14, FontWeight.SemiBold));
        panel.Children.Add(grid);
        Button Add(int column, string family, string name, string description)
        {
            var button = Command(family + " 편집", ButtonKind.Outline, () => OpenExample(family, name));
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.Margin = new Thickness(0, 5, 0, 0);
            var title = Row(Look.Badge(family), Line(name, Look.Text, 16, FontWeight.SemiBold));
            title.Children[0].Margin = new Thickness(0, 0, 9, 0);
            var text = new StackPanel { Spacing = 7, Margin = new Thickness(14, 12), Children =
            {
                title, Line(description, Look.Soft, 13), button
            } };
            var cover = new Grid { Height = 150, Background = Look.Nav, ClipToBounds = true };
            var art = new Image { Stretch = Stretch.UniformToFill };
            cover.Children.Add(art);
            cover.Loaded += (_, _) =>
            {
                using var bytes = new MemoryStream(LauncherSession.ExampleCover(family), false);
                art.Source = new Bitmap(bytes);
            };
            cover.Unloaded += (_, _) => { (art.Source as Bitmap)?.Dispose(); art.Source = null; };
            var card = Look.Frame(new StackPanel { Children = { cover, text } }, Look.Panel);
            Grid.SetColumn(card, column);
            grid.Children.Add(card);
            return button;
        }
        first = Add(0, "Classic", "모래 시장", "대화창 그림 · 아래 여백 · 본문 크기");
        Add(1, "Cycle", "사흘의 책갈피", "대화 화면 · 날짜 표시 · 새 회차 규칙");
        return panel;
    }

    private async void OpenExample(string family, string name)
    {
        var window = new Window
        {
            Title = $"{name} · 편집 견본", Width = 1280, Height = 800, MinWidth = 800, MinHeight = 540,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Body,
        };
        GameEditorPage page;
        try { page = new GameEditorPage(window, _session, name, family, _session.OpenExample(family), window.Close); }
        catch (Exception e) when (e is IOException or ArgumentException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Report("편집 견본을 열 수 없습니다 · " + e.Message, true);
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
