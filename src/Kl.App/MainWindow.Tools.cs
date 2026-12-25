using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

// 툴 관리(docs/SPEC.md §8.1). 사용 버전과 최신 버전을 비교하고 설치, 업데이트, 정리를 시작한다.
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

    internal CardView SettingsHead { get; private set; } = new("settings");
    internal Action? ShowWorkspaceSettings { get; set; }

    private Control BuildSettings()
    {
        var head = SettingsHead = new("settings");
        var page = new StackPanel { Spacing = 16, Margin = new Thickness(20, 16) };
        page.Children.Add(ActionBar(head.AddLine("설정", 18, Look.Text, FontWeight.SemiBold),
            head.AddButton("돌아가기", () => Navigate(_settingsReturn))));
        void Row(string label, string text, Button action)
        {
            var lines = new StackPanel { Spacing = 4 };
            lines.Children.Add(head.AddLine(label, 14, Look.Text, FontWeight.SemiBold));
            lines.Children.Add(head.AddLine(text, 13, Look.Dim));
            var frame = Look.Frame(ActionBar(lines, action), Look.Panel);
            frame.Padding = Look.RowPadding;
            page.Children.Add(frame);
        }
        if (ShowWorkspaceSettings is { } workspace)
            Row("워크스페이스", "도구 모음 · 단축키 · 창 배치", head.AddButton("작업 공간 설정…", workspace));
        Row("도구 설치 및 업데이트", _session!.AutoInstallEditors ? "처음 사용할 때 자동 설치" : "처음 사용할 때 설치 확인",
            head.AddButton("도구 관리…", () => Navigate(Screen.Tools)));
        return new ScrollViewer { Content = page };
    }

    private Control BuildTools()
    {
        IReadOnlyList<ToolCard> cards = _session!.Cards();
        StackPanel page = new() { Spacing = Look.SectionGap };

        _toolsHead = new CardView("tools");
        IReadOnlyList<ToolChange> updates = ToolChange.Updates(cards);
        IReadOnlyList<ToolChange> cleanup = ToolChange.Cleanup(cards);
        DockPanel header = new();
        StackPanel right = Across(8);
        if (_applying)
        {
            right.Children.Add(_toolsHead.AddButton("전체 중단", CancelDownloads));
        }
        else
        {
            if (cleanup.Count > 0)
            {
                Button old = _toolsHead.AddButton("이전 버전 정리", () => ReviewChanges(cleanup, cleanup: true));
                old.IsEnabled = CanChange && _session.WriteProblem is null;
                right.Children.Add(old);
            }

            Button refresh = _toolsHead.AddButton(_refreshing ? "확인 중…" : "새로 고침", async () => await RefreshAsync());
            refresh.IsEnabled = CanChange;
            ToolTip.SetTip(refresh, "업데이트 확인");
            right.Children.Add(refresh);
            if (updates.Count > 0)
            {
                Button update = _toolsHead.AddButton("모두 업데이트", () => ReviewChanges(updates), ButtonKind.Primary);
                update.IsEnabled = CanChange && _session.WriteProblem is null;
                ToolTip.SetTip(update, $"설치된 도구 {updates.Count}개의 새 버전을 확인합니다.");
                right.Children.Add(update);
            }
        }
        DockPanel.SetDock(right, Dock.Right);
        header.Children.Add(right);
        StackPanel title = new() { Spacing = 4 };
        var path = Across(6);
        if (!_launcher) path.Children.Add(_toolsHead.AddButton("설정", () => Navigate(Screen.Settings), ButtonKind.Link));
        path.Children.Add(_toolsHead.AddLine(_launcher ? "설치 및 업데이트" : " /  도구 관리", 17, Look.Text, FontWeight.SemiBold));
        title.Children.Add(path);
        string counts = $"제작 도구 {cards.Count(card => card.Picked is not null)}/{cards.Count}개 설치  ·  ";
        counts += _session.Offline ? "오프라인" : $"업데이트 {updates.Count}개";
        if (!_session.Offline && !_narrow && _checkedAt is { } checkedAt)
        {
            counts += $"  ·  마지막 조회 시도 {checkedAt:HH:mm}";
        }
        title.Children.Add(Look.Label(counts, Look.Detail, Look.Dim));
        header.Children.Add(title);
        page.Children.Add(header);
        var automatic = new CheckBox
        {
            Content = "처음 사용하는 편집기 자동 설치", IsChecked = _session.AutoInstallEditors,
            Foreground = Look.Text, IsEnabled = !_session.Offline && _session.WriteProblem == null,
        };
        automatic.IsCheckedChanged += (_, _) => _session.AutoInstallEditors = automatic.IsChecked == true;
        page.Children.Add(new StackPanel { Spacing = 3, Children =
        {
            automatic, Look.Label(_session.Offline ? "오프라인에서는 설치된 도구만 사용할 수 있습니다." :
                "자동 설치 대상은 Story Director·Tools·Assets입니다. 모두 업데이트는 아래 제작 도구에만 적용됩니다.", Look.Caption, Look.Dim),
        } });

        if (_pending is { } plan)
        {
            page.Children.Add(BuildReview(plan));
        }
        else if (_changeResult is not null)
        {
            page.Children.Add(_toolsHead.AddLine(_changeResult, Look.Detail, Look.Soft));
        }

        StackPanel rows = new();
        Grid labels = ToolGrid();
        string[] columns = ["도구", "사용 버전", "최신 버전", "상태 및 작업"];
        for (int i = 0; i < columns.Length; i++)
        {
            AddCell(labels, Look.Label(columns[i], Look.Caption, Look.Dim, FontWeight.Medium), i);
        }
        rows.Children.Add(Look.TableHeading(labels));
        Control? focused = null;

        foreach (ToolCard card in cards)
        {
            CardView view = BuildToolRow(card);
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

        if (_launcher) page.Children.Add(BuildComponents());

        if (focused is not null)
        {
            // 작업대에서 깔리지 않은 툴을 눌러 왔다 — 그 줄을 보이게 한다.
            Dispatcher.UIThread.Post(() => focused.BringIntoView(), DispatcherPriority.Loaded);
        }

        _focusTool = null;
        return Page(page);
    }

    /// <summary>줄의 칸 — 이름 · 설명(넓게) · 판 · 상태 · ⋯.</summary>
    private Grid ToolGrid() => new() { ColumnDefinitions = new ColumnDefinitions(_narrow ? "*,8,88,8,76,8,184,8,32" : "*,16,112,16,104,16,228,16,32") };

    private CardView BuildToolRow(ToolCard card)
    {
        CardView view = new(card.Tool);
        _downloads.TryGetValue(card.Tool, out Download? download);
        bool installed = card.Picked is not null;

        // 이름 · 한 줄 설명 · 알릴 것(확인하지 못했다 · 런처가 낡았다 · 자리 파일).
        StackPanel words = new() { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(Trim(view.AddLine(card.Title, Look.BodySize, Look.Text, FontWeight.SemiBold)));

        if (card.Summary is { Length: > 0 } summary)
        {
            TextBlock description = view.AddLine(summary, Look.Caption, Look.Dim);
            description.MaxLines = 2;
            description.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTip.SetTip(description, summary);
            words.Children.Add(description);
        }

        if (_failedInstalls.TryGetValue(card.Tool, out var failure) && failure.Version == card.Available)
            words.Children.Add(view.AddLine($"{failure.Version} 설치 실패 · {failure.Reason}", Look.Caption, Look.Blocked));

        foreach (string notice in card.Notices)
        {
            words.Children.Add(view.AddLine(notice, Look.Caption, notice.Contains("런처를 업데이트", StringComparison.Ordinal) ? Look.TodoText : Look.Faint));
        }

        if (card.PinLine is { } pin)
        {
            ToolTip.SetTip(words, pin);
        }

        Grid grid = ToolGrid();
        AddCell(grid, words, 0);
        AddCell(grid, BuildVersionCell(card, view), 1);
        TextBlock latest = view.AddLine(card.Latest?.ToString() ?? "—", Look.Detail, card.Available is null ? Look.Soft : Look.LinkText);
        if (card.NotesUrl is { } notes)
        {
            StackPanel link = Across(4);
            link.Children.Add(latest);
            link.Children.Add(Look.Icon(Look.ExternalIcon, Look.LinkText, 12));
            Button release = Look.Paint(new Button { Content = link, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center }, ButtonKind.Link);
            AutomationProperties.SetName(release, $"{card.Title} {card.Latest} 릴리스 노트 열기");
            release.Click += (_, _) => OpenPage(notes);
            ToolTip.SetTip(release, "릴리스 노트 열기");
            AddCell(grid, release, 2);
        }
        else
        {
            AddCell(grid, latest, 2);
        }
        AddCell(grid, BuildStateCell(card, view, download), 3);
        AddCell(grid, BuildToolMenu(card, view, download, installed), 4);

        bool focused = card.Tool == _focusTool;

        view.Root = new Border
        {
            Padding = Look.RowPadding,
            Background = focused ? Look.InfoPanel : card.Status == CardStatus.UpdateAvailable ? Look.Panel : Look.Transparent,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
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
            IsEnabled = card.InstalledVersions.Count > 1 && CanChange,
        });

        ToolTip.SetTip(pick, card.InstalledVersions.Count > 1
            ? "사용할 버전을 선택하세요. 다른 버전도 유지됩니다."
            : $"설치 버전 {picked}");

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
            download.Text.TextTrimming = TextTrimming.CharacterEllipsis;
            top.Children.Add(download.Text);

            download.Bar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 4, MinHeight = 4, CornerRadius = new CornerRadius(2) };
            download.Version = card.Available;
            ShowProgress(download);

            return new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { top, download.Bar } };
        }

        if (card.Picked is { } picked && _confirmRemove == (card.Tool, picked))
        {
            StackPanel ask = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            ask.Children.Add(view.AddLine($"{picked} 버전을 삭제합니다. 도구 설정은 유지됩니다.", 12, Look.Blocked));
            StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
            buttons.Children.Add(view.AddButton("삭제", () => RemoveVersion(card.Tool, picked), ButtonKind.Danger, 12));
            buttons.Children.Add(view.AddButton("취소", CancelRemove, ButtonKind.Text, 12));
            ask.Children.Add(buttons);
            return ask;
        }

        if (card.Available is { } version)
        {
            bool update = card.Picked is not null;
            DockPanel row = new() { VerticalAlignment = VerticalAlignment.Center };
            bool retry = _failedInstalls.TryGetValue(card.Tool, out var failure) && failure.Version == version;
            Button get = view.AddButton(retry ? "다시 시도" : update ? "업데이트" : "설치", () =>
            {
                if (update)
                {
                    ReviewChanges([new ToolChange(card.Tool, card.Title, card.Picked, version)]);
                }
                else
                {
                    StartInstall(card.Tool);
                }
            }, ButtonKind.Outline, Look.Detail);
            get.Padding = new Thickness(_narrow ? 8 : 12, 4);
            get.IsEnabled = (update ? CanChange : CanInstall) && _session?.WriteProblem is null;
            DockPanel.SetDock(get, Dock.Right);
            row.Children.Add(get);
            row.Children.Add(view.AddLine(card.StateText, Look.Detail, update ? Look.LinkText : Look.Dim));
            return row;
        }

        if (_session!.Offline) return view.AddLine(card.Picked == null ? "미설치" : "설치됨", Look.Detail, Look.Soft);
        TextBlock state = view.AddLine(card.StateText, Look.Detail, Look.Soft);
        if (card.Status == CardStatus.NotInstalledUnknown)
        {
            ToolTip.SetTip(state, "새로 고침으로 릴리스를 다시 확인하세요.");
        }

        return state;
    }

    /// <summary>⋯ — 사용 가이드 · 릴리스 노트 · 짝 · 프로젝트 없이 열기 · 이 판 지우기…</summary>
    private Control BuildToolMenu(ToolCard card, CardView view, Download? download, bool installed)
    {
        (Button more, MenuFlyout menu) = CardView.MoreButton($"{card.Title} 추가 작업");

        // 머리 — 무엇의 차림표인가(툴 · 고른 판).
        string head = card.Picked is { } shown ? $"{card.Title} · {shown}" : card.Title;
        menu.Items.Add(new MenuItem { Header = new TextBlock { Text = head, FontSize = 11, Foreground = Look.Faint }, IsHitTestVisible = false });

        if (card.GuideUrl is { } guide)
        {
            view.AddMenuItem(menu, "사용 가이드", () => OpenPage(guide));
        }

        if (card.NotesUrl is { } notes)
        {
            view.AddMenuItem(menu, "릴리스 노트", () => OpenPage(notes));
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
            ToolTip.SetTip(run, "프로젝트를 지정하지 않고 도구를 실행합니다.");

            if (download is null && CanChange)
            {
                view.AddMenuItem(menu, "이 버전 삭제…", () => AskRemove(card.Tool, card.Picked!.Value), Look.Blocked);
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

        DockPanel text = new();
        Control icon = Look.Icon(Look.InfoIcon, Look.Dim, 16, 2);
        icon.Margin = new Thickness(0, 0, 8, 0);
        text.Children.Add(icon);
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
        _toolsDot.IsVisible = attention == ToolsAttention.Update;
        _toolsDot.Fill = Look.Accent;
        ToolTip.SetTip(_toolsDot, "도구 업데이트 가능");
    }
}
