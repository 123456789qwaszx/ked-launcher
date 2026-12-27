using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal CastingDialog? Casting { get; private set; }

    internal Task LoadingCasting { get; private set; } = Task.CompletedTask;

    private void OpenCasting(WorkbenchView bench)
    {
        if (Casting != null || !LoadingCasting.IsCompleted || bench.Current?.Manuscript == null || _session == null) return;
        LoadingCasting = ReadCasting(_session, bench.Project, _screen);
    }

    private async Task ReadCasting(LauncherSession session, ProjectView project, Screen origin, string? focus = null)
    {
        const string loading = "원고와 보관함 에셋을 확인하고 있습니다…";
        SetStatus(loading);
        var (plan, problem) = await Task.Run(() => session.LoadCasting(project.Folder));
        if (!IsManagementTarget(project, origin) || OwnedWindows.Count > 0)
        {
            if (IsVisible && _status.Text == loading) SetStatus("");
            return;
        }
        if (plan == null)
        {
            SetStatus(problem!);
            return;
        }
        SetStatus("");
        ShowCasting(session, plan, focus);
    }

    private async void ShowCasting(LauncherSession session, CastingPlan plan, string? focus)
    {
        Casting = new CastingDialog(session, plan);
        if (focus != null && Casting.Picks.TryGetValue(focus, out var target))
            target.Loaded += (_, _) => { target.Focus(); target.BringIntoView(); };
        var result = await Casting.ShowDialog<CastingResult?>(this);
        Casting = null;
        if (result == null) return;
        Rebuild();
        SetStatus($"배정 저장 · 보관함에서 {result.Copied}개 복사" +
            (result.Scenes == 0 ? " · 기존 연출 유지" : $" · {result.Scenes}개 장면에 초안을 적용했습니다. 연출 또는 재생에서 확인하세요.") +
            (result.Warnings.Length == 0 ? "" : $" · 출처 확인 {result.Warnings.Length}건"));
    }
}

internal sealed class CastingDialog : Window
{
    private readonly LauncherSession _session;
    private readonly CastingPlan _plan;
    internal readonly TextBlock StateLabel = Look.Label("", Look.Detail, Look.LinkText);
    private readonly TextBlock _summary = Look.Label("", Look.Detail, Look.LinkText);
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Look.Dim };
    private readonly Dictionary<string, ComboBox> _picks = [];
    private readonly Button _apply;
    private readonly ScrollViewer _changeList = new() { MaxHeight = 48, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly TextBlock _changes = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Look.LinkText };
    private bool _busy;
    private readonly CheckBox? _review;

    internal CardView Actions { get; } = new("casting");
    internal IReadOnlyDictionary<string, ComboBox> Picks => _picks;
    internal Task Saving { get; private set; } = Task.CompletedTask;
    protected override Type StyleKeyOverride => typeof(Window);

    internal CastingDialog(LauncherSession session, CastingPlan plan)
    {
        _session = session;
        _plan = plan;
        Title = "캐릭터·배경 설정";
        Width = 790;
        Height = 720;
        MinWidth = 620;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Look.Body;
        Closing += (_, e) => e.Cancel = _busy;

        DockPanel page = new() { Margin = new Thickness(24, 20) };
        Content = page;
        StackPanel header = new() { Spacing = 8, Margin = new Thickness(0, 0, 0, 16) };
        header.Children.Add(Look.Label(Title, Look.PageTitle, Look.Text, FontWeight.Bold));
        var story = Look.Label(Path.GetFileName(plan.Project), Look.BodySize, Look.LinkText);
        story.TextTrimming = TextTrimming.CharacterEllipsis;
        ToolTip.SetTip(story, plan.Project);
        var state = new DockPanel();
        DockPanel.SetDock(StateLabel, Dock.Right);
        StateLabel.Margin = new Thickness(12, 0, 0, 0);
        state.Children.Add(StateLabel);
        state.Children.Add(story);
        header.Children.Add(state);
        header.Children.Add(Actions.AddLine("보관함 표시가 있는 에셋은 저장할 때 프로젝트로 복사됩니다. 원고는 그대로 유지됩니다.", Look.Detail, Look.Dim));
        DockPanel.SetDock(header, Dock.Top);
        page.Children.Add(header);

        StackPanel footer = new() { Spacing = 10, Margin = new Thickness(0, 14, 0, 0) };
        footer.Children.Add(_summary);
        _changeList.Content = _changes;
        footer.Children.Add(_changeList);
        _status.MaxHeight = 68;
        footer.Children.Add(_status);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(Actions.AddButton("취소", () => Close(), ButtonKind.Text));
        buttons.Children.Add(Actions.AddButton("배정만 저장", () => Saving = Save(false)));
        _apply = Actions.AddButton("연출 초안 적용", () => Saving = Save(true), ButtonKind.Primary);
        buttons.Children.Add(_apply);
        footer.Children.Add(buttons);
        DockPanel.SetDock(footer, Dock.Bottom);
        page.Children.Add(footer);

        StackPanel list = new() { Spacing = 14 };
        if (plan.Previous != null)
        {
            var previous = Actions.AddButton("이전 배정 불러오기", LoadPrevious, ButtonKind.Link);
            ToolTip.SetTip(previous, "저장 전 선택을 직전 배정으로 바꿉니다. 저장하거나 적용하기 전에는 파일을 바꾸지 않습니다.");
            list.Children.Add(previous);
        }
        var speakers = plan.Fields.Where(f => f.Kind == CastingKind.Portrait).ToList();
        if (speakers.Count > 0)
        {
            var fill = Actions.AddButton("캐릭터 키로 채우기", FillSpeakers, ButtonKind.Link);
            ToolTip.SetTip(fill, "빈 배역에서만 원고 키와 같은 인물의 첫 표정을 고릅니다. 버전이 여러 개면 직접 선택하세요.");
            var heading = new DockPanel();
            DockPanel.SetDock(fill, Dock.Right);
            heading.Children.Add(fill);
            heading.Children.Add(Look.Label("배역   ·   인물 / 의상 / 표정", Look.SectionTitle, Look.Text, FontWeight.SemiBold));
            list.Children.Add(heading);
            StackPanel rows = new();
            foreach (var role in speakers)
            {
                Grid row = new() { ColumnDefinitions = new("2*,3*") };
                row.Children.Add(Caption(role));
                Place(row, Picker(role), 1);
                rows.Children.Add(Row(row));
            }
            list.Children.Add(Look.Frame(rows, Look.Panel));
        }

        var scenes = plan.Fields.Where(f => f.Kind == CastingKind.Background).ToList();
        if (scenes.Count > 0)
        {
            list.Children.Add(Look.Label("장면", Look.SectionTitle, Look.Text, FontWeight.SemiBold));
            StackPanel rows = new();
            const string columns = "1.1*,1.5*,1.5*";
            Grid headings = new() { ColumnDefinitions = new(columns), Margin = Look.HeaderPadding };
            string[] labels = ["장면 / 챕터", "배경", "배경 음악"];
            for (int i = 0; i < labels.Length; i++) Place(headings, Look.Label(labels[i], Look.Detail, Look.Dim), i);
            rows.Children.Add(new Border { Background = Look.PanelHead, Child = headings });
            foreach (var scene in scenes)
            {
                Grid row = new() { ColumnDefinitions = new(columns) };
                var music = plan.Fields.Single(f => f.Key == "music/" + scene.Key["background/".Length..]);
                row.Children.Add(Caption(scene));
                Place(row, Picker(scene), 1);
                Place(row, Picker(music), 2);
                rows.Children.Add(Row(row));
            }
            list.Children.Add(Look.Frame(rows, Look.Panel));
        }

        if (plan.Warnings.Count != 0)
            list.Children.Add(Actions.AddLine(string.Join("\n", plan.Warnings), Look.Detail, Look.TodoText));
        if (plan.NeedsReview)
        {
            _review = new CheckBox { Content = "연결하지 못한 이전 배정을 제외하고 현재 선택으로 저장합니다.", Foreground = Look.Text };
            list.Children.Add(_review);
        }
        page.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = list });
        UpdateSummary();
    }

    private static Border Row(Grid content) => new()
    {
        Child = content, Padding = new Thickness(16, 9), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Look.Line,
    };

    private static void Place(Grid row, Control control, int column)
    {
        Grid.SetColumn(control, column);
        control.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(control);
    }

    private static Control Caption(CastingField field)
    {
        var title = Look.Label(field.Label, Look.BodySize, Look.Text, FontWeight.SemiBold);
        var detail = Look.Label(field.Detail, Look.Caption, Look.Dim);
        title.TextTrimming = detail.TextTrimming = TextTrimming.CharacterEllipsis;
        var caption = new StackPanel { Spacing = 2, Children = { title, detail } };
        ToolTip.SetTip(caption, $"{field.Label} · {field.Detail}");
        return caption;
    }

    private ComboBox Picker(CastingField field)
    {
        var choices = _plan.Options.Where(o => o.Kind == field.Kind).ToList();
        List<object> menu = [choices.Count == 0 ? "에셋 없음" : "배정 안 함", .. choices];
        int selected = 0;
        if (_plan.Saved.TryGetValue(field.Key, out var path))
        {
            selected = choices.FindIndex(o => o.Path == path && o.Package == null) + 1;
            if (selected == 0)
            {
                menu.Add($"누락 · {System.IO.Path.GetFileName(path)}");
                selected = menu.Count - 1;
                menu[0] = "배정 안 함";
            }
        }
        var box = Look.PaintCombo(new ComboBox
        {
            ItemsSource = menu, SelectedIndex = selected, IsEnabled = menu.Count > 1, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, FontSize = 13, MinHeight = 34,
        });
        AutomationProperties.SetName(box, field.Label + " " + field.Kind);
        _picks.Add(field.Key, box);
        box.SelectionChanged += (_, _) => UpdateSummary();
        return box;
    }

    private void LoadPrevious()
    {
        if (_plan.Previous is not { } previous) return;
        foreach (var (key, picker) in _picks)
        {
            if (previous.TryGetValue(key, out string? path))
                picker.SelectedItem = picker.Items.OfType<CastingOption>().First(o => o.Package == null && o.Path == path);
            else picker.SelectedIndex = 0;
        }
        UpdateSummary();
    }

    private void FillSpeakers()
    {
        foreach (var role in _plan.Fields.Where(f => f.Kind == CastingKind.Portrait && f.Detail != ""))
        {
            ComboBox picker = _picks[role.Key];
            if (picker.SelectedIndex != 0) continue;
            var options = picker.Items.OfType<CastingOption>().Where(o => o.Path.Split('/')[2] == role.Detail).ToList();
            if (options.Select(o => o.Package?.Id).Distinct().Count() == 1) picker.SelectedItem = options[0];
        }
    }

    private Dictionary<string, CastingOption> Selected() => _picks.Where(p => p.Value.SelectedItem is CastingOption)
        .ToDictionary(p => p.Key, p => (CastingOption)p.Value.SelectedItem!);

    private void UpdateSummary()
    {
        var selected = Selected();
        int changes = _plan.Fields.Count(f => _plan.Saved.GetValueOrDefault(f.Key) != selected.GetValueOrDefault(f.Key)?.Path);
        StateLabel.Text = changes > 0 ? $"저장 전 변경 {changes}개" : _plan.State switch
        {
            DraftState.Applied => "초안에 반영됨",
            DraftState.Pending => "배정 저장됨 · 초안에 미반영",
            DraftState.Changed => "초안 적용 후 파일 변경됨",
            DraftState.Unknown => "이전 배정표 · 반영 여부 확인 필요",
            _ => "첫 배정",
        };
        StateLabel.Foreground = changes > 0 || _plan.State is DraftState.Pending or DraftState.Changed or DraftState.Unknown
            ? Look.TodoText : Look.LinkText;
        int count = selected.Values.Select(o => o.Package?.Id).Where(id => id != null).Distinct().Count();
        _summary.Text = $"배정 {selected.Count} / {_plan.Fields.Count}   ·   보관함에서 가져올 패키지 {count}개";
        var replacements = new List<string>();
        foreach (var field in _plan.Fields)
        {
            _plan.Saved.TryGetValue(field.Key, out string? path);
            var next = selected.GetValueOrDefault(field.Key);
            if (path == next?.Path || next == null && _picks[field.Key].SelectedIndex != 0 || path == null && next?.Package == null) continue;
            string old = path == null ? "미배정" : CastingSourceLabel(path);
            string label = field.Kind == CastingKind.Music ? "음악" : field.Kind == CastingKind.Background ? "배경" : "배역";
            replacements.Add($"{field.Label} {label}   {old} → {(next == null ? "배정 해제" : _plan.Describe(next))}");
        }
        if (_plan.SourceProblem != null) replacements.Add(_plan.SourceProblem);
        _changeList.IsVisible = replacements.Count > 0;
        _changes.Text = string.Join("\n", replacements);
        bool missing = _picks.Values.Any(p => p.SelectedIndex > 0 && p.SelectedItem is not CastingOption);
        bool conflict = selected.Values.Where(o => o.Package != null).GroupBy(o => o.ImportTarget, StringComparer.OrdinalIgnoreCase)
            .Any(group => group.Select(o => o.Package!.Id).Distinct().Count() > 1);
        string? blocked = missing ? "누락된 에셋을 다시 선택하거나 ‘배정 안 함’으로 바꿔 주세요."
            : conflict ? "같은 에셋의 버전을 하나만 선택하세요." : _plan.DraftProblem;
        _status.Text = blocked ?? (selected.Values.Any(o => o.SeparateCopy) ? "같은 이름의 기존 에셋을 보존하고 새 파일명으로 복사합니다."
            : !_plan.HasDialogue ? "초안을 적용하려면 먼저 시나리오 편집에서 원고를 저장해 대사를 내보내세요."
            : !_plan.CanCompose ? "초안을 적용하려면 도구 관리에서 Story Tools를 설치하세요."
            : "초안은 말하는 인물 한 명을 중앙에 세웁니다. 직접 편집한 연출은 보호됩니다.");
        _status.Foreground = blocked == null ? Look.Dim : Look.TodoText;
        _apply.IsEnabled = blocked == null && _plan.HasDialogue && _plan.CanCompose && (selected.Count > 0 || _plan.HasDraft);

        string CastingSourceLabel(string path) => _plan.Options.FirstOrDefault(o => o.Path == path && o.Package == null) is { } old ? _plan.Describe(old) : $"누락 · {System.IO.Path.GetFileName(path)}";
    }

    private async Task Save(bool compose)
    {
        if (_busy) return;
        if (_picks.Values.Any(p => p.SelectedIndex > 0 && p.SelectedItem is not CastingOption))
        {
            _status.Text = "누락된 에셋을 다시 선택하거나 ‘배정 안 함’으로 바꿔 주세요.";
            _status.Foreground = Look.Blocked;
            return;
        }
        if (_review is { IsChecked: not true })
        {
            _status.Text = "목록 아래에서 이전 배정을 확인한 뒤 체크해 주세요.";
            _status.Foreground = Look.Blocked;
            return;
        }
        var selected = Selected();
        _busy = true;
        IsEnabled = false;
        _status.Text = "배정과 에셋을 확인하고 있습니다…";
        _status.Foreground = Look.Dim;
        CastingResult result;
        try { result = await Task.Run(() => _session.SaveCasting(_plan, selected, compose, _review != null)); }
        finally
        {
            _busy = false;
            IsEnabled = true;
        }
        if (result.Problem == null) Close(result);
        else
        {
            _status.Foreground = Look.Blocked;
            _status.Text = result.Problem;
            ToolTip.SetTip(_status, result.Problem);
        }
    }
}
