using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kl.App;

/// <summary>단추의 단계 — 화면마다 채운 단추는 하나(주된 동작), 나머지는 테두리 · 글 단추(docs/SPEC.md §8).</summary>
internal enum ButtonKind
{
    /// <summary>채운 파랑 — 화면의 주된 동작(새 프로젝트 · 재생 · 받기).</summary>
    Primary,

    /// <summary>테두리 — 둘째 동작(폴더 추가 · 탐색기에서 보기 · 새로 고침).</summary>
    Outline,

    /// <summary>글 — 줄 안의 동작(쓰기 · 연출 · 취소).</summary>
    Text,

    /// <summary>파란 글 — 바깥으로 가는 것 · 자세히.</summary>
    Link,

    /// <summary>빨간 글 — 지우기 · 빼기.</summary>
    Danger,
}

/// <summary>
/// 런처의 빛깔과 모양 — 시안(claude.ai 캔버스 「ked 런처 — UX 다듬기 시안」)의 뜻을 Fluent 어두운 테마 위에 옮긴다.
/// 색의 단계: 파랑 = 주된 동작 · 새 판 / 주황 = 할 일 / 빨강 = 막힌 것 · 지우기 / 흐림 = 알림. 간격은 4 단위.
/// </summary>
internal static class Look
{
    public const double PageTitle = 24;
    public const double SectionTitle = 16;
    public const double BodySize = 14;
    public const double Detail = 13;
    public const double Caption = 12;
    public const double CommandHeight = 36;
    public const double RowButton = 32;
    public const double IconSize = 16;
    public const double SectionGap = 20;
    public static readonly CornerRadius Radius = new(4);
    public static readonly Thickness RowPadding = new(16, 12);
    public static readonly Thickness HeaderPadding = new(16, 8);
    public static readonly IBrush DisabledIcon = Brush("#676771");
    public static readonly IBrush Body = Brush("#1B1B1F");
    public static readonly IBrush Nav = Brush("#151518");
    public static readonly IBrush Panel = Brush("#212126");
    public static readonly IBrush PanelHead = Brush("#18181C");
    public static readonly IBrush Tile = Brush("#24242A");
    public static readonly IBrush TileHover = Brush("#2A2A31");
    public static readonly IBrush Line = Brush("#2C2C33");
    public static readonly IBrush TileLine = Brush("#34343C");
    public static readonly IBrush Text = Brush("#ECECF1");
    public static readonly IBrush Soft = Brush("#C4C4CE");
    public static readonly IBrush Dim = Brush("#AAAAB5");
    public static readonly IBrush Faint = Brush("#9595A1");
    public static readonly IBrush Accent = Brush("#4EA1FF");
    public static readonly IBrush AccentHover = Brush("#6BB2FF");
    public static readonly IBrush AccentPressed = Brush("#3A8EEA");
    public static readonly IBrush OnAccent = Brush("#0B1526");
    public static readonly IBrush OnAccentSoft = Brush("#1D3354");
    public static readonly IBrush LinkText = Brush("#A8C8FF");
    public static readonly IBrush Selected = Brush("#26303F");
    public static readonly IBrush Ok = Brush("#5FD38D");
    public static readonly IBrush OkText = Brush("#9FE5BD");
    public static readonly IBrush OkChip = Brush("#22352B");
    public static readonly IBrush Todo = Brush("#F0A54A");
    public static readonly IBrush TodoText = Brush("#F0B46A");
    public static readonly IBrush TodoPanel = Brush("#2A2219");
    public static readonly IBrush TodoLine = Brush("#5A4526");
    public static readonly IBrush Blocked = Brush("#FF9A92");
    public static readonly IBrush InfoPanel = Brush("#1F2530");
    public static readonly IBrush InfoText = Brush("#C4D6F2");
    public static readonly IBrush InfoLine = Brush("#3A4B66");
    public static readonly IBrush Chip = Brush("#2B2B31");
    public static readonly IBrush BadgeBack = Brush("#2F2F36");
    public static readonly IBrush Transparent = Brushes.Transparent;

    /// <summary>경로 · 커밋의 글꼴 — 고정폭. 없으면 기본 글꼴로 내려간다.</summary>
    public static readonly FontFamily Mono = new("Consolas, Cascadia Mono, Menlo, DejaVu Sans Mono, monospace");

    // 시안의 그림(24 × 24 칸의 선) — 그림 파일을 들이지 않고 경로 몇 줄로 그린다.
    public const string FolderIcon = "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z";
    public const string FolderAddIcon = FolderIcon + " M12 11v6 M9 14h6";
    public const string MarketIcon = "M3 10l2 -6h14l2 6v2h-18z M5 12v8h14V12 M10 20v-5h4v5";
    public const string LibraryIcon = "M3 4h18v5H3z M5 9v11h14V9 M10 13h4";
    public const string ToolsIcon = "M3 6h4m4 0h10M3 12h11m4 0h3M3 18h4m4 0h10 M7 4h4v4H7z M14 10h4v4h-4z M7 16h4v4H7z";
    public const string AddIcon = "M12 4v16 M4 12h16";
    public const string DownIcon = "M6 9l6 6 6-6";
    public const string AudioIcon = "M3 10v4h4l5 4V6l-5 4z M16 8a6 6 0 0 1 0 8 M19 5a10 10 0 0 1 0 14";
    public const string ExternalIcon = "M5 19L19 5M6 5H19V18";
    public const string WriteIcon = "M4 20h4L19 9l-4-4L4 16z M14 6l4 4";
    public const string AssetsIcon = "M5 4h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2z M3 15l5-5 5 5 3-3 5 5";
    public const string StageIcon = "M4 6h16 M4 12h10 M4 18h13 M17 12a2 2 0 1 0 4 0a2 2 0 1 0 -4 0";
    public const string RigIcon = "M9.5 6a2.5 2.5 0 1 0 5 0a2.5 2.5 0 1 0 -5 0 M12 9v6 M8 21l4-6 4 6 M6 12h12";
    public const string PlayIcon = "M7 4.5v15l12-7.5z";
    public const string BackIcon = "M15 18l-6-6 6-6";
    public const string SearchIcon = "M4 11a7 7 0 1 0 14 0a7 7 0 1 0 -14 0 M20 20l-4-4";
    public const string InfoIcon = "M3 12a9 9 0 1 0 18 0a9 9 0 1 0 -18 0 M12 11v5 M12 8h.01";
    public const string DownloadIcon = "M12 3v12 M7 10l5 5 5-5 M5 21h14";
    public const string MoreIcon = "M4.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0 M10.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0 M16.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0";
    public const string SampleIcon = "M4 5h11l5 5v9a1 1 0 0 1-1 1H4z M8 14h8 M8 17h5";

    public static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color));

    /// <summary>선으로 그린 그림 하나 — 24 × 24 칸을 <paramref name="size"/>로 늘인다.</summary>
    public static Control Icon(string data, IBrush stroke, double size = 22, double thickness = 1.8, bool fill = false)
    {
        Avalonia.Controls.Shapes.Path path = new()
        {
            Data = Geometry.Parse(data),
            Stroke = fill ? null : stroke,
            Fill = fill ? stroke : null,
            StrokeThickness = thickness,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
        };

        return new Viewbox
        {
            Width = size,
            Height = size,
            Child = new Canvas { Width = 24, Height = 24, Children = { path } },
        };
    }

    /// <summary>점 — 상태의 색(맞음 · 할 일 · 막힘)이나 길잡이의 "새 판이 있다".</summary>
    public static Ellipse Dot(IBrush brush, double size = 8)
        => new() { Width = size, Height = size, Fill = brush, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>딱지 — 「견본」 같은 짧은 표.</summary>
    public static Border Badge(string text, double size = 12)
        => new()
        {
            Background = BadgeBack,
            CornerRadius = Radius,
            Padding = new Thickness(8, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = text, FontSize = size, Foreground = Soft },
        };

    /// <summary>글 한 줄 — 색과 크기만 정한다.</summary>
    public static TextBlock Label(string text, double size, IBrush brush, FontWeight weight = FontWeight.Normal)
        => new() { Text = text, FontSize = size, Foreground = brush, FontWeight = weight, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>
    /// 단추에 단계의 빛깔을 입힌다 — Fluent의 단추는 마우스를 올리면 제 자원(<c>ButtonBackgroundPointerOver</c> …)으로 칠하므로,
    /// 그 자원을 단추마다 덮어 쓴다.
    /// </summary>
    public static T Paint<T>(T button, ButtonKind kind)
        where T : Button
    {
        (IBrush back, IBrush hover, IBrush pressed, IBrush fore, IBrush border, IBrush borderHover) = kind switch
        {
            ButtonKind.Primary => (Accent, AccentHover, AccentPressed, OnAccent, Transparent, Transparent),
            ButtonKind.Outline => (Transparent, Tile, Chip, Text, Brush("#3A3A42"), Brush("#4A4A55")),
            ButtonKind.Text => (Transparent, Chip, BadgeBack, Soft, Transparent, Transparent),
            ButtonKind.Link => (Transparent, Chip, BadgeBack, LinkText, Transparent, Transparent),
            _ => (Transparent, Chip, BadgeBack, Blocked, Transparent, Transparent),
        };

        button.Resources["ButtonBackground"] = back;
        button.Resources["ButtonBackgroundPointerOver"] = hover;
        button.Resources["ButtonBackgroundPressed"] = pressed;
        button.Resources["ButtonBackgroundDisabled"] = kind == ButtonKind.Primary ? Brush("#2A3A50") : Transparent;
        button.Resources["ButtonForeground"] = fore;
        button.Resources["ButtonForegroundPointerOver"] = kind == ButtonKind.Primary ? OnAccent : Text;
        button.Resources["ButtonForegroundPressed"] = kind == ButtonKind.Primary ? OnAccent : Text;
        button.Resources["ButtonForegroundDisabled"] = kind == ButtonKind.Primary ? Brush("#7A8AA0") : Faint;
        button.Resources["ButtonBorderBrush"] = border;
        button.Resources["ButtonBorderBrushPointerOver"] = borderHover;
        button.Resources["ButtonBorderBrushPressed"] = borderHover;
        button.Resources["ButtonBorderBrushDisabled"] = border;
        button.BorderThickness = new Thickness(kind == ButtonKind.Outline ? 1 : 0);
        button.CornerRadius = Radius;
        button.Resources["SystemControlFocusVisualPrimaryBrush"] = Accent;

        if (kind == ButtonKind.Primary)
        {
            button.FontWeight = FontWeight.Bold;
        }

        return button;
    }

    /// <summary>글 칸에 바탕 · 테두리의 빛깔을 입힌다 — 찾기 칸.</summary>
    public static TextBox PaintBox(TextBox box)
    {
        box.Resources["TextControlBackground"] = Panel;
        box.Resources["TextControlBackgroundPointerOver"] = Panel;
        box.Resources["TextControlBackgroundFocused"] = Panel;
        box.Resources["TextControlBorderBrush"] = TileLine;
        box.Resources["TextControlBorderBrushPointerOver"] = Brush("#4A4A55");
        box.Resources["TextControlBorderBrushFocused"] = Accent;
        box.Resources["TextControlForeground"] = Text;
        box.Resources["TextControlForegroundFocused"] = Text;
        box.Resources["TextControlPlaceholderForeground"] = Faint;
        box.Resources["TextControlPlaceholderForegroundFocused"] = Faint;
        box.CornerRadius = Radius;
        return box;
    }

    /// <summary>판을 고르는 칸 — 테두리만. 고를 것이 하나라 꺼져 있어도 글은 또렷하게.</summary>
    public static ComboBox PaintCombo(ComboBox box)
    {
        box.Resources["ComboBoxBackground"] = Transparent;
        box.Resources["ComboBoxBackgroundPointerOver"] = Tile;
        box.Resources["ComboBoxBackgroundDisabled"] = Transparent;
        box.Resources["ComboBoxBorderBrush"] = TileLine;
        box.Resources["ComboBoxBorderBrushPointerOver"] = Brush("#4A4A55");
        box.Resources["ComboBoxBorderBrushDisabled"] = TileLine;
        box.Resources["ComboBoxForegroundDisabled"] = Soft;
        box.Resources["ComboBoxDropDownGlyphForegroundDisabled"] = Faint;
        box.CornerRadius = Radius;
        return box;
    }

    public static Border TableHeading(Grid grid) => new()
    {
        Padding = HeaderPadding, MinHeight = CommandHeight, Background = PanelHead, Child = grid,
    };

    /// <summary>목록 판 — 이야기 · 몸짓 · 목록이 앉는 자리.</summary>
    public static Border Frame(Control child, IBrush? background = null)
        => new()
        {
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = Radius,
            Background = background ?? Transparent,
            ClipToBounds = true,
            Child = child,
        };
}
