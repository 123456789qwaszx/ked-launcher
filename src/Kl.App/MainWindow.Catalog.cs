using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private sealed record TemplateSelection(string Id, string? Fingerprint);
    private TemplateSelection? _catalogSelection;
    private bool _myTemplates;
    private string? _returnToRow;
    private bool _startingSample;
    private string? _playedSample;
    private string? _confirmTemplateRemoval;
    private readonly Dictionary<string, CancellationTokenSource> _templateAdds = [];
    private readonly Dictionary<string, string> _templateErrors = [];

    private void SelectTemplate(string id, string? fingerprint = null)
    {
        _myTemplates = false;
        _catalogSelection = new(id, fingerprint);
        Navigate(Screen.Templates);
    }

    private void ShowTemplateList(bool mine)
    {
        _myTemplates = mine;
        _catalogSelection = null;
        Navigate(Screen.Templates);
    }

    private void BackFromTemplate()
    {
        if (_catalogSelection is not { } selection) { Navigate(Screen.Projects); return; }
        _returnToRow = selection.Id;
        _catalogSelection = null;
        Navigate(Screen.Templates);
    }

    private Control BuildTemplates()
    {
        var entries = _session!.TemplateList(refresh: false);
        var catalog = _myTemplates ? Array.Empty<CatalogTemplate>() : _session.TemplateCatalog();
        var head = TemplateHead = new("templates");
        TemplateRows.Clear();
        var page = new StackPanel { Spacing = 12, MaxWidth = 1100, Margin = new Thickness(30, 26) };
        if (!catalog.Any(t => t.Id == _catalogSelection?.Id)) _catalogSelection = null;
        var tabs = Across(4);
        void Tab(string label, bool mine)
        {
            var tab = head.AddButton(label, () => ShowTemplateList(mine), ButtonKind.Text, 15);
            tab.CornerRadius = default;
            tab.BorderThickness = new Thickness(0, 0, 0, 2);
            tab.BorderBrush = mine == _myTemplates ? Look.Accent : Look.Transparent;
            tab.Foreground = mine == _myTemplates ? Look.Text : Look.Dim;
            tab.FontWeight = mine == _myTemplates ? FontWeight.SemiBold : FontWeight.Normal;
            tabs.Children.Add(tab);
        }
        Tab("카탈로그", false);
        Tab("내 템플릿", true);
        page.Children.Add(ActionBar(tabs, _myTemplates
            ? head.AddButton("설치 관리…", () => ManageTemplates())
            : head.AddLine($"전체 {catalog.Count}개", Look.Detail, Look.Dim)));
        if (entries.Any(e => e.Problem != null))
            page.Children.Add(head.AddButton("설치 확인이 필요한 템플릿이 있습니다 · 설치 관리", () => ManageTemplates(), ButtonKind.Link));
        if (_myTemplates) AddUserTemplates(page, entries);
        else page.Children.Add(CatalogRows(catalog));
        return new ScrollViewer { Content = page };
    }

    private void AddTemplateDetails(StackPanel stack, CatalogTemplate selected, TemplateSelection selection)
    {
        var game = selected.Versions.FirstOrDefault(g => g.Fingerprint == selection.Fingerprint);
        if (game == null && selection.Fingerprint != null)
        {
            _catalogSelection = null;
            SetStatus("선택한 버전을 찾지 못했습니다. 템플릿을 다시 선택하세요.");
            return;
        }
        game ??= selected.Versions.FirstOrDefault();
        _catalogSelection = selection with { Fingerprint = game?.Fingerprint };
        var info = game == null ? selected.Info : CatalogTemplate.Describe(game);
        var detail = new StackPanel { Spacing = 9, Margin = new Thickness(18, 10) };
        TemplateDetails(detail, selected, info, game);
        AddScreenshots(detail, selected.Id, info, game);
        TemplateActions(detail, selected, game);
        stack.Children.Add(new Border { Background = Look.Body, Child = detail });
    }

    private static WrapPanel CatalogTags(CardView view, TemplateInfo info)
    {
        var panel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (string text in info.Tags)
        {
            var tag = view.AddBadge(text);
            tag.Margin = new Thickness(0, 2, 6, 2);
            panel.Children.Add(tag);
        }
        return panel;
    }

    private Control CatalogRows(IReadOnlyList<CatalogTemplate> catalog)
    {
        var stack = new StackPanel();
        Grid Columns(Control name, Control purpose, Control tags, Control status, Control? arrow = null)
        {
            var grid = new Grid { ColumnDefinitions = new("1.15*,3*,2*,86,16"), ColumnSpacing = _narrow ? 10 : 18 };
            grid.Children.Add(name);
            Grid.SetColumn(purpose, 1);
            grid.Children.Add(purpose);
            Grid.SetColumn(tags, 2);
            grid.Children.Add(tags);
            Grid.SetColumn(status, 3);
            grid.Children.Add(status);
            if (arrow != null) { Grid.SetColumn(arrow, 4); grid.Children.Add(arrow); }
            return grid;
        }
        TextBlock Column(string text) => Look.Label(text, Look.Caption, Look.Soft);
        stack.Children.Add(new Border { Padding = new Thickness(17, 10), Background = Look.Nav,
            Child = Columns(Column("이름"), Column("용도"), Column("태그"), Column("상태")) });
        foreach (var item in catalog)
        {
            bool expanded = _catalogSelection?.Id == item.Id;
            var view = new CardView(item.Id) { Primary = () =>
            {
                if (_catalogSelection?.Id == item.Id) BackFromTemplate();
                else SelectTemplate(item.Id);
            } };
            TemplateRows.Add(view);
            var state = _templateAdds.ContainsKey(item.Id) ? "추가 중…" :
                item.NeedsRepair ? "설치 확인 필요" : item.Versions.Count > 0 ? "추가됨" :
                item.Available ? "추가 가능" : "준비 중";
            var status = view.AddLine(state, Look.Detail, item.NeedsRepair ? Look.TodoText :
                item.Versions.Count > 0 ? Look.OkText : Look.Dim);
            if (expanded) TemplateHead.Track(status);
            var row = Look.Paint(new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(16, 14), CornerRadius = default,
                Content = Columns(view.AddLine(item.Info.Name, 16, Look.Text, FontWeight.SemiBold),
                    view.AddLine(item.Info.Purpose, 14, Look.Text), CatalogTags(view, item.Info),
                    status,
                    Look.Label(expanded ? "⌄" : "›", 20, Look.Soft))
            }, ButtonKind.Text);
            AutomationProperties.SetName(row, $"{item.Info.Name} · {item.Info.Purpose} · {string.Join(", ", item.Info.Tags)} · {state} · {(expanded ? "접기" : "펼치기")}");
            view.Track(item.Info.Name, row, view.Open);
            view.Root = new Border { BorderBrush = Look.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = row };
            stack.Children.Add(view.Root);
            if (expanded) AddTemplateDetails(stack, item, _catalogSelection!);
            if (_returnToRow == item.Id || expanded)
                Dispatcher.UIThread.Post(() => row.Focus(), DispatcherPriority.Loaded);
        }
        _returnToRow = null;
        return Look.Frame(stack, Look.Panel);
    }

    private void TemplateDetails(StackPanel page, CatalogTemplate item, TemplateInfo info, InstalledTemplate? game)
    {
        var head = TemplateHead;
        var context = Across(10);
        if (game != null)
        {
            if (item.Versions.Count > 1)
            {
                var picker = head.VersionPicker = new ComboBox
                {
                    ItemsSource = item.Versions.Select(g => g.Manifest.Version).ToArray(),
                    SelectedItem = game.Manifest.Version, MinWidth = 115
                };
                AutomationProperties.SetName(picker, "새 프로젝트에 사용할 버전");
                picker.SelectionChanged += (_, _) =>
                {
                    if (picker.SelectedIndex >= 0 && head == TemplateHead && _screen == Screen.Templates)
                        SelectTemplate(item.Id, item.Versions[picker.SelectedIndex].Fingerprint);
                };
                context.Children.Add(picker);
            }
            else context.Children.Add(head.AddLine(game.Manifest.Version, 14, Look.Text));
        }
        if (item.NeedsRepair || item.Versions.Count > 1 || (game != null && !item.Available))
            context.Children.Add(head.AddButton("설치 관리", () => ManageTemplates(family: item.Id), ButtonKind.Link));
        if (game == null)
        {
            if (_templateAdds.TryGetValue(item.Id, out var pending))
                context.Children.Add(head.AddButton("추가 취소", () => pending.Cancel()));
            else if (item.Available)
                context.Children.Add(head.AddButton("추가", () => AddTemplate(item), ButtonKind.Primary));
        }
        else if (item.Available)
        {
            if (_confirmTemplateRemoval == game.Fingerprint)
            {
                context.Children.Add(head.AddButton("취소", () => { _confirmTemplateRemoval = null; Rebuild(); }));
                context.Children.Add(head.AddButton("제거 확인", () => RemoveFromCatalog(game), ButtonKind.Danger));
            }
            else context.Children.Add(head.AddButton("제거", () =>
            {
                _confirmTemplateRemoval = game.Fingerprint;
                Rebuild();
            }, ButtonKind.Text));
        }
        Control DetailLine(string label, string text)
        {
            var key = head.AddLine(label, 13, Look.Soft);
            key.Width = 116;
            key.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(key, Dock.Left);
            return new DockPanel { Children = { key, head.AddLine(text, 14, Look.Text) } };
        }
        void Detail(string label, string text) => page.Children.Add(DetailLine(label, text));
        page.Children.Add(ActionBar(DetailLine("설명", info.SuitableFor), context));
        if (game != null && _confirmTemplateRemoval == game.Fingerprint)
            page.Children.Add(head.AddLine("작품 파일은 유지됩니다. 이 버전을 쓰는 작품은 다시 추가할 때까지 실행할 수 없습니다.", 13, Look.TodoText));
        if (game == null && _templateErrors.TryGetValue(item.Id, out var problem))
            page.Children.Add(head.AddLine(problem, 13, Look.TodoText));
        Detail("진행 방식", info.Flow);
        if (game?.Manifest.Catalog != null) Detail("참고", info.Considerations);
        Detail("편집 항목", game?.Manifest.EditVersion == 0 ? "설치한 버전은 대화창 편집을 지원하지 않습니다." : info.Editing);
        if (game != null)
        {
            Detail("제작자", game.Manifest.Publisher + "　·　" + game.Manifest.TemplateId);
            Detail("견본", game.Manifest.Name);
        }
    }

    private void TemplateActions(StackPanel page, CatalogTemplate item, InstalledTemplate? game)
    {
        var head = TemplateHead;
        var commands = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        void Add(string label, Action action, ButtonKind kind = ButtonKind.Outline)
        {
            var b = head.AddButton(label, action, kind);
            b.Margin = new Thickness(8, 4, 0, 4);
            commands.Children.Add(b);
        }
        page.Children.Add(new Border { Height = 1, Background = Look.Line });
        if (game != null)
        {
            if (game.Manifest.EditVersion == 1) Add("복사본 만들기…", () => CreateCopy(game));
            if (game.HasSample) Add("견본 실행", () => PlayCatalogSample(game));
            Add("이 템플릿으로 만들기…", () => ManageTemplates(create: game), ButtonKind.Primary);
        }
        Control hint = item.Id is CatalogTemplate.Classic or CatalogTemplate.Cycle
            ? head.AddButton("화면 편집 연습…", () => OpenExample(CatalogTemplate.Family(item.Id)), ButtonKind.Link)
            : new Border();
        page.Children.Add(ActionBar(hint, commands));

    }

    private void RemoveFromCatalog(InstalledTemplate game)
    {
        _confirmTemplateRemoval = null;
        if (_session == null || !CanChangeProject()) return;
        var id = game.Manifest.TemplateId;
        var problem = _session.RemoveTemplate(id, game.Manifest.Version);
        if (problem == null) _catalogSelection = new(id, null);
        Rebuild();
        SetStatus(problem ?? $"{game.Label} 제거 완료");
    }

    private async void AddTemplate(CatalogTemplate item)
    {
        string id = item.Id;
        if (_session == null || _templateAdds.ContainsKey(id)) return;
        using var cancel = new CancellationTokenSource();
        _templateAdds.Add(id, cancel);
        _templateErrors.Remove(id);
        Rebuild();
        string name = item.Info.Name;
        SetStatus($"{name} 추가 중…");
        var result = await Task.Run(() => _session.AddTemplateAsync(id, cancel.Token));
        _templateAdds.Remove(id);
        if (result.Problem != null && !cancel.IsCancellationRequested) _templateErrors[id] = result.Problem;
        if (!IsVisible) return;
        if (_screen != Screen.Templates) return;
        if (_catalogSelection?.Id == id && result.Package is { } installed)
            _catalogSelection = new(id, installed.Fingerprint);
        Rebuild();
        if (_catalogSelection?.Id == id)
            SetStatus(result.Problem ?? $"{name} 추가 완료 · 이 템플릿으로 만들기를 선택하세요.");
    }

    private async void PlayCatalogSample(InstalledTemplate game)
    {
        if (_startingSample || _session == null) return;
        _startingSample = true;
        var head = TemplateHead;
        SetStatus("임시 사본으로 견본을 준비합니다…");
        try
        {
            var play = await Task.Run(() => _session.PlayTemplateSample(game));
            if (play.Ok) _playedSample = game.Fingerprint;
            if (IsVisible && _screen == Screen.Templates && head == TemplateHead)
                SetStatus(play.Ok ? "견본 실행 중 · 최근 프로젝트는 유지됩니다." : play.Message);
        }
        finally { _startingSample = false; }
    }
}
