using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private Task<LibraryList<BasicMaterial>>? _materialCatalog;
    private string _materialCategory = "배경", _materialQuery = "";
    private string? _materialKey;
    internal Task LoadingMaterials { get; private set; } = Task.CompletedTask;
    internal TextBox MaterialSearch { get; private set; } = new();

    private Control BuildMaterials()
    {
        var search = MaterialSearch = CollectionSearch("이름 · 태그 검색", _materialQuery);
        AutomationProperties.SetName(search, "기본 소재 검색");
        var tabs = Across(4);
        var title = Look.Label("기본 소재", _narrow ? 20 : Look.PageTitle, Look.Text, FontWeight.Bold);
        var head = new StackPanel { Spacing = 14, Margin = new Thickness(0, 0, 0, 16),
            Children = { ActionBar(title, search), new Border { Child = tabs, BorderBrush = Look.Line,
                BorderThickness = new Thickness(0, 0, 0, 1) } } };
        DockPanel.SetDock(head, Dock.Top);
        var body = new Border { Child = Look.Label("기본 소재를 읽고 있습니다…", Look.BodySize, Look.Dim) };
        var page = new DockPanel { Margin = new Thickness(_narrow ? 14 : 24, 18), Children = { head, body } };
        LoadingMaterials = Load();
        return page;

        async Task Load()
        {
            var catalog = await (_materialCatalog ??= Task.Run(BasicMaterial.ReadCatalog));
            if (_screen != Screen.Materials || MaterialSearch != search) return;
            if (catalog.Problems.Count > 0)
            {
                var warning = Trim(Look.Label($"소재 {catalog.Problems.Count}개를 읽지 못했습니다.  {catalog.Problems[0]}",
                    Look.Detail, Look.TodoText), string.Join("\n", catalog.Problems));
                head.Children.Add(warning);
            }

            var buttons = new Dictionary<string, Button>();
            foreach (string category in BasicMaterial.Categories)
            {
                var count = catalog.Items.Count(x => x.Category == category);
                var tab = Look.Paint(new Button { Content = $"{category}  {count}", FontSize = Look.BodySize,
                    Padding = new Thickness(_narrow ? 10 : 16, 9) }, ButtonKind.Text);
                AutomationProperties.SetName(tab, category);
                tab.BorderThickness = new Thickness(0, 0, 0, 2);
                tab.CornerRadius = default;
                tab.Click += (_, _) =>
                {
                    if (category == _materialCategory) return;
                    _materialCategory = category;
                    _materialKey = null;
                    _materialQuery = "";
                    search.Text = "";
                    Fill();
                };
                tabs.Children.Add(tab);
                buttons.Add(category, tab);
            }

            void Fill()
            {
                StopMaterialAudio();
                foreach (var (category, tab) in buttons)
                {
                    bool active = category == _materialCategory;
                    tab.BorderBrush = active ? Look.Accent : Look.Transparent;
                    tab.FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal;
                    tab.Foreground = active ? Look.Text : Look.Dim;
                    AutomationProperties.SetItemStatus(tab, active ? "현재 목록" : "");
                }
                var all = catalog.Items.Where(x => x.Category == _materialCategory).ToArray();
                var matches = all.Where(x => $"{x.Name} {x.Tags} {x.Set} {x.File.Name}"
                    .Contains(_materialQuery.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
                body.Child = all.Length == 0
                    ? CollectionPrompt($"아직 준비된 {_materialCategory} 소재가 없습니다", "다른 종류의 기본 소재를 둘러보세요.", Across(0))
                    : matches.Length == 0 ? SearchPrompt(search)
                    : matches[0].Duration != null ? MaterialAudioRows(matches) : MaterialPictures(matches, all);
            }
            search.TextChanged += (_, _) =>
            {
                if (_screen != Screen.Materials || search != MaterialSearch || _materialQuery == search.Text) return;
                _materialQuery = search.Text ?? "";
                Fill();
            };
            Fill();
        }
    }

    private static Bitmap? LoadMaterialImage(string path, int width)
    {
        try
        {
            using var input = File.OpenRead(path);
            return Bitmap.DecodeToWidth(input, width);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    private static Control MaterialImage(BasicMaterial item, bool small)
    {
        int width = small ? 240 : 1280;
        var image = new Image { Stretch = small && item.Category == "배경" ? Stretch.UniformToFill : Stretch.Uniform };
        var frame = new Border { Background = Look.Nav, ClipToBounds = true, CornerRadius = Look.Radius };
        frame.Loaded += (_, _) =>
        {
            image.Source = LoadMaterialImage(item.File.FilePath, width);
            frame.Child = image.Source != null ? image : Look.Label("미리보기 불가", Look.Caption, Look.Dim);
        };
        frame.Unloaded += (_, _) =>
        {
            var bitmap = image.Source as Bitmap;
            image.Source = null;
            bitmap?.Dispose();
        };
        return frame;
    }

    private Control MaterialPictures(BasicMaterial[] matches, BasicMaterial[] all)
    {
        var rows = new StackPanel { Spacing = 6 };
        var browser = new ScrollViewer { Content = rows, Width = _narrow ? 224 : 330,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        DockPanel.SetDock(browser, Dock.Left);
        var right = new Border { Margin = new Thickness(_narrow ? 12 : 20, 0, 0, 0) };
        var buttons = new Dictionary<BasicMaterial, Button>();
        foreach (var group in matches.GroupBy(x => x.Set))
        {
            if (group.Key is { } set)
            {
                var label = Trim(Look.Label(set, Look.BodySize, Look.Soft, FontWeight.SemiBold));
                var members = all.Where(x => x.Set == set).ToArray();
                var addSet = Look.Paint(new Button { Content = $"세트 추가 ({members.Length})…", FontSize = Look.Detail,
                    Padding = new Thickness(6, 5) }, ButtonKind.Link);
                addSet.Click += (_, _) => AddMaterials(set, members);
                rows.Children.Add(ActionBar(label, addSet));
            }
            foreach (var item in group)
            {
                var cover = MaterialImage(item, true);
                cover.Width = _narrow ? 80 : 120;
                cover.Height = cover.Width * 9 / 16;
                cover.Margin = new Thickness(0, 0, _narrow ? 9 : 14, 0);
                DockPanel.SetDock(cover, Dock.Left);
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 5,
                    Children = { Trim(Look.Label(item.Name, _narrow ? 14 : 16, Look.Text, FontWeight.SemiBold)),
                        Trim(Look.Label(item.Tags, Look.Detail, Look.Dim)) } };
                var select = Look.Paint(new Button { Content = new DockPanel { Children = { cover, text } },
                    Padding = new Thickness(_narrow ? 8 : 10), HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch }, ButtonKind.Text);
                select.BorderThickness = new Thickness(1);
                AutomationProperties.SetName(select, item.Name);
                select.Click += (_, _) => Select(item);
                buttons.Add(item, select);
                rows.Children.Add(select);
            }
        }

        void Select(BasicMaterial item)
        {
            _materialKey = item.File.FilePath;
            foreach (var (entry, row) in buttons)
            {
                row.Background = entry == item ? Look.Selected : Look.Panel;
                row.BorderBrush = entry == item ? Look.Accent : Look.TileLine;
                AutomationProperties.SetItemStatus(row, entry == item ? "선택됨" : "");
            }
            var picture = MaterialImage(item, false);
            var zoom = Look.Paint(new Button { Content = picture, Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }, ButtonKind.Text);
            AutomationProperties.SetName(zoom, item.Name + " 확대");
            ToolTip.SetTip(zoom, "크게 보기");
            zoom.Click += (_, _) => ShowScreenshot(matches.Select(x => new CatalogScreenshot(x.Name, x.File.FilePath)).ToList(),
                Array.IndexOf(matches, item), shot => LoadMaterialImage(shot.Path, 1672));
            var caption = new StackPanel { Spacing = 5, Children =
            {
                Trim(Look.Label(item.Name, 18, Look.Text, FontWeight.Bold)),
                Trim(Look.Label($"{Path.GetFileName(item.File.FilePath)}   ·   {item.Size}", Look.Detail, Look.Dim))
            } };
            var add = Look.Paint(new Button { Content = "프로젝트에 추가…", MinHeight = 38,
                Padding = new Thickness(14, 6), VerticalAlignment = VerticalAlignment.Center }, ButtonKind.Primary);
            add.Click += (_, _) => AddMaterials(item.Name, [item]);
            var footer = ActionBar(caption, add);
            footer.Margin = new Thickness(14, 12);
            DockPanel.SetDock(footer, Dock.Bottom);
            var preview = Look.Frame(new DockPanel { Children = { footer, zoom } }, Look.Panel);
            preview.VerticalAlignment = VerticalAlignment.Top;
            preview.MaxHeight = 760;
            preview.SizeChanged += (_, e) => zoom.MaxHeight = Math.Max(120, e.NewSize.Width * 9 / 16);
            right.Child = preview;
        }
        Select(matches.FirstOrDefault(x => x.File.FilePath == _materialKey) ?? matches[0]);
        return new DockPanel { Children = { browser, right } };
    }

    private Control MaterialAudioRows(BasicMaterial[] matches)
    {
        var rows = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Top };
        foreach (var item in matches)
        {
            var play = Look.Paint(new Button { Width = 36, Height = 36, Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Content = Look.Icon(Look.PlayIcon, Look.Accent, 17, fill: true) }, ButtonKind.Outline);
            AutomationProperties.SetName(play, item.Name + " 미리 듣기");
            ToolTip.SetTip(play, "미리 듣기");
            play.Click += (_, _) => ToggleMaterialAudio(item, play);
            DockPanel.SetDock(play, Dock.Left);
            var info = new StackPanel { Margin = new Thickness(14, 0), Spacing = 4, VerticalAlignment = VerticalAlignment.Center,
                Children = { Trim(Look.Label(item.Name, 15, Look.Text, FontWeight.SemiBold)),
                    Trim(Look.Label(item.Tags, Look.Detail, Look.Dim)) } };
            var actions = Across(_narrow ? 14 : 32);
            var d = item.Duration!.Value;
            string length = d.TotalSeconds < 1 ? $"{d.TotalSeconds:0.00}초" : $"{(int)d.TotalMinutes}:{d.Seconds:00}";
            actions.Children.Add(Look.Label(length, Look.BodySize, Look.Soft));
            var add = Look.Paint(new Button { Content = "프로젝트에 추가…", FontSize = Look.Detail }, ButtonKind.Outline);
            AutomationProperties.SetName(add, item.Name + " 프로젝트에 추가");
            add.Click += (_, _) => AddMaterials(item.Name, [item]);
            actions.Children.Add(add);
            rows.Children.Add(new Border { Padding = Look.RowPadding, Background = Look.Panel,
                Child = ActionBar(new DockPanel { Children = { play, info } }, actions) });
        }
        var table = Look.Frame(rows, Look.Line);
        table.VerticalAlignment = VerticalAlignment.Top;
        return new ScrollViewer { Content = table };
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool PlayMaterialSound(string? path, nint module, uint flags);

    internal Func<string?, bool> PlayMaterial { get; init; } = path =>
    {
        if (!OperatingSystem.IsWindows()) return false;
        const uint asyncFileNoDefault = 0x20000 | 0x0001 | 0x0002;
        try { return PlayMaterialSound(path, 0, path == null ? 0 : asyncFileNoDefault); }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return false; }
    };

    private Button? _playingMaterial;
    private DispatcherTimer? _materialTimer;

    private void StopMaterialAudio()
    {
        if (_playingMaterial is not { } play) return;
        PlayMaterial(null);
        _materialTimer?.Stop();
        _materialTimer = null;
        _playingMaterial = null;
        play.Content = Look.Icon(Look.PlayIcon, Look.Accent, 17, fill: true);
        AutomationProperties.SetName(play, (string)play.Tag! + " 미리 듣기");
        ToolTip.SetTip(play, "미리 듣기");
    }

    private void ToggleMaterialAudio(BasicMaterial item, Button play)
    {
        bool stop = _playingMaterial == play;
        StopMaterialAudio();
        if (stop) return;
        if (!PlayMaterial(item.File.FilePath))
        {
            SetStatus($"{item.Name} · 소리를 재생할 수 없습니다.");
            return;
        }
        _playingMaterial = play;
        play.Tag = item.Name;
        play.Content = Look.Icon("M6 6H18V18H6Z", Look.Accent, 16, fill: true);
        AutomationProperties.SetName(play, item.Name + " 정지");
        ToolTip.SetTip(play, "정지");
        _materialTimer = new DispatcherTimer { Interval = item.Duration!.Value };
        _materialTimer.Tick += (sender, _) => { if (sender == _materialTimer) StopMaterialAudio(); };
        _materialTimer.Start();
    }
}
