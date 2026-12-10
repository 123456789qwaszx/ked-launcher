using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

// 카드 하나의 모양 — 왼쪽은 글(이름 · 한 줄 · 판 · 짝 · 알림 · 받는 중의 진행), 오른쪽은 단추.
public sealed partial class MainWindow
{
    private readonly List<CardView> _views = [];

    /// <summary>지금 그려진 카드 — 시험이 글과 단추를 보고 누른다.</summary>
    internal IReadOnlyList<CardView> CardViews => _views;

    /// <summary>프로젝트와 카드를 통째로 다시 짓는다 — 세션이 말하는 그대로.</summary>
    private void Rebuild()
    {
        RebuildProject();
        _cards.Children.Clear();
        _views.Clear();

        if (_session is null)
        {
            return;
        }

        foreach (ToolCard card in _session.Cards())
        {
            CardView view = BuildCard(card);
            _views.Add(view);
            _cards.Children.Add(view.Root);
        }

        if (_session.NewerLauncher is { } newer && _session.SelfPage is not null)
        {
            _selfNotice.Content = $"런처 새 판 {newer} ↗";
            _selfNotice.IsVisible = true;
        }
        else
        {
            _selfNotice.IsVisible = false;
        }
    }

    private CardView BuildCard(ToolCard card)
    {
        CardView view = new(card.Tool);
        _downloads.TryGetValue(card.Tool, out Download? download);

        StackPanel lines = new() { Spacing = 4 };
        lines.Children.Add(view.AddLine(card.Title, 18, 1, FontWeight.SemiBold));

        if (card.Summary is { Length: > 0 } summary)
        {
            lines.Children.Add(view.AddLine(summary, 12, 0.8));
        }

        lines.Children.Add(BuildVersionRow(card, view));

        if (card.PinLine is { } pinLine)
        {
            TextBlock pin = view.AddLine(pinLine, 11, card.PinWarnings.Count > 0 ? 1 : 0.6);

            if (card.PinWarnings.Count > 0)
            {
                pin.Foreground = WarningBrush;
            }

            lines.Children.Add(pin);
        }

        foreach (string warning in card.PinWarnings)
        {
            TextBlock line = view.AddLine(warning, 11, 1);
            line.Foreground = WarningBrush;
            lines.Children.Add(line);
        }

        foreach (string notice in card.Notices)
        {
            lines.Children.Add(view.AddLine(notice, 11, 0.7));
        }

        if (download is not null)
        {
            download.Bar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 6, Margin = new Thickness(0, 4, 0, 0) };
            download.Text = view.AddLine(string.Empty, 11, 0.8);
            lines.Children.Add(download.Bar);
            lines.Children.Add(download.Text);
            ShowProgress(download);
        }

        StackPanel buttons = new() { Spacing = 6, Width = 132, Margin = new Thickness(16, 0, 0, 0) };
        bool installed = card.Picked is not null;

        if (installed)
        {
            buttons.Children.Add(view.AddButton("실행", () => RunTool(card.Tool)));
        }

        if (download is not null)
        {
            buttons.Children.Add(view.AddButton("취소", () => download.Cancel.Cancel()));
        }
        else if (card.Available is not null)
        {
            Button get = view.AddButton(installed ? "새 판 받기" : "받기", () => StartInstall(card.Tool));
            get.IsEnabled = _session?.WriteProblem is null;
            buttons.Children.Add(get);
        }

        if (card.GuideUrl is { } guide)
        {
            buttons.Children.Add(view.AddButton("쓰는 법 ↗", () => OpenPage(guide), small: true));
        }

        if (card.NotesUrl is { } notes)
        {
            buttons.Children.Add(view.AddButton("릴리스 노트 ↗", () => OpenPage(notes), small: true));
        }

        if (card.Picked is { } picked && download is null)
        {
            bool confirming = _confirmRemove == (card.Tool, picked);
            buttons.Children.Add(view.AddButton(confirming ? "한 번 더 눌러 지우기" : "이 판 지우기", () => RemoveVersion(card.Tool, picked), small: true));
        }

        DockPanel body = new();
        DockPanel.SetDock(buttons, Dock.Right);
        body.Children.Add(buttons);
        body.Children.Add(lines);

        view.Root = new Border
        {
            Padding = new Thickness(16, 14),
            CornerRadius = new CornerRadius(8),
            Background = CardBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            Child = body,
        };

        return view;
    }

    /// <summary>판의 줄 — 깔린 판(둘 이상이면 고르는 칸)과 받을 판.</summary>
    private StackPanel BuildVersionRow(ToolCard card, CardView view)
    {
        StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = 6 };

        string state = card.Status switch
        {
            CardStatus.NotInstalledAvailable => $"받을 판 {card.Available}",
            CardStatus.NotInstalledUnknown => "받을 판을 모른다 — 아직 확인하지 못했다",
            CardStatus.NotReleased => "아직 낸 판이 없다",
            CardStatus.NotInstalledNoPackage => "이 PC용이 없다",
            CardStatus.UpdateAvailable => $"새 판 {card.Available}",
            _ => string.Empty,
        };

        if (card.Picked is { } picked)
        {
            if (card.InstalledVersions.Count > 1)
            {
                row.Children.Add(view.AddLine("깔린 판", 12, 0.9));

                ComboBox pick = new()
                {
                    ItemsSource = card.InstalledVersions.Select(v => v.ToString()).ToList(),
                    SelectedItem = picked.ToString(),
                    FontSize = 12,
                    MinWidth = 90,
                };

                pick.SelectionChanged += (_, _) =>
                {
                    if (pick.SelectedItem is string chosen && ToolVersion.TryParse(chosen, out ToolVersion version) && version != picked)
                    {
                        // 고르는 칸이 제 일을 마친 뒤에 카드를 다시 짓는다 — 다시 지으면 이 칸은 사라진다.
                        Dispatcher.UIThread.Post(() => PickVersion(card.Tool, version));
                    }
                };

                view.VersionPicker = pick;
                row.Children.Add(pick);
            }
            else
            {
                row.Children.Add(view.AddLine($"깔린 판 {picked}", 12, 0.9));
            }

            if (state.Length > 0)
            {
                row.Children.Add(view.AddLine($"·  {state}", 12, 0.9));
            }
        }
        else
        {
            row.Children.Add(view.AddLine(state, 12, 0.9));
        }

        foreach (Control child in row.Children)
        {
            child.VerticalAlignment = VerticalAlignment.Center;
        }

        return row;
    }
}

/// <summary>그려진 카드 하나 — 화면의 컨트롤과, 시험이 읽고 누를 손잡이.</summary>
internal sealed class CardView(string tool)
{
    private readonly List<TextBlock> _lines = [];
    private readonly List<(string Label, Button Control, Action Action)> _buttons = [];

    public string Tool { get; } = tool;

    public Border Root { get; set; } = new();

    public ComboBox? VersionPicker { get; set; }

    /// <summary>카드의 글 전부 — 줄마다.</summary>
    public IReadOnlyList<string> Lines => _lines.Select(l => l.Text ?? string.Empty).ToList();

    /// <summary>단추의 글 — 위에서 아래로.</summary>
    public IReadOnlyList<string> Buttons => _buttons.Select(b => b.Label).ToList();

    public bool IsEnabled(string label) => _buttons.First(b => b.Label == label).Control.IsEnabled;

    /// <summary>그 단추를 누른 것과 같은 길을 지난다.</summary>
    public void Click(string label) => _buttons.First(b => b.Label == label).Action();

    public TextBlock AddLine(string text, double size, double opacity, FontWeight weight = FontWeight.Normal)
    {
        TextBlock line = new() { Text = text, FontSize = size, Opacity = opacity, FontWeight = weight, TextWrapping = TextWrapping.Wrap };
        _lines.Add(line);
        return line;
    }

    public Button AddButton(string label, Action action, bool small = false)
    {
        Button button = new()
        {
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontSize = small ? 11 : 13,
        };

        button.Click += (_, _) => action();
        _buttons.Add((label, button, action));
        return button;
    }
}
