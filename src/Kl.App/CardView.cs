using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kl.App;

/// <summary>
/// 그려진 것 하나(툴의 줄 · 프로젝트의 줄 · 작업대의 머리 …) — 화면의 컨트롤과, 시험이 읽고 누를 손잡이.
/// 단추와 <c>⋯</c> 차림표의 항목을 같은 이름으로 누른다 — 시험은 차림표를 펼치지 않고 그 길을 지난다.
/// </summary>
internal sealed class CardView(string tool)
{
    private readonly List<TextBlock> _lines = [];
    private readonly List<(string Label, Control Control, Action Action)> _buttons = [];

    /// <summary>무엇의 손잡이인가 — 툴(저장소 이름) · 프로젝트 폴더 · 이야기 이름 · 저작본 파일 이름.</summary>
    public string Tool { get; } = tool;

    public Control Root { get; set; } = new Border();

    public ComboBox? VersionPicker { get; set; }

    /// <summary>줄 자체를 누른 것(두 번 누르기 · Enter) — 없으면 <c>null</c>.</summary>
    public Action? Primary { get; set; }

    /// <summary>글 전부 — 줄마다.</summary>
    public IReadOnlyList<string> Lines => _lines.Select(l => l.Text ?? string.Empty).ToList();

    /// <summary>단추 · 차림표 항목의 글 — 놓인 차례.</summary>
    public IReadOnlyList<string> Buttons => _buttons.Select(b => b.Label).ToList();

    public bool IsEnabled(string label) => _buttons.First(b => b.Label == label).Control.IsEnabled;

    /// <summary>그 단추(차림표 항목)를 누른 것과 같은 길을 지난다.</summary>
    public void Click(string label) => _buttons.First(b => b.Label == label).Action();

    /// <summary>줄을 연다 — 두 번 누르기 · Enter와 같은 길.</summary>
    public void Open() => (Primary ?? throw new InvalidOperationException($"{Tool} — 여는 길이 없다"))();

    public TextBlock AddLine(string text, double size, IBrush brush, FontWeight weight = FontWeight.Normal)
    {
        TextBlock line = new()
        {
            Text = text,
            FontSize = size,
            Foreground = brush,
            FontWeight = weight,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _lines.Add(line);
        return line;
    }

    /// <summary>딱지(「견본」) — 글은 손잡이의 줄에 든다.</summary>
    public Border AddBadge(string text, double size = 12)
    {
        Border badge = Look.Badge(text, size);
        Track((TextBlock)badge.Child!);
        return badge;
    }

    /// <summary>이미 지은 글을 손잡이에 더한다 — 다른 꼴의 컨트롤 안에 든 글.</summary>
    public T Track<T>(T line)
        where T : TextBlock
    {
        _lines.Add(line);
        return line;
    }

    public Button AddButton(string label, Action action, ButtonKind kind = ButtonKind.Outline, double size = Look.Detail)
    {
        Button button = Look.Paint(new Button
        {
            Content = label,
            FontSize = size,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(14, 6),
            MinHeight = Look.RowButton,
        }, kind);

        button.Click += (_, _) => action();
        _buttons.Add((label, button, action));
        return button;
    }

    /// <summary>모양을 따로 지은 단추(그림이 든 큰 단추 · 줄 전체)를 손잡이에 더한다.</summary>
    public Button Track(string label, Button button, Action action)
    {
        button.Click += (_, _) => action();
        _buttons.Add((label, button, action));
        return button;
    }

    /// <summary><c>⋯</c> 차림표에 항목 하나 — 단추처럼 이름으로 누른다.</summary>
    public MenuItem AddMenuItem(MenuFlyout menu, string label, Action action, IBrush? brush = null)
    {
        MenuItem item = new() { Header = label, FontSize = 13 };

        if (brush is not null)
        {
            item.Foreground = brush;
        }

        item.Click += (_, _) => action();
        menu.Items.Add(item);
        _buttons.Add((label, item, action));
        return item;
    }

    /// <summary><c>⋯</c> 단추와 그 차림표 — 항목은 <see cref="AddMenuItem"/>으로 채운다.</summary>
    public static (Button Button, MenuFlyout Menu) MoreButton(string tip)
    {
        MenuFlyout menu = new() { Placement = PlacementMode.BottomEdgeAlignedRight };
        Button button = Look.Paint(new Button
        {
            Content = Look.Icon(Look.MoreIcon, Look.Dim, 20, fill: true),
            Width = Look.RowButton,
            Height = Look.RowButton,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Flyout = menu,
        }, ButtonKind.Text);

        AutomationProperties.SetName(button, tip);
        ToolTip.SetTip(button, tip);
        return (button, menu);
    }
}
