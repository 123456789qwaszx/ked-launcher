using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

// 파일 선택과 끌어 놓기가 같은 확인 화면을 사용한다.
internal sealed class ContentRegistration : Window
{
    private readonly LauncherSession _session;
    private readonly ProjectView? _target;
    private readonly ContentUnit? _suggestion;
    private readonly StackPanel _page = new() { Spacing = 10 };
    private readonly StackPanel _rows = new() { Spacing = 6 };
    private readonly StackPanel _fields = new() { Spacing = 8 };
    private readonly TextBlock _destination = Caption("");
    private readonly TextBlock _feedback = Caption("");
    private readonly CardView _controls = new("registration");
    private readonly Button _submit, _cancel, _refresh;
    private readonly RadioButton _project = new() { Content = "현재 작품" };
    private readonly List<Entry> _items = [];
    private bool _saving, _picking;
    private readonly TextBlock _count = Caption("");
    private StackPanel? _bulk;
    private Func<ContentUnit, (string? Problem, bool Exists)>? _conflict;
    private HashSet<string> _stored = new(StringComparer.OrdinalIgnoreCase);
    private int _revision;
    private bool Direct => _target != null && _project.IsChecked == true;
    internal bool Incomplete => _items.Count > 0;
    internal bool Copied { get; private set; }
    internal Action<Task>? Started { get; init; }
    internal string? Notice { get; private set; }
    internal string? Error => _feedback.Text;
    internal Task ReviewTask { get; private set; } = Task.CompletedTask;

    private sealed class Entry(string path, string[] kinds)
    {
        public string Path { get; } = path;
        public ComboBox Kind { get; } = Look.PaintCombo(new ComboBox { ItemsSource = kinds, SelectedIndex = 0,
            MinHeight = 36, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = kinds.Length > 1 });
        public TextBox Name { get; } = Look.PaintBox(new TextBox { Text = ContentImport.SuggestName(path), MaxLength = 80,
            Height = 36, VerticalContentAlignment = VerticalAlignment.Center });
        public TextBlock Status { get; } = Caption("");
        public ContentImport? Reviewed;
        public string? Error;
        public bool Duplicate;
        public bool Exists;
        public ContentImport Input => (Reviewed ?? new(Path, "", "")) with
            { Kind = Kind.SelectedItem as string ?? "", Name = Name.Text ?? "" };
    }

    internal ContentRegistration(LauncherSession session, bool toProject = false, ContentUnit? suggestion = null)
    {
        _session = session;
        _target = session.Project()?.Project;
        _suggestion = suggestion;
        Title = "파일 가져오기";
        Width = 760; Height = 710; MinHeight = 340; MinWidth = 500;
        Background = Look.Body;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var top = new StackPanel { Spacing = 8 };
        var pick = _controls.AddButton("파일 선택…", Pick);
        DockPanel.SetDock(pick, Dock.Right);
        top.Children.Add(new DockPanel { Children = { pick, _controls.AddLine(Title, 21, Look.Text, FontWeight.Bold) } });
        top.Children.Add(Caption("PNG와 WAV를 여러 개 선택하거나 여기로 끌어 놓으세요. 원고는 한 개씩 선택하세요."));
        _project.IsChecked = toProject && _target != null;
        var library = new RadioButton { Content = "보관함", IsChecked = !Direct };
        var options = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Children = { library } };
        if (_target != null) options.Children.Add(_project);
        top.Children.Add(options);
        top.Children.Add(_destination);
        top.Children.Add(_fields);
        _page.Children.Add(top);
        _page.Children.Add(_rows);
        EnableDrop(this, SelectFiles);
        _submit = _controls.AddButton("보관함에 담기", Submit, ButtonKind.Primary);
        _cancel = _controls.AddButton("취소", Close);
        _refresh = _controls.AddButton("다시 확인", Review);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { _refresh, _cancel, _submit } };
        _feedback.MaxLines = 3;
        _feedback.Foreground = Look.TodoText;
        DockPanel.SetDock(buttons, Dock.Bottom);
        DockPanel.SetDock(_feedback, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(22, 16),
            Children = { buttons, _feedback, new ScrollViewer { Content = _page } } };
        Closing += (_, e) => e.Cancel = _saving;
        Closed += (_, _) => _revision++;
        _project.IsCheckedChanged += (_, _) => Update();
        Update();
    }

    private static TextBlock Caption(string text)
    {
        var label = Look.Label(text, Look.Detail, Look.Dim);
        label.TextWrapping = TextWrapping.Wrap;
        return label;
    }

    internal static void EnableDrop(Control target, Action<IReadOnlyList<string>> accept)
    {
        DragDrop.SetAllowDrop(target, true);
        DragDrop.AddDragOverHandler(target, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        DragDrop.AddDropHandler(target, (_, e) =>
        {
            e.Handled = true;
            var paths = e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>().Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
            accept(paths ?? []);
        });
    }

    internal async void Pick()
    {
        if (_saving || _picking) return;
        _picking = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "가져올 파일 선택", AllowMultiple = true,
                FileTypeFilter = [new FilePickerFileType("그림, 소리, Story Director 원고") { Patterns = ["*.png", "*.wav", "*.vnproject.json"] }],
            });
            if (files.Count > 0) SelectFiles(files.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            Feedback(e.Message);
        }
        finally { _picking = false; }
    }

    internal void SelectFile(string path) => SelectFiles([path]);

    internal void SelectFiles(IReadOnlyList<string> paths)
    {
        if (_saving || paths.Count == 0) return;
        _items.Clear();
        (_count.Parent as Grid)?.Children.Remove(_count);
        _bulk = null;
        _fields.Children.Clear();
        _rows.Children.Clear();
        Feedback("");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            string[] kinds = ContentImport.Kinds(path).Where(k => paths.Count == 1 || k is not ("원고" or "인물")).ToArray();
            var row = new Entry(path, kinds) { Duplicate = !seen.Add(path) };
            if (paths.Count == 1 && _suggestion != null && kinds.Contains(_suggestion.Kind))
            {
                row.Kind.SelectedItem = _suggestion.Kind;
                row.Name.Text = _suggestion.Name;
            }
            _items.Add(row);
            AutomationProperties.SetName(row.Kind, "종류");
            AutomationProperties.SetName(row.Name, "저장 이름");
            row.Name.IsEnabled = kinds.Length != 0 && !row.Duplicate;
            row.Kind.IsEnabled &= !row.Duplicate;
            void Edited()
            {
                if (row.Reviewed != null) row.Error = null;
                Update();
            }
            row.Name.TextChanged += (_, _) => Edited();
            row.Kind.SelectionChanged += (_, _) => Edited();
            var name = Look.Label(Path.GetFileName(path), Look.BodySize, Look.Text, FontWeight.SemiBold);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.VerticalAlignment = VerticalAlignment.Center;
            ToolTip.SetTip(name, path);
            var line = Columns(name, row.Kind, row.Name);
            var box = Look.Frame(new StackPanel { Spacing = 4, Children = { line, row.Status } }, Look.Panel);
            box.Padding = new Thickness(12, 7);
            _rows.Children.Add(box);
        }
        if (_items.Count(r => r.Kind.ItemCount > 1) > 1)
        {
            var all = Look.PaintCombo(new ComboBox { ItemsSource = new[] { "배경", "컷인", "팝업", "이모지" },
                SelectedIndex = 0, Width = 118 });
            AutomationProperties.SetName(all, "PNG 일괄 종류");
            var apply = _controls.AddButton("모든 PNG에 적용", () =>
            {
                foreach (var row in _items.Where(r => r.Kind.IsEnabled)) row.Kind.SelectedItem = all.SelectedItem;
            });
            _bulk = new StackPanel { Spacing = 6, Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { all, apply } },
                Caption("여러 PNG로 한 인물을 만들려면 작품을 열고 리소스 → 인물 → 새 인물…을 선택하세요.")
            } };
            _fields.Children.Add(_bulk);
        }
        _fields.Children.Add(Columns(_count, Caption("종류"), Caption("저장 이름")));
        Review();
    }

    private static Grid Columns(Control file, Control kind, Control name)
    {
        Grid.SetColumn(kind, 1);
        Grid.SetColumn(name, 2);
        return new Grid { ColumnDefinitions = new("*,110,*"), ColumnSpacing = 10, Children = { file, kind, name } };
    }

    private void Feedback(string message)
    {
        _feedback.Text = message;
        ToolTip.SetTip(_feedback, message);
    }

    private void Review()
    {
        if (_saving) return;
        Feedback("");
        int revision = ++_revision;
        var media = new List<(Entry Row, ContentImport Input)>();
        foreach (var row in _items)
        {
            row.Error = null;
            row.Reviewed = null;
            if (row.Duplicate || row.Kind.ItemCount == 0) continue;
            if (row.Input.Kind == "원고") row.Reviewed = row.Input;
            else media.Add((row, row.Input));
        }
        Update();
        ReviewTask = InspectAsync(media, revision);
    }

    private async Task InspectAsync(List<(Entry Row, ContentImport Input)> media, int revision)
    {
        if (media.Count == 0) return;
        var (reviews, conflict, stored) = await Task.Run(() =>
            (media.Select(m => LauncherSession.ReviewMedia(m.Input)).ToArray(),
             _target == null ? null : LauncherSession.ReviewDestinations(_target.Folder),
             _session.LibraryContents().Items.Select(i => i.Unit.Target).ToHashSet(StringComparer.OrdinalIgnoreCase)));
        if (_revision != revision) return;
        _conflict = conflict;
        _stored = stored;
        for (int i = 0; i < reviews.Length; i++)
            (media[i].Row.Reviewed, media[i].Row.Error) = reviews[i];
        Update();
    }

    private static string? Problem(Entry row)
    {
        if (row.Duplicate) return "같은 파일을 두 번 선택했습니다.";
        if (row.Kind.ItemCount == 0) return row.Path.EndsWith(".kedpack", StringComparison.OrdinalIgnoreCase)
            ? "패키지 열기에서 따로 여세요." : ContentImport.Kinds(row.Path).Contains("원고")
            ? "원고는 한 개씩 선택하세요." : "지원하지 않는 형식입니다. PNG 또는 WAV를 선택하세요.";
        return row.Error ?? row.Input.Problem();
    }

    private void Update()
    {
        if (_saving) return;
        _count.Text = $"원본 파일  ·  {_items.Count}개";
        if (_bulk != null) _bulk.IsVisible = _items.Count(r => r.Kind.IsEnabled) > 1;
        _destination.Text = Direct ? $"대상 작품  ·  {_target!.Name}  ·  {_target.Folder}\n새 파일만 추가합니다. 기존 자료와 연출, 보관함은 바뀌지 않습니다."
            : $"보관함  ·  {_session.LibraryFolder}\n작품에는 추가하지 않습니다. 같은 내용은 한 번만 보관합니다.";
        _submit.Content = Direct ? "이 작품에 복사" : "보관함에 담기";
        int ready = 0;
        bool checking = _items.Any(r => !r.Duplicate && r.Kind.ItemCount > 0 && r.Error == null && r.Reviewed == null);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _items)
        {
            row.Exists = false;
            string? problem = Problem(row);
            string hint = "";
            if (problem == null && row.Reviewed == null) hint = "확인 중…";
            else if (problem == null)
            {
                var unit = row.Input.Unit();
                hint = unit.IsStory ? "원고 제목과 목차에 연결된 본문을 가져옵니다." :
                    unit.Target + (unit.Kind == "인물" ? "/a/01.png · 표정 한 장" : "");
                if (Direct)
                {
                    (problem, row.Exists) = _conflict?.Invoke(unit) ?? LauncherSession.ContentConflict(_target!.Folder, unit);
                    if (!names.Add(unit.Target)) { row.Exists = true; problem = "목록에서 같은 저장 이름을 사용합니다."; }
                }
                else if (!unit.IsStory && (!names.Add(unit.Target) || _stored.Contains(unit.Target)))
                    hint += " · 같은 이름 있음 · 내용과 출처를 대조합니다.";
                if (problem == null) ready++;
                else if (hint != "") problem = $"{hint} · {problem}";
            }
            row.Status.Foreground = problem == null ? Look.Dim : Look.TodoText;
            row.Status.Text = problem == null ? hint : (row.Exists || row.Duplicate ? "건너뜀 · " : "") + problem;
        }
        _submit.IsEnabled = ready > 0 && !checking;
        if (checking) Feedback("파일과 출처를 확인하고 있습니다…");
        else if (_feedback.Text == "파일과 출처를 확인하고 있습니다…") Feedback("");
        _refresh.IsVisible = _items.Count > 0;
    }

    private void Submit()
    {
        if (_saving || _picking || !_submit.IsEnabled) return;
        var task = SaveAsync(Direct);
        Started?.Invoke(task);
    }

    private async Task SaveAsync(bool direct)
    {
        _saving = true;
        _page.IsEnabled = _refresh.IsEnabled = _submit.IsEnabled = _cancel.IsEnabled = false;
        int success = 0, skip = 0, failed = 0;
        var warnings = new List<string>();
        try
        {
            foreach (var row in _items.ToArray())
            {
                if (row.Duplicate || row.Exists) { skip++; continue; }
                if (Problem(row) != null || row.Reviewed == null) { failed++; continue; }
                var input = row.Input;
                Feedback($"{Path.GetFileName(row.Path)} 처리 중…");
                var result = await Task.Run(() => direct ? _session.CopyReviewedFile(input, _target!) : _session.ImportContent(input));
                if (result.Problem != null && result.Item == null)
                {
                    row.Error = (result.Skipped ? "건너뜀 · " : "") + result.Problem;
                    if (result.Skipped) skip++;
                    else failed++;
                    continue;
                }
                success++;
                if (result.Problem != null) warnings.Add(result.Problem);
                warnings.AddRange(result.Warnings);
                int index = _items.IndexOf(row);
                _items.RemoveAt(index);
                _rows.Children.RemoveAt(index);
            }
            Copied = direct;
            Notice = $"{(direct ? _target!.Name + "에 복사" : "보관함에 담기")} · 성공 {success} · 건너뜀 {skip} · 실패 {failed}";
            if (warnings.Count > 0) Notice += " · " + string.Join(" · ", warnings.Distinct());
            Feedback(Notice);
            _cancel.Content = "닫기";
        }
        finally
        {
            _saving = false;
            _page.IsEnabled = _refresh.IsEnabled = _cancel.IsEnabled = true;
            Update();
        }
        if (_items.Count == 0) Close();
    }
}
