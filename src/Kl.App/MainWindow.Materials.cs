using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private string? _materialFolder, _materialCategory, _materialKey;
    private string _materialQuery = "";
    private int _materialPage;
    private CancellationTokenSource? _materialRead;
    internal Task LoadingMaterials { get; private set; } = Task.CompletedTask;
    internal TextBox MaterialSearch { get; private set; } = new();

    internal void ConnectMaterials(IReadOnlyList<string> folders)
    {
        if (_screen != Screen.Materials || _session == null) return;
        if (folders.Count == 0) { SetStatus("이미지나 소리가 들어 있는 폴더를 끌어 놓으세요."); return; }
        var results = folders.Select(_session.ConnectMaterialFolder).ToArray();
        if (results.Any(r => r.Problem == null))
            ChangeMaterialFolder(results.First(r => r.Problem == null).Folder);
        SetStatus(results.FirstOrDefault(r => r.Problem != null).Problem ?? "");
    }

    private void ChangeMaterialFolder(string? folder)
    {
        _materialFolder = folder;
        _materialKey = _materialCategory = null;
        _materialQuery = "";
        _materialPage = 0;
        Rebuild();
    }

    private Control MaterialToolbar(string? folder, TextBox search)
    {
        var session = _session!;
        var folders = session.MaterialFolders.ToArray();
        var duplicates = folders.Select(Path.GetFileName).Append("기본 소재")
            .GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = folders.Select(p => duplicates.Contains(Path.GetFileName(p))
            ? $"{Path.GetFileName(p)}  ·  {Path.GetDirectoryName(p)}" : Path.GetFileName(p)).Prepend("기본 소재").ToArray();
        var choose = Look.PaintCombo(new ComboBox
        {
            ItemsSource = names, SelectedIndex = Array.IndexOf(folders, folder) + 1,
            Width = 166, VerticalAlignment = VerticalAlignment.Center
        });
        AutomationProperties.SetName(choose, "소재 폴더 선택");
        choose.SelectionChanged += (_, _) =>
        {
            if (choose.SelectedIndex < 0 || search != MaterialSearch || _screen != Screen.Materials) return;
            ChangeMaterialFolder(choose.SelectedIndex == 0 ? null : folders[choose.SelectedIndex - 1]);
        };
        var connect = WithIcon(Look.Paint(new Button { Content = "폴더 연결…" }, ButtonKind.Outline), Look.FolderAddIcon);
        ToolTip.SetTip(connect, "폴더를 고르거나 이 화면에 끌어 놓으세요. 파일은 원래 위치에 둡니다.");
        connect.Click += (_, _) => PickAndRun("연결할 소재 폴더 선택", path => ConnectMaterials([path]));
        var title = Across(8);
        title.Children.Add(Look.Label("소재 폴더", 18, Look.Text, FontWeight.Bold));
        title.Children.Add(choose);
        title.Children.Add(connect);

        string path = folder ?? MaterialFolder.BundledPath;
        var location = Trim(Look.Label(ProjectRow.ShortPath(path, 40), Look.Detail, Look.Dim), path);
        location.VerticalAlignment = VerticalAlignment.Center;
        var actions = Across(6);
        void Action(string name, string description, Action run)
        {
            var button = Look.Paint(new Button { Content = name, FontSize = Look.Detail, Padding = new Thickness(7, 4) }, ButtonKind.Link);
            button.Click += (_, _) => run();
            ToolTip.SetTip(button, description);
            actions.Children.Add(button);
        }
        Action("폴더 열기", path, () => ShowFolder(path));
        Action("새로 고침", "폴더 다시 읽기 (F5)", Rebuild);
        if (folder != null)
            Action("연결 해제", "목록에서만 뺍니다. 원본 파일은 그대로 둡니다.", () =>
            {
                if (!session.DisconnectMaterialFolder(folder)) { SetStatus("목록을 저장하지 못했습니다."); return; }
                ChangeMaterialFolder(null);
                SetStatus("폴더 연결을 해제했습니다. 원본 파일은 그대로 두었습니다.");
            });

        return new StackPanel { Spacing = 6, Children = { ActionBar(title, search), ActionBar(location, actions) } };
    }

    private Control BuildMaterials()
    {
        var folder = _materialFolder;
        var search = MaterialSearch = CollectionSearch(folder == null ? "이름 · 태그 검색" : "파일명 · 하위 폴더 검색", _materialQuery);
        AutomationProperties.SetName(search, "소재 검색");
        var head = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 14),
            Children = { MaterialToolbar(folder, search) } };
        DockPanel.SetDock(head, Dock.Top);
        var body = new Border { Child = Look.Label("소재를 읽고 있습니다…", Look.BodySize, Look.Dim) };
        var page = new DockPanel { Margin = new Thickness(14, 18), Children = { head, body } };
        DragDrop.SetAllowDrop(page, true);
        DragDrop.AddDragOverHandler(page, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Link : DragDropEffects.None;
            e.Handled = true;
        });
        DragDrop.AddDropHandler(page, (_, e) =>
        {
            e.Handled = true;
            var folders = e.DataTransfer.TryGetFiles()?.OfType<IStorageFolder>()
                .Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
            ConnectMaterials(folders ?? []);
        });
        _materialRead = new();
        LoadingMaterials = Load(_materialRead.Token);
        return page;

        async Task Load(CancellationToken token)
        {
            LibraryList<MaterialPreview> catalog;
            try { catalog = await Task.Run(() => MaterialFolder.Read(folder, token), token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            if (token.IsCancellationRequested || _screen != Screen.Materials || MaterialSearch != search) return;
            if (catalog.Items.Count == 0)
            {
                body.Child = CollectionPrompt("표시할 소재가 없습니다", catalog.Problems.FirstOrDefault() ??
                    "하위 폴더의 PNG, JPG, WebP 이미지와 WAV 소리를 표시합니다.", Across(0));
                return;
            }
            if (catalog.Problems.Count > 0)
                head.Children.Add(Trim(Look.Label(catalog.Problems[0], Look.Detail, Look.TodoText),
                    string.Join("\n", catalog.Problems.Take(10))));

            var buttons = new Dictionary<string, Button>();
            var tabs = Across(4);
            var pages = Across(6);
            head.Children.Add(new Border { Child = ActionBar(tabs, pages), BorderBrush = Look.Line,
                BorderThickness = new Thickness(0, 0, 0, 1) });
            foreach (string category in folder == null ? BasicMaterial.Categories : MaterialFolder.PersonalCategories)
            {
                var count = catalog.Items.Count(x => x.Category == category);
                if (count == 0) continue;
                var tab = Look.Paint(new Button { Content = $"{category}  {count}", FontSize = Look.BodySize,
                    Padding = new Thickness(10, 9) }, ButtonKind.Text);
                AutomationProperties.SetName(tab, category);
                tab.BorderThickness = new Thickness(0, 0, 0, 2);
                tab.CornerRadius = default;
                tab.Click += (_, _) =>
                {
                    if (category == _materialCategory) return;
                    _materialCategory = category;
                    _materialKey = null;
                    _materialPage = 0;
                    _materialQuery = "";
                    search.Text = "";
                    Fill();
                };
                tabs.Children.Add(tab);
                buttons.Add(category, tab);
            }
            if (_materialCategory == null || !buttons.ContainsKey(_materialCategory))
                _materialCategory = buttons.Keys.First();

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
                string query = _materialQuery.Trim();
                var matches = catalog.Items.Where(x => x.Category == _materialCategory &&
                    (query.Length == 0 || $"{x.Name} {x.Tags} {x.Set} {Path.GetFileName(x.Path)}"
                        .Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
                const int size = 24;
                int last = Math.Max(0, (matches.Length - 1) / size);
                _materialPage = Math.Min(_materialPage, last);
                pages.Children.Clear();
                if (last > 0)
                {
                    void Step(string name, int delta, bool enabled)
                    {
                        var button = Look.Paint(new Button { Content = name, IsEnabled = enabled, FontSize = Look.Detail }, ButtonKind.Text);
                        button.Click += (_, _) => { _materialPage += delta; Fill(); };
                        pages.Children.Add(button);
                    }
                    Step("이전", -1, _materialPage > 0);
                    pages.Children.Add(Look.Label($"{_materialPage + 1} / {last + 1}", Look.Detail, Look.Soft));
                    Step("다음", 1, _materialPage < last);
                }
                var slice = matches.Skip(size * _materialPage).Take(size).ToArray();
                body.Child = matches.Length == 0 ? SearchPrompt(search)
                    : slice[0].Duration != null ? MaterialAudioRows(slice) : MaterialPictures(slice, matches);
            }
            search.TextChanged += (_, _) =>
            {
                if (_screen != Screen.Materials || search != MaterialSearch || _materialQuery == search.Text) return;
                _materialQuery = search.Text ?? "";
                _materialPage = 0;
                Fill();
            };
            _materialQuery = search.Text ?? "";
            Fill();
        }
    }

    private static Bitmap? LoadMaterialImage(string path, int width)
    {
        try
        {
            // 탐색기에서 원본을 옮기거나 이름을 바꾸는 동안에도 미리보기가 파일을 잠그지 않는다.
            using var input = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (input.Length is 0 or > 67108864) return null;
            using var codec = SkiaSharp.SKCodec.Create(input);
            if (codec == null || codec.Info.Width < 1 || codec.Info.Height < 1 ||
                (long)codec.Info.Width * codec.Info.Height > 32000000) return null;
            int target = Math.Clamp((int)(width * (double)codec.Info.Width / codec.Info.Height), 1, width);
            using var source = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return Bitmap.DecodeToWidth(source, Math.Min(target, codec.Info.Width));
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    private static readonly SemaphoreSlim MaterialDecoders = new(2);

    private Control MaterialImage(MaterialPreview item, bool small)
    {
        int width = small ? 240 : 1280;
        var image = new Image { Stretch = small && item.Category == "배경" ? Stretch.UniformToFill : Stretch.Uniform };
        var frame = new Border { Background = Look.Nav, ClipToBounds = true, CornerRadius = Look.Radius };
        int generation = 0;
        frame.Loaded += async (_, _) =>
        {
            int request = ++generation;
            Bitmap? bitmap;
            if (_materialFolder == null)
                bitmap = LoadMaterialImage(item.Path, width);
            else
            {
                // 개인 폴더에 큰 원화가 많아도 목록 전환과 검색을 막지 않는다.
                await MaterialDecoders.WaitAsync();
                try
                {
                    if (request != generation) return;
                    bitmap = await Task.Run(() => LoadMaterialImage(item.Path, width));
                }
                finally { MaterialDecoders.Release(); }
                if (request != generation) { bitmap?.Dispose(); return; }
            }
            image.Source = bitmap;
            frame.Child = image.Source != null ? image : Look.Label("미리보기 불가", Look.Caption, Look.Dim);
        };
        frame.Unloaded += (_, _) =>
        {
            generation++;
            var bitmap = image.Source as Bitmap;
            image.Source = null;
            bitmap?.Dispose();
        };
        return frame;
    }

    private Control MaterialPictures(MaterialPreview[] matches, MaterialPreview[] all)
    {
        var rows = new StackPanel { Spacing = 6 };
        var browser = new ScrollViewer { Content = rows, Width = 224,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        DockPanel.SetDock(browser, Dock.Left);
        var right = new Border { Margin = new Thickness(12, 0, 0, 0) };
        var buttons = new Dictionary<MaterialPreview, Button>();
        foreach (var group in matches.GroupBy(x => x.Set))
        {
            if (group.Key is { } set)
            {
                var label = Trim(Look.Label(set, Look.BodySize, Look.Soft, FontWeight.SemiBold));
                rows.Children.Add(label);
            }
            foreach (var item in group)
            {
                var cover = MaterialImage(item, true);
                cover.Width = 80;
                cover.Height = cover.Width * 9 / 16;
                cover.Margin = new Thickness(0, 0, 9, 0);
                DockPanel.SetDock(cover, Dock.Left);
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 5,
                    Children = { Trim(Look.Label(item.Name, 14, Look.Text, FontWeight.SemiBold)),
                        Trim(Look.Label(item.Tags, Look.Detail, Look.Dim)) } };
                var select = Look.Paint(new Button { Content = new DockPanel { Children = { cover, text } },
                    Padding = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch }, ButtonKind.Text);
                select.BorderThickness = new Thickness(1);
                AutomationProperties.SetName(select, item.Name);
                select.Click += (_, _) => Select(item);
                buttons.Add(item, select);
                rows.Children.Add(select);
            }
        }

        void Select(MaterialPreview item)
        {
            _materialKey = item.Path;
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
            zoom.Click += (_, _) => ShowScreenshot(all.Select(x => new CatalogScreenshot(x.Name, x.Path)).ToList(),
                Array.IndexOf(all, item), shot => LoadMaterialImage(shot.Path, 1672));
            var caption = new StackPanel { Spacing = 5, Children =
            {
                Trim(Look.Label(item.Name, 18, Look.Text, FontWeight.Bold)),
                Trim(Look.Label($"{Path.GetFileName(item.Path)}   ·   {item.Size}", Look.Detail, Look.Dim))
            } };
            var footer = ActionBar(caption, LocationButton(item));
            footer.Margin = new Thickness(14, 12);
            DockPanel.SetDock(footer, Dock.Bottom);
            var preview = Look.Frame(new DockPanel { Children = { footer, zoom } }, Look.Panel);
            preview.VerticalAlignment = VerticalAlignment.Top;
            preview.MaxHeight = 760;
            preview.SizeChanged += (_, e) => zoom.MaxHeight = Math.Max(120, e.NewSize.Width * 9 / 16);
            right.Child = preview;
        }
        Select(matches.FirstOrDefault(x => x.Path == _materialKey) ?? matches[0]);
        return new DockPanel { Children = { browser, right } };
    }

    private Button LocationButton(MaterialPreview item)
    {
        var button = Look.Paint(new Button { Content = "파일 위치 열기", FontSize = Look.Detail }, ButtonKind.Outline);
        AutomationProperties.SetName(button, item.Name + " 파일 위치 열기");
        ToolTip.SetTip(button, item.Path);
        button.Click += (_, _) => ShowFileLocation(item.Path);
        return button;
    }

    private Control MaterialAudioRows(MaterialPreview[] matches)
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
            var actions = Across(14);
            var d = item.Duration!.Value;
            string length = d.TotalSeconds < 1 ? $"{d.TotalSeconds:0.00}초" : $"{(int)d.TotalMinutes}:{d.Seconds:00}";
            actions.Children.Add(Look.Label(length, Look.BodySize, Look.Soft));
            actions.Children.Add(LocationButton(item));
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

    private void ToggleMaterialAudio(MaterialPreview item, Button play)
    {
        bool stop = _playingMaterial == play;
        StopMaterialAudio();
        if (stop) return;
        if (!PlayMaterial(item.Path))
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
