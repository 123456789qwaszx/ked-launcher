using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private void CreateCopy(InstalledTemplate game) => TemplatePrompt(game, null);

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
        submit.Click += (_, _) =>
        {
            try
            {
                if (item == null) _session.CreateUserTemplate(game, name.Text ?? "");
                else _session.PublishTemplate(item);
                dialog.Close(true);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or
                InvalidOperationException or UnauthorizedAccessException or System.Text.Json.JsonException)
            { error.Text = e.Message; }
        };
        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, submit } });
        dialog.Content = body;
        if (await dialog.ShowDialog<bool>(this))
        {
            _catalogSelection = null;
            Rebuild();
        }
    }

    private void AddUserTemplates(StackPanel page, IReadOnlyList<TemplateEntry> entries)
    {
        var items = _session!.UserTemplates();
        if (items.Count == 0) return;
        page.Children.Add(Look.Label("내가 만든 템플릿", 17, Look.Text, FontWeight.SemiBold));
        foreach (var item in items)
        {
            var game = entries.Select(e => e.Package).FirstOrDefault(g => g != null && item.Uses(g));
            var releases = _session.Releases(item);
            var left = new StackPanel { Spacing = 4 };
            var title = Look.Label(item.Name, 15, Look.Text, FontWeight.SemiBold);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTip.SetTip(title, item.Name);
            left.Children.Add(title);
            left.Children.Add(Look.Label(game?.Label ?? $"{item.BaseId} {item.BaseVersion} · 원본 설치 필요", 13, Look.Soft));
            var actions = Across(8);
            if (game != null)
            {
                void AddAction(string label, Action click)
                {
                    var b = Look.Paint(new Button { Content = label }, ButtonKind.Outline);
                    b.Click += (_, _) => click();
                    actions.Children.Add(b);
                }
                AddAction("편집본 열기", async () => SetStatus(await _session.EditTemplateAsync(game.Label, item)));
                AddAction("새 버전 확정…", () => TemplatePrompt(game, item));
                if (releases.Count > 0)
                {
                    var picker = new ComboBox { ItemsSource = releases.Select(r => $"v{r.Number}").ToArray(), SelectedIndex = 0, MinWidth = 78 };
                    actions.Children.Add(picker);
                    AddAction("새 프로젝트…", () => ManageTemplates(create: game, release: releases[picker.SelectedIndex]));
                }
                else left.Children.Add(Look.Label("버전을 확정하면 프로젝트에 사용할 수 있습니다.", 13, Look.Soft));
            }
            left.MaxWidth = 340;
            var row = ActionBar(left, actions);
            row.Margin = new Thickness(14, 12);
            page.Children.Add(Look.Frame(row, Look.Panel));
        }
    }
}
