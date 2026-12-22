using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Kl.App;

internal sealed partial class GameEditorPage
{
    private readonly Canvas _viewport = new() { Name = "DialogueViewport", ClipToBounds = true, Background = Look.Brush("#111114") };
    private readonly Canvas _scene = new() { Height = 900, ClipToBounds = true, Background = Look.Tile,
        RenderTransformOrigin = RelativePoint.TopLeft, IsHitTestVisible = false };
    private readonly Image _background = new() { Stretch = Stretch.UniformToFill, Height = 900 };
    private readonly Image _portrait = new() { Stretch = Stretch.Uniform, Height = 776, Width = 740 };
    private readonly Image _frame = new() { Stretch = Stretch.Fill, Width = 1400, Height = 210 };
    private readonly Image _plate = new() { Stretch = Stretch.Fill, Width = 332, Height = 58 };
    private readonly TextBlock _speaker = Text("마루", Look.Brush("#283348"), 26, true);
    private readonly TextBlock _dialogue = Text("", Look.Brush("#242B3B"));
    private readonly Border _dateTag = new()
    {
        Width = 300, Height = 42, Background = Look.Brush("#184844"), CornerRadius = new(7),
        Child = new TextBlock { Text = "01 일차    ·    도서관", FontSize = 23, Foreground = Look.Brush("#FFF2CB"),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
    };
    private readonly Border _outline = new() { BorderBrush = Look.Accent };
    private readonly Border _grip = new() { Background = Look.Accent, CornerRadius = new(3) };
    private readonly TextBlock _screenName = Text("대화 화면", Look.Text, 14, true);
    private readonly TextBlock _scaleLabel = Text("", Look.Dim, 12), _crop = Text("", Look.Dim, 12);
    private readonly ComboBox _sample = Combo(["짧은 대사", "긴 대사", "긴 화자명"], 123);
    private readonly ComboBox _aspect = Combo(["16:9", "21:9"], 84);
    private readonly CheckBox _guides = new() { Content = "선택선", FontSize = 13, IsChecked = true };
    private Button _fit = null!, _actual = null!;
    private Bitmap? _frameBitmap;
    private string? _frameKey;
    private double _scale = 1;
    private bool _zoom, _pan;
    private Vector _offset, _startOffset;
    private IPointer? _pointer;
    private Point _start;
    private int _startBottom;
    private const string ShortLine = "해가 지기 전에 시장을 한 바퀴 돌아볼래? 너한테 보여 주고 싶은 게 있어.";
    private const string LongLine = "저기 파란 지붕이 보이지? 해가 질 무렵이면 그 앞에 작은 등불이 하나씩 켜져. 그때가 되면 모래바람도 잠잠해지고, 먼 길을 떠났던 상인들이 낯선 도시에서 가져온 물건들을 하나둘씩 꺼내 놓거든. 오늘은 우리도 그곳에서 기다려 보자.";

    private static ComboBox Combo(string[] items, int width) => Look.PaintCombo(new ComboBox
    {
        ItemsSource = items, SelectedIndex = 0, Width = width, FontSize = 13, MinHeight = 30, Padding = new Thickness(9, 4),
        VerticalContentAlignment = VerticalAlignment.Center,
    });

    private static Bitmap Decode(byte[] bytes) => new(new MemoryStream(bytes, writable: false));

    private void ReleasePictures()
    {
        foreach (var image in new[] { _background, _portrait, _plate, _frame }) (image.Source as Bitmap)?.Dispose();
    }

    private Control Preview()
    {
        _screenName.Margin = new Thickness(3, 0, 12, 0);
        _aspect.Name = "DialogueAspect";
        _aspect.IsEnabled = Spec.Ultrawide;
        _sample.Name = "DialogueSample";
        _sample.SelectionChanged += (_, _) => Draw();
        _aspect.SelectionChanged += (_, _) => { _offset = default; Draw(); };
        _guides.IsCheckedChanged += (_, _) => Draw();
        var toolbar = Strip(Row(_screenName, _sample, _aspect), Row(_guides, Divider(), _compareButton), 46);
        _fit = Command("맞춤", () => Zoom(false));
        _actual = Command("100%", () => Zoom(true));
        var footer = Strip(Row(_scaleLabel, Divider(), _crop), Row(_fit, _actual), 40, true);
        if (Design.Background != null) _background.Source = Decode(Design.Background);
        if (Design.Portrait != null) _portrait.Source = Decode(Design.Portrait);
        _plate.Source = Decode(Design.Plate.Bytes);
        _dialogue.TextWrapping = TextWrapping.Wrap;
        _dialogue.Width = 1230;
        _speaker.TextTrimming = TextTrimming.CharacterEllipsis;
        _speaker.MaxWidth = 250;
        foreach (var c in new Control[] { _background, _portrait, _frame, _plate, _speaker, _dialogue, _dateTag, _outline, _grip })
            _scene.Children.Add(c);
        _viewport.Children.Add(_scene);
        _viewport.SizeChanged += (_, _) => Draw();
        _viewport.PointerPressed += Press;
        _viewport.PointerMoved += Move;
        _viewport.PointerReleased += (_, e) => { if (_pointer == e.Pointer) Finish(true); };
        _viewport.PointerCaptureLost += (_, _) => Finish(false);
        var panel = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        panel.Children.Add(toolbar);
        panel.Children.Add(footer);
        panel.Children.Add(_viewport);
        return panel;
    }

    private void Zoom(bool actual)
    {
        _zoom = actual;
        _offset = default;
        Draw();
    }

    private static void Place(Control c, double x, double y)
    {
        Canvas.SetLeft(c, x);
        Canvas.SetTop(c, y);
    }

    private void Draw()
    {
        double width = _aspect.SelectedIndex == 1 ? 2100 : 1600;
        double cx = width / 2, y = 690 - Value(Part.Bottom);
        var available = _viewport.Bounds;
        _scale = _zoom ? 1 : Math.Max(0.01, Math.Min((available.Width - 32) / width, (available.Height - 32) / 900));
        double dx = (available.Width - width * _scale) / 2, dy = (available.Height - 900 * _scale) / 2;
        _offset = new(Math.Clamp(_offset.X, Math.Min(0, dx), Math.Max(0, -dx)),
            Math.Clamp(_offset.Y, Math.Min(0, dy), Math.Max(0, -dy)));
        _scene.Width = _background.Width = width;
        _scene.RenderTransform = new ScaleTransform(_scale, _scale);
        Place(_scene, dx + _offset.X, dy + _offset.Y);
        Place(_portrait, cx - 370, 124);
        var picture = Values.Image ?? Design.Frame;
        if (_frameKey != picture.Hash)
        {
            var old = _frameBitmap;
            _frame.Source = _thumbnail.Source = _frameBitmap = Decode(picture.Bytes);
            _frameKey = picture.Hash;
            old?.Dispose();
        }
        Place(_frame, cx - 700, y);
        Place(_plate, cx - 670, y - 39);
        Place(_speaker, cx - 644, y - 34);
        Place(_dialogue, cx - 644, y + 49);
        string speaker = Spec.Speaker ?? "마루";
        _speaker.Text = _sample.SelectedIndex == 2 ? Spec.Speaker == null ? "모래 시장을 지키는 등불 상인 마루" : "도서관에서 책을 찾는 " + speaker : speaker;
        _speaker.Foreground = Spec.DateTop == null ? Look.Brush("#283348") : Look.Brush("#FFF2CB");
        _dialogue.Text = _sample.SelectedIndex == 1
            ? Spec.Sample == null ? LongLine : string.Join(" ", Enumerable.Repeat(Spec.Sample, 4))
            : Spec.Sample ?? ShortLine;
        _dateTag.IsVisible = Spec.DateTop != null;
        if (Spec.DateTop != null) Place(_dateTag, 64, Value(Part.Date));
        _dialogue.FontSize = Value(Part.Size);
        _dialogue.LineHeight = _dialogue.FontSize * 1.32;
        if (available.Width > 0) _dialogue.Measure(new Size(1230, double.PositiveInfinity));
        bool crop = _dialogue.DesiredSize.Height > 106 || _sample.SelectedIndex == 2;
        _dialogue.Clip = new RectangleGeometry(new Rect(0, 0, 1230, 106));
        bool text = _selected == Part.Size;
        _outline.IsVisible = _guides.IsChecked == true && !_compare;
        _grip.IsVisible = !text && _outline.IsVisible;
        _outline.BorderThickness = new Thickness(1.4 / _scale);
        _outline.Width = text ? 1230 : 1400;
        _outline.Height = text ? 106 : 210;
        Place(_outline, cx - (text ? 644 : 700), y + (text ? 49 : 0));
        _grip.Width = 38 / _scale;
        _grip.Height = 5 / _scale;
        Place(_grip, cx - _grip.Width / 2, y - _grip.Height / 2);
        if (DateMode)
        {
            _outline.Width = 300;
            _outline.Height = 42;
            Place(_outline, 64, Value(Part.Date));
            Place(_grip, 214 - _grip.Width / 2, Value(Part.Date) + 42 - _grip.Height / 2);
        }
        _scaleLabel.Text = $"{width} × 900    {Math.Round(_scale * 100)}%";
        _crop.Text = crop ? "잘림 예상  ·  전 비율 공통" : "잘림 없음 (예상)  ·  전 비율 공통";
        _crop.Foreground = crop ? Look.TodoText : Look.Dim;
        Look.Paint(_fit, !_zoom ? ButtonKind.Link : ButtonKind.Text);
        Look.Paint(_actual, _zoom ? ButtonKind.Link : ButtonKind.Text);
    }

    private void Press(object? sender, PointerPressedEventArgs e)
    {
        if (_pointer != null || !e.GetCurrentPoint(_viewport).Properties.IsLeftButtonPressed || !CommitInputs()) return;
        _start = e.GetPosition(_viewport);
        var point = e.GetPosition(_scene);
        var x = point.X - _scene.Width / 2;
        if (DateMode)
        {
            _startBottom = Value(Part.Date);
            _pan = _compare || point.X is < 64 or > 364 || point.Y < _startBottom - 5 / _scale ||
                point.Y > _startBottom + 42 + 6 / _scale;
            if (_pan && !_zoom) return;
            Focus();
            _startOffset = _offset;
            _pointer = e.Pointer;
            _pointer.Capture(_viewport);
            e.Handled = true;
            return;
        }
        _startBottom = Value(Part.Bottom);
        var y = point.Y - (690 - _startBottom);
        if (!_compare && x is >= -644 and <= 586 && y is >= 49 and <= 155)
        {
            Select(Part.Size);
            _collapsed = false;
            ArrangeColumns();
            _size.Box.Focus();
            _size.Box.SelectAll();
            e.Handled = true;
            return;
        }
        _pan = _compare || Math.Abs(x) > 700 || y < -6 / _scale || y > 210;
        if (_pan && !_zoom) return;
        Focus();
        if (!_pan) Select(Part.Bottom);
        _startOffset = _offset;
        _pointer = e.Pointer;
        _pointer.Capture(_viewport);
        e.Handled = true;
    }

    private void Move(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != _pointer) return;
        var delta = e.GetPosition(_viewport) - _start;
        if (_pan) _offset = _startOffset + delta;
        else
        {
            var range = DateMode ? Spec.DateTop! : Spec.Bottom;
            int dy = (int)Math.Round(delta.Y / _scale);
            _dragValue = Math.Clamp(_startBottom + (DateMode ? dy : -dy), range.Min, range.Max);
            UpdateFields();
        }
        Draw();
    }

    private void Finish(bool commit)
    {
        if (_pointer is not { } pointer) return;
        _pointer = null;
        pointer.Capture(null);
        if (_pan && !commit) _offset = _startOffset;
        if (!_pan && commit && _dragValue != null) _draft.Change(DateMode ? Values with { DateTop = _dragValue } : Values with { Bottom = _dragValue });
        _dragValue = null;
        Refresh();
    }
}
