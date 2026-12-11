using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

// 툴(docs/SPEC.md §8.1) — 깔고 · 판을 고르고 · 지우는 곳. 툴마다 카드 하나 — 왼쪽은 글(이름 · 한 줄 · 판 · 짝 · 알림 · 받는 중의 진행), 오른쪽은 단추.
public sealed partial class MainWindow
{
    private readonly List<CardView> _views = [];

    /// <summary>지금 그려진 툴 — 시험이 글과 단추를 보고 누른다.</summary>
    internal IReadOnlyList<CardView> CardViews => _views;

    private void ClearToolHandles() => _views.Clear();

    private Control BuildTools()
    {
        StackPanel page = new() { Spacing = 20 };

        DockPanel header = new();
        Button refresh = Look.Paint(new Button { Content = "새로 고침", Padding = new Thickness(14, 6), MinHeight = 36, IsEnabled = !_refreshing }, ButtonKind.Outline);
        refresh.Click += async (_, _) => await RefreshAsync();
        DockPanel.SetDock(refresh, Dock.Right);
        header.Children.Add(refresh);

        StackPanel title = new() { Spacing = 4 };
        title.Children.Add(Look.Label("툴", 28, Look.Text, FontWeight.Bold));
        title.Children.Add(Look.Label("깔고 · 판을 고르고 · 지우는 곳. 일은 프로젝트의 작업대에서 연다", 13, Look.Dim));
        header.Children.Add(title);
        page.Children.Add(header);

        StackPanel cards = new() { Spacing = 12 };

        foreach (ToolCard card in _session!.Cards())
        {
            CardView view = BuildCard(card);
            _views.Add(view);
            cards.Children.Add(view.Root);
        }

        page.Children.Add(cards);
        return Page(page);
    }

    private CardView BuildCard(ToolCard card)
    {
        CardView view = new(card.Tool);
        _downloads.TryGetValue(card.Tool, out Download? download);

        StackPanel lines = new() { Spacing = 4 };
        lines.Children.Add(view.AddLine(card.Title, 18, Look.Text, FontWeight.SemiBold));

        if (card.Summary is { Length: > 0 } summary)
        {
            lines.Children.Add(view.AddLine(summary, 12, Look.Soft));
        }

        lines.Children.Add(BuildVersionRow(card, view));

        if (card.PinLine is { } pinLine)
        {
            lines.Children.Add(view.AddLine(pinLine, 11, card.PinWarnings.Count > 0 ? Look.TodoText : Look.Dim));
        }

        foreach (string warning in card.PinWarnings)
        {
            lines.Children.Add(view.AddLine(warning, 11, Look.TodoText));
        }

        foreach (string notice in card.Notices)
        {
            lines.Children.Add(view.AddLine(notice, 11, Look.Dim));
        }

        if (download is not null)
        {
            download.Bar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 6, Margin = new Thickness(0, 4, 0, 0) };
            download.Text = view.AddLine(string.Empty, 11, Look.Soft);
            lines.Children.Add(download.Bar);
            lines.Children.Add(download.Text);
            ShowProgress(download);
        }

        StackPanel buttons = new() { Spacing = 6, Width = 132, Margin = new Thickness(16, 0, 0, 0) };
        bool installed = card.Picked is not null;

        if (installed)
        {
            buttons.Children.Add(Stretch(view.AddButton("실행", () => RunTool(card.Tool))));
        }

        if (download is not null)
        {
            buttons.Children.Add(Stretch(view.AddButton("취소", () => download.Cancel.Cancel())));
        }
        else if (card.Available is not null)
        {
            Button get = Stretch(view.AddButton(installed ? "새 판 받기" : "받기", () => StartInstall(card.Tool), ButtonKind.Primary));
            get.IsEnabled = _session?.WriteProblem is null;
            buttons.Children.Add(get);
        }

        if (card.GuideUrl is { } guide)
        {
            buttons.Children.Add(Stretch(view.AddButton("쓰는 법 ↗", () => OpenPage(guide), ButtonKind.Text, 11)));
        }

        if (card.NotesUrl is { } notes)
        {
            buttons.Children.Add(Stretch(view.AddButton("릴리스 노트 ↗", () => OpenPage(notes), ButtonKind.Text, 11)));
        }

        if (card.Picked is { } picked && download is null)
        {
            bool confirming = _confirmRemove == (card.Tool, picked);
            buttons.Children.Add(Stretch(view.AddButton(confirming ? "한 번 더 눌러 지우기" : "이 판 지우기", () => RemoveVersion(card.Tool, picked), ButtonKind.Danger, 11)));
        }

        DockPanel body = new();
        DockPanel.SetDock(buttons, Dock.Right);
        body.Children.Add(buttons);
        body.Children.Add(lines);

        view.Root = new Border
        {
            Padding = new Thickness(16, 14),
            CornerRadius = new CornerRadius(12),
            Background = Look.Panel,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(1),
            Child = body,
        };

        return view;
    }

    private static Button Stretch(Button button)
    {
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        return button;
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
                row.Children.Add(view.AddLine("깔린 판", 12, Look.Soft));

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
                        // 고르는 칸이 제 일을 마친 뒤에 다시 짓는다 — 다시 지으면 이 칸은 사라진다.
                        Dispatcher.UIThread.Post(() => PickVersion(card.Tool, version));
                    }
                };

                view.VersionPicker = pick;
                row.Children.Add(pick);
            }
            else
            {
                row.Children.Add(view.AddLine($"깔린 판 {picked}", 12, Look.Soft));
            }

            if (state.Length > 0)
            {
                row.Children.Add(view.AddLine($"·  {state}", 12, Look.Soft));
            }
        }
        else
        {
            row.Children.Add(view.AddLine(state, 12, Look.Soft));
        }

        foreach (Control child in row.Children)
        {
            child.VerticalAlignment = VerticalAlignment.Center;
        }

        return row;
    }
}
