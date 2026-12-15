using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly Dictionary<string, Listing> _received = [];
    private readonly HashSet<StudioPart> _chosen = [];
    private bool _marketBusy;
    private string _marketQuery = "";
    private string _projectTitle = "";
    private string? _marketNote;
    internal Task MarketTask { get; private set; } = Task.CompletedTask;
    internal CardView MarketHead { get; private set; } = new("market");
    internal List<CardView> MarketRows { get; } = [];
    internal TextBox MarketSearch { get; private set; } = new();
    internal TextBox StudioName { get; private set; } = new();

    private static readonly SemaphoreSlim PreviewSlots = new(2);

    private Control WithCover(Control detail, LibraryItem item, bool market)
    {
        bool portrait = item.Unit.Kind is "인물";
        bool picture = item.Unit.Kind is "인물" or "배경" or "컷인" or "팝업" or "이모지";
        int height = market ? 86 : 66;
        string icon = item.Unit.Kind switch
        {
            "원고" => Look.SampleIcon,
            "소리" => Look.AudioIcon,
            "모션" => Look.RigIcon,
            "Player 템플릿" => Look.PlayIcon,
            _ => Look.AssetsIcon,
        };
        var initial = Look.Icon(icon, Look.Soft, 26, fill: item.Unit.IsPlayer);
        initial.HorizontalAlignment = HorizontalAlignment.Center;
        initial.VerticalAlignment = VerticalAlignment.Center;
        var cover = new Border
        {
            Background = Look.Nav,
            Width = _narrow ? 82 : 128,
            Height = height,
            Child = initial,
            ClipToBounds = true,
            CornerRadius = new CornerRadius(5),
            Margin = new Thickness(0, 0, 16, 0)
        };
        if (picture)
        {
            int version = 0;
            Avalonia.Media.Imaging.Bitmap? bitmap = null;
            cover.Loaded += async (_, _) =>
            {
                int current = ++version;
                await PreviewSlots.WaitAsync();
                try
                {
                    if (version != current) return;
                    var raw = await Task.Run(() => _session!.PreviewPicture(item, market));
                    if (version != current || raw == null) return;
                    using var input = new MemoryStream(raw);
                    int width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(raw.AsSpan(16));
                    int heightPx = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(raw.AsSpan(20));
                    bitmap = heightPx > width
                        ? Avalonia.Media.Imaging.Bitmap.DecodeToHeight(input, Math.Min(heightPx, 240))
                        : Avalonia.Media.Imaging.Bitmap.DecodeToWidth(input, Math.Min(width, 320));
                    cover.Child = new Image { Source = bitmap, Stretch = portrait ? Stretch.Uniform : Stretch.UniformToFill };
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    ToolTip.SetTip(cover, "미리보기를 읽을 수 없습니다.");
                }
                finally { PreviewSlots.Release(); }
            };
            cover.Unloaded += (_, _) => { version++; cover.Child = initial; bitmap?.Dispose(); bitmap = null; };
        }
        DockPanel.SetDock(cover, Dock.Left);
        return new DockPanel { Children = { cover, detail } };
    }

    private Control BuildMarket()
    {
        CardView head = MarketHead = new("market");
        var session = _session!;
        StackPanel page = new() { Spacing = 16 };
        var library = session.StudioContents();
        var owned = library.Items.Select(i => i.Item.Id).ToHashSet();
        var market = session.MarketContents();
        var actions = Across(8);
        actions.Children.Add(head.AddButton("마켓 폴더", () =>
        {
            if (session.ShowMarket() is { } problem) SetStatus(problem);
        }));
        bool empty = market.Items.Count == 0;
        bool canList = library.Items.Any(part => part.Source == null);
        var openLibrary = head.AddButton("보관함", () =>
        {
            _fromProject = false;
            _libraryQuery = "";
            Navigate(Screen.Library);
        }, ButtonKind.Text);
        page.Children.Add(ActionBar(head.AddLine("마켓", Look.PageTitle, Look.Text, FontWeight.Bold), actions));
        bool sample = session.HasMarketSample;
        var intro = head.AddLine("이 PC에서만 공유됩니다. 그림, 소리 또는 원고 파일을 끌어 놓아 등록할 수 있습니다.", Look.BodySize, Look.Dim);
        if (!empty && sample && !market.Items.Any(o => o.Info.Creator == "KED 견본" && o.Item.Unit.Kind == "원고"))
            page.Children.Add(ActionBar(intro, SampleButton(head, ButtonKind.Text)));
        else page.Children.Add(intro);
        if (_marketNote != null) page.Children.Add(head.AddLine(_marketNote, Look.Detail, Look.Soft));
        if (market.Problems.Count > 0) page.Children.Add(head.AddLine($"확인 필요 {market.Problems.Count}건 · {market.Problems[0]}", Look.Detail, Look.TodoText));
        if (empty)
        {
            MarketRows.Clear();
            MarketSearch = new();
            _marketQuery = "";
            var buttons = Across(8);
            actions.Children.Add(openLibrary);
            buttons.Children.Add(RegistrationButton(head, true, true));
            if (sample) buttons.Children.Add(SampleButton(head, ButtonKind.Outline));
            if (!canList) buttons.Children.Add(SourceButton(head, session.Project()?.Project));
            page.Children.Add(CollectionPrompt("첫 콘텐츠를 등록해 보세요",
                sample ? "직접 만든 파일을 등록하거나 「모래 시장」의 원고, 인물, 배경과 음악을 추가하세요."
                    : canList ? "파일을 직접 등록하거나 보관함의 항목에서 ‘마켓 등록’을 누르세요."
                    : "프로젝트가 없어도 PNG 그림, WAV 소리, Story Director 원고를 등록할 수 있습니다.", buttons));
            if (!sample && session.PlayerTool is { } player)
                page.Children.Add(ActionBar(head.AddLine("Player를 설치하면 「모래 시장」 견본을 마켓에 추가할 수 있습니다.", Look.Detail, Look.Dim),
                    head.AddButton("도구 관리에서 확인", () => { _focusTool = player; Navigate(Screen.Tools); }, ButtonKind.Link)));
            return Page(page, top: 24);
        }
        actions.Children.Add(openLibrary);
        bool canCreate = library.Items.Any(part => part.Item.Unit.Kind == "원고");
        actions.Children.Add(RegistrationButton(head, true, !canCreate));
        if (canCreate)
            actions.Children.Add(head.AddButton("새 작품 만들기", () => Navigate(Screen.Studio), ButtonKind.Primary));
        MarketSearch = CollectionSearch("제목 · 창작자 · 종류 검색", _marketQuery);
        var count = head.AddLine("", Look.Detail, Look.LinkText);
        page.Children.Add(ActionBar(count, MarketSearch));
        var noResults = SearchPrompt(MarketSearch);
        StackPanel list = new() { Spacing = 8 };
        page.Children.Add(list);
        void Filter()
        {
            list.Children.Clear();
            MarketRows.Clear();
            foreach (var offer in market.Items)
            {
                var (item, info) = offer;
                if (!$"{item.Unit.Kind} {item.Unit.Name} {info.Title} {info.Creator}".Contains(_marketQuery.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                var row = new CardView(item.Id);
                MarketRows.Add(row);
                StackPanel lines = new() { Spacing = 6 };
                var title = Across(12);
                title.Children.Add(row.AddBadge(item.Unit.Kind));
                var label = Trim(row.AddLine(info.Title, Look.SectionTitle, Look.Text, FontWeight.SemiBold));
                label.MaxWidth = _narrow ? 260 : 500;
                title.Children.Add(label);
                lines.Children.Add(title);
                lines.Children.Add(Trim(row.AddLine($"{info.Creator}   ·   {item.Unit.Name}   ·   {item.Count}개 파일", Look.Detail, Look.Dim)));
                lines.Children.Add(row.AddLine("이용 조건   " + info.Terms, Look.Detail, Look.Soft));
                if (item.Player is { } player)
                    lines.Children.Add(row.AddLine($"프로젝트 {player.ProjectVersion} 호환 · 명세만 제공 · 실행 파일 별도", Look.Caption, Look.LinkText));
                bool have = owned.Contains(item.Id);
                var get = row.AddButton(have ? "보유 중" : "보관함에 담기", () =>
                {
                    if (!_marketBusy && !have)
                        MarketTask = MarketChange(() => session.Collect(offer), $"{info.Title} · 보관함에 담았습니다.");
                }, have ? ButtonKind.Text : ButtonKind.Outline);
                get.IsEnabled = !_marketBusy && !have;
                get.MinWidth = 112;
                var frame = Look.Frame(ActionBar(WithCover(lines, item, true), get), Look.Panel);
                frame.Padding = Look.RowPadding;
                row.Root = frame;
                list.Children.Add(frame);
            }
            count.Text = $"무료 항목 {MarketRows.Count}개    ·    보관함 {owned.Count}개";
            if (MarketRows.Count == 0)
                list.Children.Add(noResults);
        }
        var search = MarketSearch;
        search.TextChanged += (_, _) => { if (_screen == Screen.Market && search == MarketSearch) { _marketQuery = search.Text ?? ""; Filter(); } };
        Filter();
        var scroll = Page(page, top: 24);
        scroll.Tag = (Screen.Market, _marketQuery);
        if (_body.Child is ScrollViewer old && Equals(old.Tag, scroll.Tag))
        {
            var offset = old.Offset;
            scroll.Loaded += (_, _) => scroll.Offset = offset;
        }
        return scroll;
    }

    private Button SampleButton(CardView head, ButtonKind kind)
    {
        var button = head.AddButton("견본 추가", () =>
        {
            if (!_marketBusy) MarketTask = AddSampleAsync();
        }, kind);
        button.IsEnabled = !_marketBusy;
        return button;
    }

    private async Task AddSampleAsync()
    {
        _marketQuery = "";
        _marketBusy = true;
        _marketNote = "Player 견본을 확인하고 있습니다…";
        Rebuild();
        try
        {
            var result = await Task.Run(_session!.AddMarketSample);
            _marketNote = result.Problems.Count > 0
                ? $"견본 {result.Items.Count}개 추가 · 확인 필요 {result.Problems.Count}건 · {result.Problems[0]}"
                : result.Items.Count == 0 ? "이미 추가된 견본입니다."
                : $"견본 {result.Items.Count}개를 추가했습니다. 원고를 보관함에 담으면 새 작품을 만들 수 있습니다.";
        }
        finally
        {
            _marketBusy = false;
            if (_screen == Screen.Market) Rebuild();
        }
    }

    private async Task MarketChange(Func<LibraryResult> perform, string success)
    {
        _marketBusy = true;
        _marketNote = "패키지 확인 중…";
        Rebuild();
        try
        {
            var result = await Task.Run(perform);
            _marketNote = result.Problem ?? success;
            SetStatus(_marketNote);
        }
        finally
        {
            _marketBusy = false;
            if (_screen is Screen.Market or Screen.Library or Screen.Studio) Rebuild();
        }
    }
}
