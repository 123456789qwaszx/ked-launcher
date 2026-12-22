using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

internal sealed partial class GameEditorPage
{
    private enum Part { Image, Bottom, Size, Date, Rule }
    private Part _selected = Part.Bottom;
    private readonly Image _thumbnail = new() { Height = 36, Stretch = Stretch.Uniform };
    private readonly TextBlock _filename = Text("", Look.Dim, 12);
    private readonly Dictionary<Part, (Border Panel, Button Restore, TextBlock Rejection)> _rows = [];
    private readonly Field _bottom = new(), _size = new(), _date = new(), _rule = new();
    private readonly TextBlock _imageError = ErrorLabel(), _screenError = ErrorLabel();
    private bool _updating;
    private int? _dragValue;

    private static TextBlock ErrorLabel() => new() { Foreground = Look.Blocked, FontSize = 12,
        TextWrapping = TextWrapping.Wrap, IsVisible = false };

    private sealed class Field
    {
        internal readonly TextBox Box = Look.PaintBox(new TextBox { FontSize = 14, TextAlignment = TextAlignment.Right,
            VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 3), MinHeight = 30, MaxLength = 8 });
        internal readonly TextBlock Error = ErrorLabel();
        internal bool Pending;
    }

    private readonly Dictionary<Part, (Field Field, DialogueRange Range)> _numbers = [];
    private bool InputFocused => _numbers.Values.Any(x => x.Field.Box.IsFocused);
    internal bool Unsaved => _draft.Dirty || _numbers.Values.Any(x => x.Field.Pending);

    private Border Properties()
    {
        static Border Heading(string title) => new() { Padding = new Thickness(15, 9), Child = Text(title, Look.Text, 14, true),
            Background = Look.PanelHead, BorderBrush = Look.Line, BorderThickness = new Thickness(0, 0, 0, 1) };
        _screenError.Margin = new Thickness(14, 8);
        _fields.Children.Add(_screenError);
        if (Spec.DateTop is { } date)
        {
            _datePanel.Children.Add(Heading("날짜 표시"));
            _datePanel.Children.Add(Number(Part.Date, "위 여백", _date, date));
            _datePanel.Children.Add(Detail($"날짜를 위아래로 끌어 옮깁니다.\n{Timing(date)} 적용 · {date.Min}–{date.Max} px"));
            _fields.Children.Add(_datePanel);
        }
        _dialoguePanel.Children.Add(Heading("대화창"));
        _filename.TextTrimming = TextTrimming.CharacterEllipsis;
        var choose = Command("PNG 열기…", ChoosePicture, ButtonKind.Outline);
        choose.HorizontalAlignment = HorizontalAlignment.Stretch;
        var thumbnail = new Border { Background = Look.Nav, CornerRadius = Look.Radius, Child = _thumbnail, Padding = new Thickness(7, 4) };
        thumbnail.PointerPressed += (_, _) => Select(Part.Image);
        _dialoguePanel.Children.Add(Property(Part.Image, "배경 그림", thumbnail, _filename, choose, _imageError));
        _dialoguePanel.Children.Add(Number(Part.Bottom, "아래 여백", _bottom, Spec.Bottom));
        _dialoguePanel.Children.Add(Heading("본문"));
        _dialoguePanel.Children.Add(Number(Part.Size, "글자 크기", _size, Spec.Size));
        _fields.Children.Add(_dialoguePanel);
        var group = new DockPanel();
        DockPanel.SetDock(_reset, Dock.Bottom);
        group.Children.Add(_reset);
        group.Children.Add(new ScrollViewer { Content = _fields });
        return new Border { Background = Look.Panel, BorderThickness = new Thickness(1, 0, 0, 0), BorderBrush = Look.Line, Child = group };
    }

    private Border Property(Part part, string name, params Control[] controls)
    {
        var restore = Command("복원", () =>
        {
            if (_numbers.TryGetValue(part, out var field)) field.Field.Pending = field.Field.Error.IsVisible = false;
            if (part == Part.Image) _imageError.IsVisible = false;
            Select(part);
            Change(part switch
            {
                Part.Bottom => Values with { Bottom = null }, Part.Size => Values with { Size = null },
                Part.Date => Values with { DateTop = null }, Part.Rule => Values with { InitialRapport = null },
                _ => Values with { Image = null, BrokenImage = null },
            });
        }, ButtonKind.Link, name + " 기본값 복원");
        restore.Padding = new Thickness(5, 1);
        restore.FontSize = 12;
        restore.MinHeight = 22;
        AutomationProperties.SetName(restore, name + " 복원");
        var caption = new DockPanel();
        DockPanel.SetDock(restore, Dock.Right);
        caption.Children.Add(restore);
        caption.Children.Add(Text(part == Part.Rule ? "호감도" : name));
        var stack = new StackPanel { Spacing = 6, Children = { caption } };
        foreach (var c in controls) stack.Children.Add(c);
        var border = new Border { BorderThickness = new Thickness(2, 0, 0, 0), Child = stack, Padding = new Thickness(13, 8, 14, 11) };
        var rejection = ErrorLabel();
        stack.Children.Add(rejection);
        _rows[part] = (border, restore, rejection);
        border.PointerPressed += (_, _) => Select(part);
        return border;
    }

    private Border Number(Part part, string name, Field field, DialogueRange range)
    {
        _numbers.Add(part, (field, range));
        string unit = part == Part.Rule ? "" : " px";
        var box = field.Box;
        box.Name = "Dialogue" + part;
        AutomationProperties.SetName(box, name);
        ToolTip.SetTip(box, $"{range.Min}–{range.Max}{unit}  ·  기본값 {range.Default}{unit}");
        bool Parse(out int n) => int.TryParse(box.Text, out n) && range.Allows(n);
        void Step(int step)
        {
            if (!Parse(out int number)) { CommitInputs(); return; }
            Select(part);
            box.Text = Math.Clamp(number + step, range.Min, range.Max).ToString();
            CommitInputs();
        }
        box.GotFocus += (_, _) => Select(part);
        box.TextChanging += (_, _) =>
        {
            if (_updating) return;
            field.Pending = box.Text != Value(part).ToString();
            field.Error.IsVisible = !Parse(out _);
            field.Error.Text = $"{range.Min}–{range.Max} 사이의 정수를 입력하세요.";
            _star.IsVisible = Unsaved;
            _store.IsEnabled = Unsaved;
            Notice(Unsaved ? "저장하지 않은 변경 사항" : "저장본과 일치");
        };
        box.LostFocus += (_, _) => CommitInputs();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { if (CommitInputs()) Focus(); }
            else if (e.Key is Key.Up or Key.Down) Step(e.Key == Key.Up ? 1 : -1);
            else return;
            e.Handled = true;
        };
        var line = new Grid { ColumnDefinitions = new("*,Auto") };
        line.Children.Add(box);
        var buttons = Row(Text(unit + " ", Look.Dim), Command("−", () => Step(-1), ButtonKind.Outline, name + " 감소"),
            Command("+", () => Step(1), ButtonKind.Outline, name + " 증가"));
        Grid.SetColumn(buttons, 1);
        line.Children.Add(buttons);
        return Property(part, name, line, field.Error);
    }

    private int Value(Part part) => part switch
    {
        Part.Bottom => (!DateMode ? _dragValue : null) ?? Values.Bottom ?? Spec.Bottom.Default,
        Part.Date => (DateMode ? _dragValue : null) ?? Values.DateTop ?? Spec.DateTop!.Default,
        Part.Rule => Values.InitialRapport ?? Spec.InitialRapport!.Default,
        _ => Values.Size ?? Spec.Size.Default,
    };

    private void Select(Part part)
    {
        _selected = part;
        Highlight();
        Draw();
    }

    private void Highlight()
    {
        foreach (var (part, row) in _rows)
        {
            bool changed = part switch
            {
                Part.Image => Values.Image != null || Values.BrokenImage != null, Part.Bottom => Values.Bottom.HasValue,
                Part.Date => Values.DateTop.HasValue, Part.Rule => Values.InitialRapport.HasValue, _ => Values.Size.HasValue,
            };
            row.Panel.Background = part == _selected && !_compare ? Look.Selected : Look.Transparent;
            row.Panel.BorderBrush = changed ? Look.Accent : Look.Transparent;
            row.Restore.IsEnabled = changed;
        }
    }

    private void UpdateFields()
    {
        _updating = true;
        foreach (var (part, (field, _)) in _numbers)
            if (!field.Pending) field.Box.Text = Value(part).ToString();
        _updating = false;
        var file = Values.BrokenImage ?? Values.Image?.Name ?? Design.Frame.Name;
        _filename.Foreground = Values.BrokenImage == null ? Look.Dim : Look.Blocked;
        _filename.Text = Values.BrokenImage == null ? file : "그림 손상 · 기본 그림으로 미리보기";
        ToolTip.SetTip(_filename, file);
        Highlight();
    }

    private bool CommitInputs()
    {
        if (_updating) return true;
        var next = Values;
        foreach (var (part, (field, range)) in _numbers)
        {
            if (!field.Pending) continue;
            if (!int.TryParse(field.Box.Text, out int n) || !range.Allows(n))
            {
                Notice("입력 범위를 확인하세요.", true);
                return false;
            }
            next = part switch
            {
                Part.Bottom => next with { Bottom = n }, Part.Size => next with { Size = n },
                Part.Date => next with { DateTop = n }, _ => next with { InitialRapport = n },
            };
        }
        foreach (var (field, _) in _numbers.Values) field.Pending = false;
        if (next != Values) Change(next);
        return true;
    }

    private void Change(DialogueValues value)
    {
        if (_compare) return;
        _draft.Change(value);
        Refresh();
    }

    private void CancelInputs()
    {
        foreach (var (field, _) in _numbers.Values) field.Pending = field.Error.IsVisible = false;
        Refresh();
    }

    private async void ChoosePicture()
    {
        if (!CommitInputs()) return;
        var chosen = await _window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "대화창 배경 그림", AllowMultiple = false, FileTypeFilter = [new("PNG") { Patterns = ["*.png"] }]
        });
        SetPicture(chosen.FirstOrDefault()?.TryGetLocalPath());
    }

    internal void SetPicture(string? file)
    {
        if (file == null || _compare) return;
        try
        {
            var picture = DialoguePicture.Read(file);
            using var decoded = Decode(picture.Bytes);
            _imageError.IsVisible = false;
            Select(Part.Image);
            Change(Values with { Image = picture });
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            _imageError.Text = e.Message;
            _imageError.IsVisible = true;
        }
    }
}
