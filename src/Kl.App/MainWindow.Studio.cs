using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly HashSet<StudioPart> _chosen = [];
    private bool _assembling;
    private string _projectTitle = "";
    internal Task AssemblyTask { get; private set; } = Task.CompletedTask;
    internal CardView AssemblyHead { get; private set; } = new("studio");
    internal List<CardView> AssemblyRows { get; } = [];
    internal TextBox StudioName { get; private set; } = new();

    private static readonly SemaphoreSlim PreviewSlots = new(2);

    private Control WithCover(Control detail, LibraryItem item)
    {
        var cover = MaterialCover(item.Unit, item, null, _narrow ? 82 : 128, 66);
        cover.Margin = new Thickness(0, 0, 16, 0);
        DockPanel.SetDock(cover, Dock.Left);
        return new DockPanel { Children = { cover, detail } };
    }

    private Border MaterialCover(ContentUnit unit, LibraryItem? item, string? folder, double width, int height, bool full = false)
    {
        bool portrait = unit.Kind is "인물";
        bool picture = unit.Kind is "인물" or "배경" or "컷인" or "팝업" or "이모지";
        string icon = unit.Kind switch
        {
            "원고" => Look.SampleIcon,
            "소리" => Look.AudioIcon,
            "모션" => Look.RigIcon,
            _ => Look.AssetsIcon,
        };
        var initial = Look.Icon(icon, Look.Soft, 26);
        initial.HorizontalAlignment = HorizontalAlignment.Center;
        initial.VerticalAlignment = VerticalAlignment.Center;
        var cover = new Border
        {
            Background = Look.Nav,
            Width = width,
            Height = height,
            Child = initial,
            ClipToBounds = true,
            CornerRadius = new CornerRadius(5),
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
                    var raw = await Task.Run(() => item != null ? _session!.PreviewPicture(item, fromMarket: false)
                        : _session!.ProjectPicture(folder!, unit));
                    if (version != current) return;
                    if (raw == null) { ToolTip.SetTip(cover, "미리보기를 읽을 수 없습니다."); return; }
                    using var input = new MemoryStream(raw);
                    int widthPx = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(raw.AsSpan(16));
                    int heightPx = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(raw.AsSpan(20));
                    bitmap = heightPx > widthPx
                        ? Avalonia.Media.Imaging.Bitmap.DecodeToHeight(input, Math.Min(heightPx, 240))
                        : Avalonia.Media.Imaging.Bitmap.DecodeToWidth(input, Math.Min(widthPx, full ? 720 : 320));
                    cover.Child = new Image { Source = bitmap, Stretch = portrait || full ? Stretch.Uniform : Stretch.UniformToFill };
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    ToolTip.SetTip(cover, "미리보기를 읽을 수 없습니다.");
                }
                finally { PreviewSlots.Release(); }
            };
            cover.Unloaded += (_, _) => { version++; cover.Child = initial; bitmap?.Dispose(); bitmap = null; };
        }
        return cover;
    }

    private Control BuildStudio()
    {
        var head = AssemblyHead = new("studio");
        var library = _session!.StudioContents();
        bool changed = _chosen.RemoveWhere(p => !library.Items.Contains(p)) > 0;
        AssemblyRows.Clear();
        var page = new StackPanel { Spacing = 16 };
        var back = Across(6);
        back.Children.Add(head.AddButton("자료 가져오기", () => Navigate(Screen.Library), ButtonKind.Text));
        page.Children.Add(ActionBar(head.AddLine("새 작품 만들기", Look.PageTitle, Look.Text, FontWeight.Bold), back));
        page.Children.Add(head.AddLine("원고 한 편을 고르고 필요한 에셋을 추가하세요. 배역과 장면은 프로젝트 편집 화면에서 지정합니다.", Look.BodySize, Look.Dim));
        var title = StudioName = Look.PaintBox(new TextBox
        {
            Text = _projectTitle,
            PlaceholderText = "새 작품 이름",
            MaxLength = 80,
            Height = Look.CommandHeight,
            VerticalContentAlignment = VerticalAlignment.Center
        });
        var installed = _session.ProjectTemplates();
        var templates = installed.Where(t => !t.Manifest.Features.Contains("schedule")).ToArray();
        var picker = Look.PaintCombo(new ComboBox { ItemsSource = templates.Select(t => t.Label).ToArray(),
            SelectedIndex = Array.FindIndex(templates, t => t.Fingerprint == _studioTemplate?.Fingerprint),
            PlaceholderText = "설치된 템플릿 선택" });
        _studioTemplate = picker.SelectedIndex < 0 ? null : templates[picker.SelectedIndex];

        var create = head.AddButton("저장 위치 선택…", () => PickAndRun("새 작품 폴더를 만들 위치", StartStudio), ButtonKind.Primary);
        var summary = head.AddLine("", Look.Detail, Look.LinkText);
        var reset = head.AddButton("선택 해제", () => { _chosen.Clear(); Rebuild(); }, ButtonKind.Text);
        void Update()
        {
            int stories = _chosen.Count(p => p.Item.Unit.IsStory);
            string? issue = templates.Length == 0 ? "조합할 수 있는 템플릿이 없습니다." :
                _studioTemplate == null ? "설치된 템플릿을 선택하세요." : null;
            bool conflict = _chosen.DistinctBy(p => p.Item.Unit.Target, StringComparer.OrdinalIgnoreCase).Count() != _chosen.Count;
            summary.Text = _assembling ? "선택한 항목을 확인 중입니다…" : conflict ? "이름이 겹치는 항목은 한 버전만 선택하세요." :
                issue ?? $"원고 {stories} / 1    ·    에셋 {_chosen.Count - stories}개";
            create.IsEnabled = !_assembling && issue == null && stories == 1 && !conflict && !string.IsNullOrWhiteSpace(title.Text);
            reset.IsEnabled = !_assembling && _chosen.Count > 0;
        }
        title.TextChanged += (_, _) => { if (title == StudioName) { _projectTitle = title.Text ?? ""; Update(); } };
        title.IsEnabled = !_assembling;
        page.Children.Add(ActionBar(title, create));
        picker.SelectionChanged += (_, _) =>
        {
            _studioTemplate = picker.SelectedIndex < 0 ? null : templates[picker.SelectedIndex];
            Update();
        };
        picker.IsEnabled = templates.Length > 0 && !_assembling;
        page.Children.Add(picker);
        if (installed.Length > templates.Length)
            page.Children.Add(head.AddLine("일정이 필요한 템플릿은 새 프로젝트에서 시작하세요.", Look.Detail, Look.Soft));
        page.Children.Add(ActionBar(summary, reset));
        if (changed || library.Problems.Count > 0)
            page.Children.Add(head.AddLine(library.Problems.FirstOrDefault() ?? "변경된 패키지를 선택에서 제외했습니다.", Look.Detail, Look.TodoText));
        foreach (var (category, story) in new[]
        {
            ("01    시나리오", true),
            ("02    그림 · 소리 · 모션", false),
        })
        {
            var rows = library.Items.Where(p => p.Item.Unit.IsStory == story).ToArray();
            var group = new StackPanel { Spacing = 0 };
            var label = head.AddLine(category, Look.BodySize, Look.Soft, FontWeight.SemiBold);
            label.Margin = Look.HeaderPadding;
            group.Children.Add(new Border { Background = Look.PanelHead, Child = label });
            if (rows.Length == 0)
            {
                var empty = head.AddLine(story ? "보관함에서 원고 파일을 가져오세요." : "에셋은 작품을 만든 뒤에도 추가할 수 있습니다.", Look.Detail, Look.Dim);
                empty.Margin = Look.RowPadding;
                group.Children.Add(empty);
            }
            foreach (var part in rows)
            {
                var item = part.Item;
                var row = new CardView(item.Unit.Target);
                AssemblyRows.Add(row);
                var desc = new StackPanel { Spacing = 4 };
                desc.Children.Add(Trim(row.AddLine($"{item.Unit.Kind}    {(story ? _session!.StoryTitle(part) : part.Source?.Title ?? item.Unit.Name)}", Look.BodySize, Look.Text, FontWeight.SemiBold)));
                desc.Children.Add(Trim(row.AddLine($"{part.Source?.Creator ?? "직접 등록"}  ·  {item.Unit.Target}  ·  {item.Id[..8]}", Look.Caption, Look.Dim)));
                if (part.Source != null) desc.Children.Add(row.AddLine("원본 기록 · " + part.Source.Terms, Look.Caption, Look.Soft));
                bool chosen = _chosen.Contains(part);
                var toggle = row.AddButton(chosen ? "선택 취소" : "선택", () =>
                {
                    if (_assembling) return;
                    if (!_chosen.Remove(part))
                    {
                        if (story) _chosen.RemoveWhere(p => p.Item.Unit.IsStory);
                        _chosen.Add(part);
                    }
                    Rebuild();
                }, chosen ? ButtonKind.Outline : ButtonKind.Text);
                toggle.IsEnabled = !_assembling;
                toggle.MinWidth = 98;
                row.Root = new Border
                {
                    Padding = Look.RowPadding,
                    Background = chosen ? Look.Selected : Look.Panel,
                    BorderThickness = new Thickness(0, 1, 0, 0),
                    BorderBrush = Look.Line,
                    Child = ActionBar(WithCover(desc, item), toggle)
                };
                group.Children.Add(row.Root);
            }
            page.Children.Add(Look.Frame(group, Look.Panel));
        }
        Update();
        var scroll = Page(page, top: 24);
        scroll.Tag = Screen.Studio;
        if (_body.Child is ScrollViewer previous && Equals(previous.Tag, scroll.Tag))
        {
            var offset = previous.Offset;
            scroll.Loaded += (_, _) => scroll.Offset = offset;
        }
        return scroll;
    }

    private InstalledTemplate? _studioTemplate;
    internal void StartStudio(string parent)
    {
        if (!_assembling && _screen == Screen.Studio)
            AssemblyTask = AssembleProject(parent, StudioName.Text?.Trim() ?? "", [.. _chosen]);
    }

    private async Task AssembleProject(string parent, string name, StudioPart[] parts)
    {
        _assembling = true;
        Rebuild();
        ProjectRead result;
        var selected = _studioTemplate;
        try { result = await Task.Run(() => _session!.Assemble(parent, name, parts, selected)); }
        finally { _assembling = false; }
        if (result.Project is not { } project)
        {
            Rebuild();
            SetStatus(result.Problem ?? "작품을 만들지 못했습니다.");
            return;
        }
        _chosen.Clear();
        _projectTitle = "";
        var notice = result.SourceWarnings.Length > 0 ? $" 출처 확인 {result.SourceWarnings.Length}건이 있습니다." : "";
        if (_screen == Screen.Studio && CanChangeProject())
            ShowProject(_session!.OpenProject(project.Folder), "작품을 만들었습니다. 「검사 및 배포…」에서 원고와 배정 상태를 확인하세요." + notice);
        else
        {
            Rebuild();
            SetStatus($"작품을 만들었습니다 · {project.Folder}" + notice);
        }
    }
}
