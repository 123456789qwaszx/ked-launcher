using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

// 툴(docs/SPEC.md §8.1) — 깔고 · 판을 고르고 · 지우는 곳. 일은 프로젝트의 작업대에서 연다.
// 한 툴 = 한 줄: 이름 · 한 줄 설명 · 판 ▾ · 상태(최신 / 새 판과 「받기」 / 받는 중의 막대와 취소) · ⋯(쓰는 법 · 릴리스 노트 · 짝 ·
// 프로젝트 없이 열기 · 이 판 지우기…). 짝이 다른 것은 목록 아래의 흐린 한 줄로 모은다 — 넘어가기로 정한 일이라 경고가 아니다.
public sealed partial class MainWindow
{
    private readonly List<CardView> _views = [];
    private CardView? _pinNotice;
    private bool _pinDetails;
    private string? _focusTool;
    private DateTime? _checkedAt;

    /// <summary>지금 그려진 툴의 줄 — 시험이 글과 단추(⋯의 항목도)를 보고 누른다.</summary>
    internal IReadOnlyList<CardView> CardViews => _views;

    /// <summary>목록 아래의 짝 알림 — 짝이 다른 툴이 없으면 <c>null</c>. 「자세히」를 누르면 툴마다의 까닭이 펼쳐진다.</summary>
    internal CardView? PinNotice => _pinNotice;

    private void ClearToolHandles()
    {
        _views.Clear();
        _pinNotice = null;
    }

    private Control BuildTools()
    {
        IReadOnlyList<ToolCard> cards = _session!.Cards();
        StackPanel page = new() { Spacing = Look.SectionGap };

        DockPanel header = new();
        StackPanel right = new() { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };

        if (_checkedAt is { } checkedAt)
        {
            right.Children.Add(Look.Label($"새 판 확인 {checkedAt:HH:mm}", 12, Look.Faint));
        }

        Button refresh = Look.Paint(new Button { Content = _refreshing ? "확인하는 중…" : "새로 고침", Padding = new Thickness(14, 6), MinHeight = Look.CommandHeight, IsEnabled = !_refreshing }, ButtonKind.Outline);
        refresh.Click += async (_, _) => await RefreshAsync();
        ToolTip.SetTip(refresh, "툴마다 새 판이 있는지 다시 묻는다 (F5)");
        right.Children.Add(refresh);
        DockPanel.SetDock(right, Dock.Right);
        header.Children.Add(right);

        StackPanel title = new() { Spacing = 4 };
        title.Children.Add(Look.Label("툴", Look.PageTitle, Look.Text, FontWeight.Bold));
        title.Children.Add(Look.Label("깔고 · 판을 고르고 · 지우는 곳. 일은 프로젝트의 작업대에서 연다", 13, Look.Dim));
        header.Children.Add(title);
        page.Children.Add(header);

        StackPanel rows = new();
        Control? focused = null;

        foreach (ToolCard card in cards)
        {
            CardView view = BuildToolRow(card, first: rows.Children.Count == 0);
            _views.Add(view);
            rows.Children.Add(view.Root);

            if (card.Tool == _focusTool)
            {
                focused = view.Root;
            }
        }

        page.Children.Add(Look.Frame(rows));

        if (ToolCard.PinSummary(cards) is { } summary)
        {
            page.Children.Add(BuildPinNotice(summary, cards));
        }

        if (focused is not null)
        {
            // 작업대에서 깔리지 않은 툴을 눌러 왔다 — 그 줄을 보이게 한다.
            Dispatcher.UIThread.Post(() => focused.BringIntoView(), DispatcherPriority.Loaded);
        }

        _focusTool = null;
        return Page(page);
    }

    /// <summary>줄의 칸 — 이름 · 설명(넓게) · 판 · 상태 · ⋯.</summary>
    private Grid ToolGrid() => new() { ColumnDefinitions = new ColumnDefinitions(_narrow ? "*,16,96,16,184,16,40" : "*,16,110,16,220,16,40") };

    private CardView BuildToolRow(ToolCard card, bool first)
    {
        CardView view = new(card.Tool);
        _downloads.TryGetValue(card.Tool, out Download? download);
        bool installed = card.Picked is not null;

        // 이름 · 한 줄 설명 · 알릴 것(확인하지 못했다 · 런처가 낡았다 · 자리 파일).
        StackPanel words = new() { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(view.AddLine(card.Title, 15, Look.Text, FontWeight.Bold));

        if (card.Summary is { Length: > 0 } summary)
        {
            words.Children.Add(view.AddLine(summary, Look.Caption, Look.Dim));
        }

        foreach (string notice in card.Notices)
        {
            words.Children.Add(view.AddLine(notice, 11, notice.Contains("런처를 새 판으로", StringComparison.Ordinal) ? Look.TodoText : Look.Faint));
        }

        if (card.PinLine is { } pin)
        {
            ToolTip.SetTip(words, pin);
        }

        Grid grid = ToolGrid();
        AddCell(grid, words, 0);
        AddCell(grid, BuildVersionCell(card, view), 1);
        AddCell(grid, BuildStateCell(card, view, download), 2);
        AddCell(grid, BuildToolMenu(card, view, download, installed), 3);

        bool focused = card.Tool == _focusTool;

        view.Root = new Border
        {
            Padding = new Thickness(16, 14),
            Background = focused ? Look.InfoPanel : card.Status == CardStatus.UpdateAvailable ? Look.Panel : Look.Transparent,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
            Child = grid,
        };

        return view;
    }

    private static void AddCell(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column * 2);
        grid.Children.Add(control);
    }

    /// <summary>판 칸 — 깔린 판을 고르는 칸(깔린 판이 하나면 그것 하나). 깔리지 않았으면 —.</summary>
    private Control BuildVersionCell(ToolCard card, CardView view)
    {
        if (card.Picked is not { } picked)
        {
            return view.AddLine("—", 13, Look.Faint);
        }

        ComboBox pick = Look.PaintCombo(new ComboBox
        {
            ItemsSource = card.InstalledVersions.Select(v => v.ToString()).ToList(),
            SelectedItem = picked.ToString(),
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = card.InstalledVersions.Count > 1,
        });

        ToolTip.SetTip(pick, card.InstalledVersions.Count > 1
            ? "깔린 판 — 고른 판으로 연다(옛 판은 곁에 남아 있다)"
            : $"깔린 판 {picked}");

        pick.SelectionChanged += (_, _) =>
        {
            if (pick.SelectedItem is string chosen && ToolVersion.TryParse(chosen, out ToolVersion version) && version != picked)
            {
                // 고르는 칸이 제 일을 마친 뒤에 다시 짓는다 — 다시 지으면 이 칸은 사라진다.
                Dispatcher.UIThread.Post(() => PickVersion(card.Tool, version));
            }
        };

        view.VersionPicker = pick;
        return pick;
    }

    /// <summary>상태 칸 — 최신(초록) · 새 판과 「받기」(파랑) · 받는 중의 막대와 「취소」 · 지우기를 묻는 중 · 그 밖(흐림).</summary>
    private Control BuildStateCell(ToolCard card, CardView view, Download? download)
    {
        if (download is not null)
        {
            DockPanel top = new();
            Button cancel = view.AddButton("취소", () => download.Cancel.Cancel(), ButtonKind.Text, 12);
            cancel.Padding = new Thickness(6, 0);
            cancel.MinHeight = 22;
            DockPanel.SetDock(cancel, Dock.Right);
            top.Children.Add(cancel);
            download.Text = view.AddLine(string.Empty, 12, Look.Soft);
            download.Text.TextWrapping = TextWrapping.NoWrap;
            top.Children.Add(download.Text);

            download.Bar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 4, MinHeight = 4, CornerRadius = new CornerRadius(2) };
            download.Version = card.Available;
            ShowProgress(download);

            return new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { top, download.Bar } };
        }

        if (card.Picked is { } picked && _confirmRemove == (card.Tool, picked))
        {
            StackPanel ask = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            ask.Children.Add(view.AddLine($"판 {picked}을 지운다 — 툴의 설정은 남는다", 12, Look.Blocked));
            StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
            buttons.Children.Add(view.AddButton("지우기", () => RemoveVersion(card.Tool, picked), ButtonKind.Danger, 12));
            buttons.Children.Add(view.AddButton("그만두기", CancelRemove, ButtonKind.Text, 12));
            ask.Children.Add(buttons);
            return ask;
        }

        if (card.Available is not null)
        {
            StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(view.AddLine(card.StateText, 13, Look.LinkText));
            Button get = view.AddButton("받기", () => StartInstall(card.Tool), ButtonKind.Primary, 12);
            get.Padding = new Thickness(12, 4);
            get.MinHeight = 30;
            get.IsEnabled = _session?.WriteProblem is null;
            row.Children.Add(get);
            return row;
        }

        TextBlock state = view.AddLine(card.StateText, 13, card.Status == CardStatus.UpToDate ? Look.OkText : Look.Faint);

        if (card.Status == CardStatus.NotInstalledUnknown)
        {
            ToolTip.SetTip(state, "아직 확인하지 못했다 — 처음 켰거나 닿지 못했다. 「새로 고침」으로 다시 묻는다");
        }

        return state;
    }

    /// <summary>⋯ — 쓰는 법 ↗ · 릴리스 노트 ↗ · 짝 · 프로젝트 없이 열기 · 이 판 지우기…</summary>
    private Control BuildToolMenu(ToolCard card, CardView view, Download? download, bool installed)
    {
        (Button more, MenuFlyout menu) = CardView.MoreButton($"{card.Title}의 일");

        // 머리 — 무엇의 차림표인가(툴 · 고른 판).
        string head = card.Picked is { } shown ? $"{card.Title} · {shown}" : card.Title;
        menu.Items.Add(new MenuItem { Header = new TextBlock { Text = head, FontSize = 11, Foreground = Look.Faint }, IsHitTestVisible = false });

        if (card.GuideUrl is { } guide)
        {
            view.AddMenuItem(menu, "쓰는 법 ↗", () => OpenPage(guide));
        }

        if (card.NotesUrl is { } notes)
        {
            view.AddMenuItem(menu, "릴리스 노트 ↗", () => OpenPage(notes));
        }

        if (card.PinLine is { } pin)
        {
            menu.Items.Add(new MenuItem
            {
                Header = view.Track(new TextBlock { Text = pin, FontFamily = Look.Mono, FontSize = 12, Foreground = card.PinWarnings.Count > 0 ? Look.TodoText : Look.Faint }),
                IsHitTestVisible = false,
            });
        }

        if (installed)
        {
            menu.Items.Add(new Separator());

            MenuItem run = view.AddMenuItem(menu, "프로젝트 없이 열기", () => RunTool(card.Tool));
            ToolTip.SetTip(run, "툴이 스스로 정한 것을 연다 — 프로젝트의 일은 작업대에서 연다");

            if (download is null)
            {
                view.AddMenuItem(menu, "이 판 지우기…", () => AskRemove(card.Tool, card.Picked!.Value), Look.Blocked);
            }
        }

        more.IsEnabled = menu.Items.Count > 1;   // 머리뿐이면 열 것이 없다
        return more;
    }

    /// <summary>목록 아래의 흐린 한 줄 — 짝이 다른 툴이 있다. 「자세히」를 누르면 툴마다의 까닭이 펼쳐진다.</summary>
    private Control BuildPinNotice(string summary, IReadOnlyList<ToolCard> cards)
    {
        CardView view = new("pins");
        _pinNotice = view;

        DockPanel line = new();
        Button details = view.AddButton(_pinDetails ? "접기" : "자세히", () =>
        {
            _pinDetails = !_pinDetails;
            Rebuild();
        }, ButtonKind.Link, 13);
        details.Padding = new Thickness(6, 0);
        details.MinHeight = 24;
        DockPanel.SetDock(details, Dock.Right);
        line.Children.Add(details);

        StackPanel text = new() { Orientation = Orientation.Horizontal, Spacing = 10 };
        text.Children.Add(Look.Icon(Look.InfoIcon, Look.Dim, 16, 2));
        TextBlock words = view.AddLine(summary, 13, Look.Dim);
        words.TextWrapping = TextWrapping.Wrap;
        text.Children.Add(words);
        line.Children.Add(text);

        StackPanel body = new() { Spacing = 6 };
        body.Children.Add(line);

        if (_pinDetails)
        {
            foreach (ToolCard card in cards)
            {
                foreach (string warning in card.PinWarnings)
                {
                    TextBlock detail = view.AddLine($"{card.Title} — {warning}", 12, Look.Faint);
                    detail.Margin = new Thickness(26, 0, 0, 0);
                    body.Children.Add(detail);
                }
            }
        }

        return new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            MaxWidth = 860,
            Padding = new Thickness(14, 10),
            CornerRadius = Look.Radius,
            Background = Look.Brush("#1E1E23"),
            Child = body,
        };
    }

    /// <summary>길잡이의 「툴」의 점 — 깔린 툴이 없으면 주황(할 일), 새 판이 있으면 파랑(알림).</summary>
    private void PaintToolsDot()
    {
        ToolsAttention attention = _session is null ? ToolsAttention.None : ToolCard.Attention(_session.Cards());
        _toolsDot.IsVisible = attention != ToolsAttention.None;
        _toolsDot.Fill = attention == ToolsAttention.NothingInstalled ? Look.Todo : Look.Accent;
        ToolTip.SetTip(_toolsDot, attention == ToolsAttention.NothingInstalled ? "깔린 툴이 없다" : "새 판이 있다");
    }
}
