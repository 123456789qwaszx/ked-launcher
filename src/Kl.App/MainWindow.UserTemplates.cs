using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private void CreateCopy(InstalledTemplate game) => TemplatePrompt(game, null);
    private readonly Dictionary<Guid, int> _chosenRelease = [];
    private Guid? _focusCopy;

    private async void TemplatePrompt(InstalledTemplate game, UserTemplate? item)
    {
        if (_session == null) return;
        var dialog = new Window
        {
            Title = item == null ? "복사본 만들기" : "새 버전 확정",
            Width = 460, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Body
        };
        var body = new StackPanel { Spacing = 14, Margin = new Thickness(22) };
        body.Children.Add(Look.Label(item?.Name ?? game.Label, 17, Look.Text, FontWeight.SemiBold));
        var name = Look.PaintBox(new TextBox { Name = "TemplateCopyName", PlaceholderText = "복사본 이름", MaxLength = 48 });
        if (item == null) body.Children.Add(name);
        body.Children.Add(Look.Label(item == null ? "원본은 유지하고 별도의 편집본을 만듭니다." :
            "저장한 편집본을 새 버전으로 확정합니다. 기존 프로젝트는 유지됩니다.", 13, Look.Soft));
        var error = Look.Label("", 13, Look.TodoText);
        error.TextWrapping = TextWrapping.Wrap;
        body.Children.Add(error);
        var cancel = Look.Paint(new Button { Content = "취소", IsCancel = true }, ButtonKind.Text);
        cancel.Click += (_, _) => dialog.Close();
        var submit = Look.Paint(new Button { Content = item == null ? "복사본 만들기" : "확정", IsDefault = true }, ButtonKind.Primary);
        UserTemplate? saved = null;
        UserRelease? published = null;
        submit.Click += (_, _) =>
        {
            try
            {
                if (item == null) saved = _session.CreateUserTemplate(game, name.Text ?? "");
                else
                {
                    published = _session.PublishTemplate(item);
                    saved = item;
                    _chosenRelease[item.Id] = published.Number;
                }
                dialog.Close(true);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or
                InvalidOperationException or UnauthorizedAccessException or System.Text.Json.JsonException)
            { error.Text = e.Message; }
        };
        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, submit } });
        dialog.Content = body;
        if (item == null) dialog.Opened += (_, _) => name.Focus();
        if (await dialog.ShowDialog<bool>(this) && saved != null)
        {
            _focusCopy = saved.Id;
            ShowTemplateList(true);
            SetStatus(published == null ? $"{saved.Name} 편집본을 만들었습니다." :
                $"{published.Label} 확정 완료 · 기존 프로젝트의 버전은 유지됩니다.");
        }
    }

    private static Border TemplateTableRow(string columns, bool header, params Control[] cells)
    {
        var grid = new Grid { ColumnDefinitions = new(columns), ColumnSpacing = 12 };
        for (int i = 0; i < cells.Length; i++)
        {
            Grid.SetColumn(cells[i], i);
            cells[i].VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(cells[i]);
        }
        return new Border
        {
            Background = header ? Look.Nav : Look.Panel,
            BorderBrush = Look.Line, BorderThickness = new Thickness(0, header ? 0 : 1, 0, 0),
            Padding = new Thickness(16, header ? 9 : 13), Child = grid
        };
    }

    private static Button TemplateAction(string label, Action action, string name, ButtonKind kind = ButtonKind.Outline)
    {
        var button = Look.Paint(new Button { Content = label, Padding = new Thickness(10, 5) }, kind);
        AutomationProperties.SetName(button, $"{name} · {label}");
        button.Click += (_, _) => action();
        return button;
    }

    private void AddUserTemplates(StackPanel page, IReadOnlyList<TemplateEntry> entries)
    {
        var items = _session!.UserTemplates();
        var originals = CatalogTemplate.From(entries).SelectMany(t => t.Versions).ToArray();
        TextBlock Heading(string text) => Look.Label(text, Look.Caption, Look.Soft);
        void Section(string name, int count)
        {
            var title = Across(10);
            title.Margin = new Thickness(0, 12, 0, 0);
            title.Children.Add(Look.Label(name, 16, Look.Text, FontWeight.SemiBold));
            title.Children.Add(Look.Label($"{count}개", Look.Detail, Look.Dim));
            page.Children.Add(title);
        }
        Section("추가한 원본", originals.Length);
        if (originals.Length == 0)
        {
            page.Children.Add(ActionBar(Look.Label("추가한 템플릿이 없습니다.", 14, Look.Soft),
                TemplateHead.AddButton("카탈로그 둘러보기", () => ShowTemplateList(false))));
        }
        else
        {
            const string columns = "1.3*,1*,2*,245";
            var table = new StackPanel();
            table.Children.Add(TemplateTableRow(columns, true, Heading("템플릿"), Heading("버전"), Heading("용도"), Heading("작업")));
            foreach (var game in originals)
            {
                var info = CatalogTemplate.Describe(game);
                var actions = Across(8);
                if (game.Manifest.EditVersion == 1)
                    actions.Children.Add(TemplateAction("복사본 만들기…", () => CreateCopy(game), game.Label));
                actions.Children.Add(TemplateAction("새 프로젝트…", () => ManageTemplates(create: game), game.Label));
                var purpose = Look.Label(info.Purpose, 13, Look.Soft);
                purpose.TextWrapping = TextWrapping.Wrap;
                table.Children.Add(TemplateTableRow(columns, false,
                    TemplateAction(info.Name, () => SelectTemplate(game.Manifest.TemplateId, game.Fingerprint), game.Label, ButtonKind.Link),
                    Look.Label(game.Manifest.Version, 14, Look.Text), purpose, actions));
            }
            page.Children.Add(Look.Frame(table, Look.Panel));
        }
        Section("내가 만든 템플릿", items.Count);
        if (items.Count == 0)
        {
            page.Children.Add(Look.Label("편집을 지원하는 원본에서 ‘복사본 만들기’를 누르면 여기에 편집본이 생깁니다.", 13, Look.Dim));
            return;
        }
        const string layout = "*,230,208";
        var copies = new StackPanel();
        copies.Children.Add(TemplateTableRow(layout, true, Heading("이름 / 원본"), Heading("편집본"), Heading("확정 버전")));
        foreach (var item in items)
        {
            var game = originals.FirstOrDefault(item.Uses);
            var releases = _session.Releases(item);
            var left = new StackPanel { Spacing = 4 };
            var title = Look.Label(item.Name, 15, Look.Text, FontWeight.SemiBold);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTip.SetTip(title, item.Name);
            left.Children.Add(title);
            left.Children.Add(Look.Label(game?.Label ?? $"{TemplateLabel.Family(item.BaseId)} {item.BaseVersion} · 원본 필요",
                13, game == null ? Look.TodoText : Look.Soft));
            var actions = Across(8);
            var versions = Across(8);
            bool focus = _focusCopy == item.Id;
            if (game != null)
            {
                var edit = TemplateAction("편집본 열기", async () => SetStatus(await _session.EditTemplateAsync(game.Label, item)), item.Name);
                actions.Children.Add(edit);
                actions.Children.Add(TemplateAction("새 버전 확정…", () => TemplatePrompt(game, item), item.Name));
                if (focus) edit.Loaded += (_, _) => { edit.Focus(); edit.BringIntoView(); };
            }
            else actions.Children.Add(TemplateAction("원본 찾기", () =>
            {
                var source = _session.TemplateCatalog().FirstOrDefault(t => t.Id == item.BaseId);
                if (source is { Available: true, Versions.Count: 0 }) SelectTemplate(item.BaseId);
                else ManageTemplates(install: true, family: item.BaseId);
            }, item.Name));
            if (releases.Count > 0)
            {
                var selected = releases.FirstOrDefault(r => r.Number == _chosenRelease.GetValueOrDefault(item.Id)) ?? releases[0];
                var picker = new ComboBox { ItemsSource = releases.Select(r => $"v{r.Number}").ToArray(),
                    SelectedItem = $"v{selected.Number}", MinWidth = 78 };
                AutomationProperties.SetName(picker, $"{item.Name} 확정 버전");
                picker.SelectionChanged += (_, _) =>
                {
                    if (picker.SelectedIndex < 0) return;
                    selected = releases[picker.SelectedIndex];
                    _chosenRelease[item.Id] = selected.Number;
                };
                versions.Children.Add(picker);
                if (game != null) versions.Children.Add(TemplateAction("새 프로젝트…",
                    () => ManageTemplates(create: game, release: selected), item.Name));
            }
            else versions.Children.Add(Look.Label("아직 확정한 버전 없음", 13, Look.Dim));
            copies.Children.Add(TemplateTableRow(layout, false, left, actions, versions));
        }
        _focusCopy = null;
        page.Children.Add(Look.Frame(copies, Look.Panel));
        page.Children.Add(Look.Label("기존 작품에 적용하려면 프로젝트 목록에서 작품을 선택하고 ‘템플릿 변경…’을 누르세요.", 13, Look.Dim));
    }
}
