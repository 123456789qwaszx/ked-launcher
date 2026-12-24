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
    private sealed record TemplateSelection(string Id, string? Fingerprint, TemplateTrial? Trial = null);
    private TemplateSelection? _catalogSelection;
    private string? _returnToRow;
    private bool _startingSample;

    private void SelectTemplate(string id, string? fingerprint = null)
    {
        _catalogSelection = new(id, fingerprint);
        Navigate(Screen.Templates);
    }

    private void BackFromTemplate()
    {
        if (_catalogSelection is not { } selection) { Navigate(Screen.Projects); return; }
        if (selection.Trial != null) { SelectTemplate(selection.Id, selection.Fingerprint); return; }
        _returnToRow = selection.Id;
        _catalogSelection = null;
        Navigate(Screen.Templates);
    }

    private Control BuildTemplates()
    {
        var entries = _session!.TemplateList(refresh: false);
        var catalog = CatalogTemplate.From(entries);
        var head = TemplateHead = new("templates");
        TemplateRows.Clear();
        var page = new StackPanel { Spacing = 20, MaxWidth = 1100, Margin = new Thickness(30, 26) };
        var selected = catalog.FirstOrDefault(t => t.Id == _catalogSelection?.Id);
        if (selected == null)
        {
            _catalogSelection = null;
            var tools = Across(8);
            if (entries.Count != 0) tools.Children.Add(head.AddButton("설치 관리", () => ManageTemplates(), ButtonKind.Text));
            tools.Children.Add(head.AddButton("템플릿 설치…", () => ManageTemplates(install: true)));
            page.Children.Add(ActionBar(head.AddLine("템플릿 선택", 20, Look.Text, FontWeight.SemiBold), tools));
            page.Children.Add(CatalogRows(catalog));
            if (entries.Any(e => e.Problem != null))
                page.Children.Add(head.AddButton("설치 확인이 필요한 템플릿이 있습니다 · 설치 관리", () => ManageTemplates(), ButtonKind.Link));
        }
        else
        {
            var selection = _catalogSelection!;
            var game = selected.Versions.FirstOrDefault(g => g.Fingerprint == selection.Fingerprint);
            if (game == null && selection.Fingerprint != null)
            {
                // 설치 상태가 바뀌면 사용자가 선택하지 않은 다른 버전으로 생성하지 않는다.
                _catalogSelection = null;
                SetStatus("선택한 버전을 찾지 못했습니다. 템플릿을 다시 선택하세요.");
                return BuildTemplates();
            }
            game ??= selected.Versions.FirstOrDefault();
            _catalogSelection = selection with { Fingerprint = game?.Fingerprint };
            var info = game == null ? selected.Info : CatalogTemplate.Describe(game);
            var title = selection.Trial == null ? info.Name : info.Name + " 체험";
            if (selection.Trial != null && game != null) title += "　" + game.Manifest.Version;
            var back = head.AddButton(selection.Trial == null ? "‹  목록으로" : "‹  상세 정보로", BackFromTemplate, ButtonKind.Link);
            page.Children.Add(ActionBar(head.AddLine(title, 20, Look.Text, FontWeight.SemiBold), back));
            if (selection.Trial is { } trial) TrialPage(page, selected, trial);
            else TemplateDetails(page, selected, info, game);
            TemplateActions(page, selected, game);
        }
        return new ScrollViewer { Content = page };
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
        Grid Columns(Control name, Control purpose, Control tags, Control? arrow = null)
        {
            var grid = new Grid { ColumnDefinitions = new("1.15*,3*,2*,16"), ColumnSpacing = 18 };
            grid.Children.Add(name);
            Grid.SetColumn(purpose, 1);
            grid.Children.Add(purpose);
            Grid.SetColumn(tags, 2);
            grid.Children.Add(tags);
            if (arrow != null) { Grid.SetColumn(arrow, 3); grid.Children.Add(arrow); }
            return grid;
        }
        TextBlock Column(string text) => Look.Label(text, Look.Caption, Look.Soft);
        stack.Children.Add(new Border { Padding = new Thickness(17, 10), Background = Look.Nav,
            Child = Columns(Column("이름"), Column("용도"), Column("태그")) });
        foreach (var item in catalog)
        {
            var view = new CardView(item.Id) { Primary = () => SelectTemplate(item.Id) };
            TemplateRows.Add(view);
            var row = Look.Paint(new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(16, 18), CornerRadius = default,
                Content = Columns(view.AddLine(item.Info.Name, 16, Look.Text, FontWeight.SemiBold),
                    view.AddLine(item.Info.Purpose, 14, Look.Text), CatalogTags(view, item.Info),
                    Look.Label("›", 20, Look.Soft))
            }, ButtonKind.Text);
            AutomationProperties.SetName(row, $"{item.Info.Name} · {item.Info.Purpose} · {string.Join(", ", item.Info.Tags)}");
            view.Track(item.Info.Name, row, view.Open);
            view.Root = new Border { BorderBrush = Look.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = row };
            stack.Children.Add(view.Root);
            if (_returnToRow == item.Id) Dispatcher.UIThread.Post(() => row.Focus(), DispatcherPriority.Loaded);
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
            context.Children.Add(head.AddLine("설치됨", Look.Detail, Look.OkText));
        }
        else context.Children.Add(head.AddLine(item.NeedsRepair ? "설치 확인 필요" : "미설치", Look.Detail, Look.Soft));
        if (game != null || item.NeedsRepair)
            context.Children.Add(head.AddButton("설치 관리", () => ManageTemplates(family: item.Id), ButtonKind.Link));
        page.Children.Add(ActionBar(CatalogTags(head, info), context));
        page.Children.Add(new Border { Height = 1, Background = Look.Line });
        void Detail(string label, string text)
        {
            var key = head.AddLine(label, 13, Look.Soft);
            key.Width = 116;
            key.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(key, Dock.Left);
            page.Children.Add(new DockPanel { Children = { key, head.AddLine(text, 14, Look.Text) } });
        }
        Detail("어울리는 작품", info.SuitableFor);
        Detail("진행 방식", info.Flow);
        Detail("비교할 점", info.Considerations);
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
        bool preview = _catalogSelection?.Trial != null;
        bool builtIn = item.Id is CatalogTemplate.Classic or CatalogTemplate.Cycle;
        page.Children.Add(new Border { Height = 1, Background = Look.Line });
        if (preview)
        {
            var other = item.Id == CatalogTemplate.Classic ? CatalogTemplate.Cycle : CatalogTemplate.Classic;
            Add(CatalogTemplate.Family(other) + " 체험 비교", () => StartTrial(other));
            var family = CatalogTemplate.Family(item.Id);
            Add("화면 편집 연습…", () => OpenExample(family), ButtonKind.Text);
        }
        if (game != null)
        {
            Add(builtIn ? "견본 실행" : "체험하기", () => PlayCatalogSample(game));
            Add("이 템플릿으로 만들기…", () => ManageTemplates(create: game),
                preview || !builtIn ? ButtonKind.Primary : ButtonKind.Outline);
        }
        else Add("템플릿 설치…", () => ManageTemplates(install: true, family: item.Id),
            preview ? ButtonKind.Primary : ButtonKind.Outline);
        if (builtIn && !preview) Add("체험하기", () => StartTrial(item.Id), ButtonKind.Primary);
        page.Children.Add(head.AddLine(game == null
            ? "설치 없이 진행 방식을 체험할 수 있습니다. 새 프로젝트에는 템플릿 ZIP이나 폴더가 필요합니다."
            : "체험과 견본 실행은 작업 중인 프로젝트와 최근 목록을 변경하지 않습니다.", Look.Detail, Look.Soft));
        page.Children.Add(commands);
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
            if (IsVisible && _screen == Screen.Templates && head == TemplateHead)
                SetStatus(play.Ok ? "견본 실행 중 · 최근 프로젝트는 유지됩니다." : play.Message);
        }
        finally { _startingSample = false; }
    }
}
