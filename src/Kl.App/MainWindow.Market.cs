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
        }, empty && canList ? ButtonKind.Primary : ButtonKind.Text);
        page.Children.Add(ActionBar(head.AddLine("마켓", Look.PageTitle, Look.Text, FontWeight.Bold), actions));
        page.Children.Add(head.AddLine("이 PC에서 무료로 공유하는 원고와 에셋입니다.", Look.BodySize, Look.Dim));
        if (_marketNote != null) page.Children.Add(head.AddLine(_marketNote, Look.Detail, Look.Soft));
        if (market.Problems.Count > 0) page.Children.Add(head.AddLine($"확인 필요 {market.Problems.Count}건 · {market.Problems[0]}", Look.Detail, Look.TodoText));
        if (empty)
        {
            MarketRows.Clear();
            MarketSearch = new();
            _marketQuery = "";
            var buttons = Across(8);
            if (!canList) buttons.Children.Add(SourceButton(head, session.Project()?.Project));
            buttons.Children.Add(openLibrary);
            page.Children.Add(CollectionPrompt("등록된 항목이 없습니다",
                canList ? "보관함에서 직접 만든 항목의 ‘마켓 등록’을 누르세요."
                    : "직접 만든 원고나 에셋을 보관함에 담은 뒤 마켓에 등록하세요.", buttons));
            return Page(page, top: 24);
        }
        actions.Children.Add(openLibrary);
        if (library.Items.Any(part => part.Item.Unit.Kind == "원고"))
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

    private async void EditListing(LibraryItem item)
    {
        if (_marketBusy || _libraryBusy) return;
        Window dialog = new()
        {
            Title = "로컬 마켓 등록",
            Width = 480,
            Height = 460,
            CanResize = false,
            Background = Look.Body,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        StackPanel page = new() { Margin = new Thickness(24), Spacing = 12 };
        CardView controls = new("listing");
        page.Children.Add(controls.AddLine("무료 항목 등록", Look.SectionTitle, Look.Text, FontWeight.Bold));
        page.Children.Add(controls.AddLine("직접 배포할 수 있는 자료만 등록하세요. 이 PC의 마켓 폴더에 복사하며 외부로 전송하지 않습니다.", Look.Detail, Look.Dim));
        TextBox Field(string caption, int max, string initial = "")
        {
            page.Children.Add(controls.AddLine(caption, Look.Detail, Look.Soft));
            var field = Look.PaintBox(new TextBox { MaxLength = max, Text = initial, Height = 36 });
            page.Children.Add(field);
            return field;
        }
        var name = Field("표시할 제목", 80, item.Unit.Name);
        var author = Field("창작자", 60);
        var terms = Field("이용 조건과 표시 방법", 300);
        var buttons = Across(10);
        buttons.Children.Add(controls.AddButton("취소", () => dialog.Close()));
        var submit = controls.AddButton("이 PC에 등록", () => dialog.Close(new Listing(name.Text!.Trim(), author.Text!.Trim(), terms.Text!.Trim())), ButtonKind.Primary);
        buttons.Children.Add(submit);
        void Ready() => submit.IsEnabled = new[] { name, author, terms }.All(t => !string.IsNullOrWhiteSpace(t.Text));
        foreach (var field in new[] { name, author, terms }) field.TextChanged += (_, _) => Ready();
        Ready();
        page.Children.Add(buttons);
        dialog.Content = new ScrollViewer { Content = page };
        if (await dialog.ShowDialog<Listing?>(this) is { } info)
            await (MarketTask = MarketChange(() => _session!.ListLocally(item, info), $"{info.Title} · 로컬 마켓에 등록했습니다."));
    }
}
