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

// 파일 선택, 끌어 놓기, 보관한 항목 등록이 같은 확인 화면을 사용한다.
internal sealed class ContentRegistration : Window
{
    private readonly LauncherSession _session;
    private readonly bool _publish;
    private readonly StackPanel _page = new() { Spacing = 10, Margin = new Thickness(24, 20) };
    private readonly StackPanel _fileFields = new() { Spacing = 8, IsVisible = false };
    private readonly TextBlock _file = Look.Label("선택한 파일 없음", Look.BodySize, Look.Text, FontWeight.SemiBold);
    private readonly TextBlock _origin = Look.Label("PNG · WAV · .vnproject.json", Look.Caption, Look.Soft);
    private readonly TextBlock _hint = Look.Label("", Look.Caption, Look.Dim);
    private readonly TextBlock _feedback = Look.Label("", Look.Detail, Look.Blocked);
    private readonly CardView _controls = new("registration");
    private readonly Button _submit;
    private readonly TextBox _key = Field("저장 이름", 80);
    private readonly ComboBox _kind = Look.PaintCombo(new ComboBox { Width = 120, MinHeight = 36 });
    private readonly TextBox _title = Field("표시할 제목", 80);
    private readonly TextBox _author = Field("창작자", 60);
    private readonly TextBox _terms = Field("이용 조건과 표시 방법", 300);
    private LibraryItem? _existing;
    private string? _path;
    private bool _saving;

    internal Action<Task>? Started { get; init; }
    internal string? Notice { get; private set; }
    internal string? Error => _feedback.Text;

    internal ContentRegistration(LauncherSession session, bool publish, LibraryItem? existing)
    {
        _session = session;
        _publish = publish;
        _existing = existing;
        Title = publish ? "마켓 등록" : "보관함에 가져오기";
        Width = 528;
        Height = publish ? existing == null ? 590 : 466 : 360;
        MinHeight = 310;
        MinWidth = 440;
        Background = Look.Body;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _page.Children.Add(_controls.AddLine(Title, 20, Look.Text, FontWeight.Bold));
        _page.Children.Add(_controls.AddLine(publish
            ? "공유할 권한이 있는 콘텐츠만 등록하세요. 이 PC의 마켓과 보관함에 저장됩니다."
            : "이 PC의 보관함에 사본을 저장합니다. 원본 파일은 그대로 유지됩니다.", Look.Detail, Look.Dim));

        _file.TextTrimming = TextTrimming.CharacterEllipsis;
        _hint.TextWrapping = TextWrapping.Wrap;
        if (existing == null)
        {
            var pick = _controls.AddButton("파일 선택…", Pick);
            var sources = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            sources.Children.Add(pick);
            DockPanel.SetDock(sources, Dock.Right);
            var details = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,10,0) };
            details.Children.Add(_file);
            _origin.TextTrimming = TextTrimming.CharacterEllipsis;
            details.Children.Add(_origin);
            if (publish)
            {
                var listed = session.MarketContents().Items.Select(o => o.Item.Id).ToHashSet();
                var menu = new MenuFlyout();
                foreach (var part in session.StudioContents().Items.Where(p => p.Source == null && !listed.Contains(p.Item.Id)))
                {
                    var item = part.Item;
                    var label = $"{item.Unit.Kind} · {item.Unit.Name} · {item.Id[..8]}";
                    _controls.AddMenuItem(menu, label, () =>
                    {
                        _existing = item;
                        _path = null;
                        _fileFields.IsVisible = false;
                        _file.Text = _title.Text = item.Unit.Name;
                        _origin.Text = $"보관함 · {item.Unit.Kind} · {item.Id[..8]}";
                        ToolTip.SetTip(_file, item.Unit.Target);
                        Update();
                    });
                }
                if (menu.Items.Count > 0)
                    sources.Children.Add(Look.Paint(new Button { Content = "보관함에서 선택", Flyout = menu, MinHeight = Look.RowButton }, ButtonKind.Outline));
            }
            _file.Text = "파일을 여기에 끌어 놓으세요";
            var box = Look.Frame(new DockPanel { Children = { sources, details } }, Look.Panel);
            box.Padding = new Thickness(14);
            _page.Children.Add(box);
            AutomationProperties.SetName(_kind, "종류");
            _kind.SelectionChanged += (_, _) => Update();
            _key.TextChanged += (_, _) => Update();
            var type = new StackPanel { Spacing = 5, Margin = new Thickness(0, 0, 12, 0),
                Children = { Caption("종류"), _kind } };
            DockPanel.SetDock(type, Dock.Left);
            _fileFields.Children.Add(new DockPanel { Children = { type, Group("저장 이름", _key) } });
            _fileFields.Children.Add(_hint);
            _page.Children.Add(_fileFields);
            EnableDrop(_page, files =>
            {
                if (_saving) return;
                if (files.Count == 1) SelectFile(files[0]);
                else ShowError("파일을 한 개씩 선택하세요.");
            });
        }
        else
        {
            _file.Text = $"{existing.Unit.Kind}   ·   {existing.Unit.Name}";
            _page.Children.Add(_file);
            _title.Text = existing.Unit.Name;
        }
        if (publish)
        {
            _page.Children.Add(Group("표시할 제목", _title));
            _page.Children.Add(Group("창작자", _author));
            _page.Children.Add(Group("이용 조건과 표시 방법", _terms));
            foreach (var field in new[] { _title, _author, _terms }) field.TextChanged += (_, _) => Update();
        }
        _feedback.TextWrapping = TextWrapping.Wrap;
        _feedback.Margin = new Thickness(24, 0, 24, 4);
        _submit = _controls.AddButton(publish ? "이 PC에 등록" : "보관함에 담기", Submit, ButtonKind.Primary);
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8, Margin = new Thickness(24, 8, 24, 18),
            Children = { _controls.AddButton("취소", Close), _submit },
        };
        DockPanel.SetDock(buttons, Dock.Bottom);
        DockPanel.SetDock(_feedback, Dock.Bottom);
        _feedback.MaxHeight = 64;
        _feedback.TextTrimming = TextTrimming.CharacterEllipsis;
        Content = new DockPanel { Children = { buttons, _feedback, new ScrollViewer { Content = _page } } };
        Closing += (_, e) => e.Cancel = _saving;
        Update();
    }

    private static TextBox Field(string name, int limit)
    {
        var field = Look.PaintBox(new TextBox { Height = 36, MaxLength = limit, VerticalContentAlignment = VerticalAlignment.Center });
        AutomationProperties.SetName(field, name);
        return field;
    }

    private static TextBlock Caption(string text) => Look.Label(text, Look.Detail, Look.Soft);
    private static StackPanel Group(string label, TextBox field) => new() { Spacing = 5, Children = { Caption(label), field } };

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

    private async void Pick()
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "가져올 파일 선택", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("그림, 소리, Story Director 원고") { Patterns = ["*.png", "*.wav", "*.vnproject.json"] }],
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) SelectFile(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            ShowError(e.Message);
        }
    }

    internal void SelectFile(string path)
    {
        _existing = null;
        var kinds = ContentImport.Kinds(path);
        _path = kinds.Count == 0 ? null : path;
        _file.Text = Path.GetFileName(path);
        _origin.Text = "PNG · WAV · .vnproject.json";
        ToolTip.SetTip(_file, path);
        _fileFields.IsVisible = _path != null;
        _kind.ItemsSource = kinds;
        _kind.SelectedIndex = kinds.Count == 0 ? -1 : 0;
        _kind.IsEnabled = kinds.Count > 1;
        _key.Text = ContentImport.SuggestName(path);
        if (_publish) _title.Text = _path == null ? "" : kinds[0] == "원고"
            ? Path.GetFileName(path)[..^".vnproject.json".Length] : Path.GetFileNameWithoutExtension(path);
        Update();
    }

    private ContentImport? Source() => _path != null && _kind.SelectedItem is string kind
        ? new(_path, kind, _key.Text ?? "") : null;

    private void ShowError(string? error)
    {
        _feedback.Text = error;
        ToolTip.SetTip(_feedback, error);
        _feedback.IsVisible = !string.IsNullOrEmpty(error);
    }

    private void Update()
    {
        if (_saving) return;
        var file = Source();
        _hint.Text = file?.Kind switch
        {
            "인물" => "표정 한 장으로 저장합니다. 의상과 표정이 여러 개라면 프로젝트에서 담으세요.",
            "원고" => "목차와 연결된 본문을 함께 가져옵니다. 연출과 재생 데이터는 제외됩니다.",
            _ => "작품에 복사할 때 사용할 이름입니다. 원본 파일명은 바뀌지 않습니다.",
        };
        var error = file?.Problem();
        if (_existing == null && _path == null && _kind.ItemsSource != null)
            error = "PNG, WAV 또는 .vnproject.json 파일을 선택하세요.";
        ShowError(error);
        _submit.IsEnabled = (_existing != null || file != null) && error == null &&
            (!_publish || new[] { _title, _author, _terms }.All(f => !string.IsNullOrWhiteSpace(f.Text)));
    }

    private void Submit()
    {
        if (_saving || !_submit.IsEnabled) return;
        var task = SaveAsync();
        Started?.Invoke(task);
    }

    private async Task SaveAsync()
    {
        var source = Source();
        var info = _publish ? new Listing(_title.Text!.Trim(), _author.Text!.Trim(), _terms.Text!.Trim()) : null;
        _saving = true;
        _page.IsEnabled = _submit.IsEnabled = false;
        _submit.Content = "저장 중…";
        try
        {
            var result = await Task.Run(() => _existing == null
                ? _session.ImportContent(source!, info) : _session.ListLocally(_existing, info!));
            if (result.Problem != null)
            {
                if (result.Item != null) Notice = result.Problem;
                ShowError(result.Problem);
                return;
            }
            Notice = info == null ? $"{result.Item!.Unit.Name} · 보관함에 담았습니다." : $"{info.Title} · 이 PC의 마켓에 등록했습니다.";
        }
        finally
        {
            _saving = false;
            _page.IsEnabled = _submit.IsEnabled = true;
            _submit.Content = _publish ? "이 PC에 등록" : "보관함에 담기";
        }
        Close(true);
    }
}
