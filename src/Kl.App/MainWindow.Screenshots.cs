using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private static readonly CatalogScreenshot[] ClassicShots =
    [
        new("타이틀", "01.png"), new("대화창", "17.png"), new("선택지", "20.png"), new("장면 연출", "19.png"),
        new("게임 메뉴", "18.png"), new("환경 설정", "02.png"), new("저장 · 불러오기", "07.png"), new("앨범", "11.png")
    ];

    private void AddScreenshots(StackPanel page, string id, TemplateInfo info, InstalledTemplate? game, CardView head,
        bool compact = false)
    {
        bool bundled = info.Screenshots.Length == 0 && id == CatalogTemplate.Classic;
        var shots = bundled ? ClassicShots : info.Screenshots;
        if (shots.Length == 0) return;
        Stream? Open(CatalogScreenshot shot) => bundled
            ? typeof(MainWindow).Assembly.GetManifestResourceStream("Catalog." + shot.Path)
            : game == null ? _session!.OpenCatalogScreenshot(id, shot) : _session!.OpenScreenshot(game, shot);

        Bitmap? Load(CatalogScreenshot shot, int width)
        {
            try
            {
                using var input = Open(shot);
                if (input == null || input.Length is 0 or > 8388608) return null;
                return Bitmap.DecodeToWidth(input, width);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException
                or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
            {
                return null;
            }
        }

        var grid = new UniformGrid
        {
            Columns = 4, MaxWidth = compact ? 576 : 840, Margin = compact ? default : new Thickness(0, 0, 0, 16),
            HorizontalAlignment = compact ? HorizontalAlignment.Left : HorizontalAlignment.Stretch
        };
        grid.SizeChanged += (_, e) =>
        {
            int columns = compact ? 4 : e.NewSize.Width < 480 ? 2 : e.NewSize.Width < 660 ? 3 : 4;
            if (grid.Columns != columns) grid.Columns = columns;
        };
        var available = new List<CatalogScreenshot>();
        foreach (var shot in shots)
        {
            var thumbnail = Load(shot, compact ? 256 : 320);
            if (thumbnail == null) continue;
            var index = available.Count;
            available.Add(shot);
            var picture = new Image { Source = thumbnail, Stretch = Stretch.Uniform };
            var title = Look.Label(shot.Title, compact ? Look.Caption : Look.Detail, Look.Soft);
            if (compact) Trim(title);
            var tile = Look.Paint(new Button
            {
                Margin = compact ? new Thickness(0, 0, 6, 5) : new Thickness(5, 0, 5, 6), Padding = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel { Spacing = 4, Children = { picture, title } }
            }, ButtonKind.Text);
            AutomationProperties.SetName(tile, shot.Title + " 확대");
            void Show() => ShowScreenshot(available, index, shot => Load(shot, 1600));
            head.Track(shot.Title + " 확대", tile, Show);
            grid.Children.Add(tile);
        }
        if (available.Count == 0) return;
        if (!compact)
        {
            page.Children.Add(new Border { Height = 1, Background = Look.Line });
            page.Children.Add(head.AddLine(bundled ? "스크린샷 · Classic 예시" : "스크린샷", 14, Look.Text, FontWeight.SemiBold));
        }
        page.Children.Add(grid);
        grid.DetachedFromVisualTree += (_, _) =>
        {
            foreach (var tile in grid.Children.OfType<Button>())
                if (tile.Content is StackPanel panel && panel.Children[0] is Image { Source: Bitmap source }) source.Dispose();
        };
    }

    private void ShowScreenshot(List<CatalogScreenshot> shots, int index, Func<CatalogScreenshot, Bitmap?> load)
    {
        var picture = new Image { Stretch = Stretch.Uniform };
        var caption = Look.Label("", 15, Look.Text);
        var viewer = new Window
        {
            Width = Math.Min(1100, Bounds.Width * .78), Height = Math.Min(640, Bounds.Height * .72),
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Panel,
            ShowInTaskbar = false
        };
        void Move(int step)
        {
            index = (index + step + shots.Count) % shots.Count;
            var old = picture.Source as Bitmap;
            picture.Source = load(shots[index]);
            old?.Dispose();
            viewer.Title = shots[index].Title;
            caption.Text = $"{index + 1} / {shots.Count}    {viewer.Title}" +
                (picture.Source == null ? " · 이미지를 열 수 없습니다." : "");
        }
        var stage = new DockPanel();
        void AddArrow(string label, string glyph, Dock side, int step)
        {
            var button = Look.Paint(new Button
            {
                Content = glyph, FontSize = 32, Width = 44, Height = 64,
                Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            }, ButtonKind.Text);
            AutomationProperties.SetName(button, label);
            button.Click += (_, _) => Move(step);
            DockPanel.SetDock(button, side);
            stage.Children.Add(button);
        }
        if (shots.Count > 1)
        {
            AddArrow("이전 스크린샷", "‹", Dock.Left, -1);
            AddArrow("다음 스크린샷", "›", Dock.Right, 1);
        }
        stage.Children.Add(picture);
        var close = Look.Paint(new Button { Content = "닫기" }, ButtonKind.Outline);
        close.Click += (_, _) => viewer.Close();
        var bar = ActionBar(caption, close);
        bar.Margin = new Thickness(0, 10, 0, 0);
        DockPanel.SetDock(bar, Dock.Bottom);
        viewer.Content = new DockPanel { Margin = new Thickness(12), Children = { bar, stage } };
        viewer.AddHandler(KeyDownEvent, (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Left: Move(-1); break;
                case Key.Right: Move(1); break;
                case Key.Escape: viewer.Close(); break;
                default: return;
            }
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        viewer.Closed += (_, _) => (picture.Source as Bitmap)?.Dispose();
        Move(0);
        _ = viewer.ShowDialog(this);
    }
}
