using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly Dictionary<(string Folder, string Story), ExportDraft> _exportDrafts = [];
    internal DistributionDialog? Distribution { get; private set; }

#if K05_MODULES
    // 기존 내보내기 창에서 검사와 확인을 진행한다. 탭을 여는 것만으로 파일을 준비하거나 쓰지 않는다.
    private Control BuildDistribution()
    {
        var bench = _session!.Workbench();
        var card = new CardView("export");
        var page = new StackPanel { Spacing = 18 };
        page.Children.Add(card.AddLine("배포", Look.PageTitle, Look.Text, FontWeight.Bold));
        var content = new StackPanel { Spacing = 14, Margin = new Thickness(24) };
        page.Children.Add(Look.Frame(content, Look.Panel));
        if (bench?.Current == null)
        {
            content.Children.Add(card.AddLine(bench == null ? "내보낼 프로젝트를 먼저 여세요." : "게임에서 내보낼 이야기를 선택하세요.",
                Look.SectionTitle, Look.Text, FontWeight.SemiBold));
        }
        else
        {
            content.Children.Add(card.AddLine($"{bench.Project.Name}  ·  {bench.Current.Name}", Look.SectionTitle, Look.Text, FontWeight.SemiBold));
            content.Children.Add(card.AddLine("이야기 한 편과 Player를 Windows용 ZIP으로 묶습니다. 포함할 파일과 이용 조건을 먼저 확인하세요.",
                Look.BodySize, Look.Soft));
            var export = card.AddButton("작품 내보내기", () => OpenDistribution(bench), ButtonKind.Primary);
            export.HorizontalAlignment = HorizontalAlignment.Left;
            content.Children.Add(export);
        }
        var back = card.AddButton(bench == null ? "프로젝트 목록" : "게임으로", () => Navigate(Screen.Workbench), ButtonKind.Text);
        back.HorizontalAlignment = HorizontalAlignment.Left;
        content.Children.Add(back);
        return Page(page, top: 24);
    }
#endif

    private async void OpenDistribution(WorkbenchView bench, bool inspectProject = false)
    {
        if (_session == null || Distribution != null || bench.Current == null) return;
#if K05_MODULES
        if (PendingDialogue) { SetStatus("대사를 저장하거나 입력을 취소한 뒤 배포하세요."); return; }
#endif
        if (_session.Saving) { SetStatus("저장·합성이 끝난 뒤 다시 검사하세요."); return; }
        var key = (bench.Project.Folder, bench.Current.Name);
        var active = Distribution = new DistributionDialog(_session, bench,
            _exportDrafts.GetValueOrDefault(key));
        var dialog = Distribution.ShowDialog<string?>(this);
        if (inspectProject && bench.Current.Manuscript != null) active.InspectProject();
        else active.Inspect();
        var file = await dialog;
        Distribution = null;
        if (file != null)
        {
            _exportDrafts.Remove(key);
            if (IsVisible) SetStatus($"내보내기 완료 · {file}");
            return;
        }
        _exportDrafts[key] = active.Draft;
        if (!IsVisible || active.NextAction == null) return;
        if (_session.Workbench() is not { } current || current.Project.Folder != key.Folder ||
            current.Current?.Name != key.Name)
        { SetStatus("작품이나 이야기가 바뀌었습니다. 다시 검사하세요."); return; }
        HandleInspectionAction(current, active.NextAction);
    }
}

internal sealed record ExportDraft(string Title, bool AllAssets);

internal sealed partial class DistributionDialog : Window
{
    protected override Type StyleKeyOverride => typeof(Window);
    internal Task Operation { get; private set; } = Task.CompletedTask;
    internal CardView Actions { get; } = new("distribution");
    internal CheckBox Confirm { get; } = new() { Content = "포함 파일과 이용 조건을 확인했습니다." };
    private readonly CheckBox _all = new() { Content = "추가 에셋 포함 · 다른 이야기의 그림과 소리도 포함될 수 있습니다." };
    private readonly StackPanel _details = new() { Spacing = 4 };
    private readonly LauncherSession _session;
    private readonly ProjectView _project;
    private readonly string _story;
    private readonly TextBlock _status;
    private readonly TextBox _title;
    private readonly Button _save;
    private readonly Button _refresh;
    private DistributionReview? _review;
    private bool _busy;
    private readonly Button _cancel;
    private CancellationTokenSource? _export;
    internal ExportDraft Draft => new(_title.Text ?? "", _all.IsChecked == true);
    internal string? NextAction { get; private set; }
    private readonly WorkbenchView _bench;
    private readonly DockPanel _exportPage = new() { Margin = new Thickness(22) };
    private readonly Button _back;

    internal DistributionDialog(LauncherSession session, WorkbenchView bench, ExportDraft? draft = null)
    {
        _session = session;
        _bench = bench;
        _project = bench.Project;
        _story = bench.Current!.Name;
        Title = "검사 및 배포";
        Width = 780; Height = 706; MinWidth = 620; MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Look.Body;
        var page = _exportPage;
        Content = page;
        var top = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 12) };
        top.Children.Add(Actions.AddLine("Windows ZIP 배포", Look.SectionTitle, Look.Text, FontWeight.Bold));
        top.Children.Add(Actions.AddLine($"{_project.Name}  /  {_story}  ·  이 이야기 한 편과 Player를 포함합니다.", Look.Detail, Look.Soft));
        if (bench.Current.Manuscript == null)
            top.Children.Add(Actions.AddLine("원고가 없어 재생 데이터로 배포를 검사합니다.", Look.Detail, Look.Dim));
        top.Children.Add(Actions.AddLine("작품 이름 · ZIP과 실행 파일에 사용", Look.Detail, Look.Text));
        _title = Look.PaintBox(new TextBox { Text = draft?.Title ?? _project.Name, Name = "ExportTitle", MaxLength = 80 });
        top.Children.Add(_title);
        top.Children.Add(_all);
        _all.IsChecked = draft?.AllAssets == true;
        _all.IsCheckedChanged += (_, _) => Inspect();
        DockPanel.SetDock(top, Dock.Top);
        page.Children.Add(top);
        var bottom = new StackPanel { Spacing = 5, Margin = new Thickness(0, 12, 0, 0) };
        _status = Actions.AddLine("", Look.Detail, Look.TodoText);
        bottom.Children.Add(_status);
        bottom.Children.Add(Confirm);
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        _refresh = Actions.AddButton("다시 검사", Inspect);
        _save = Actions.AddButton("ZIP 저장 위치…", PickDestination, ButtonKind.Primary);
        _cancel = Actions.AddButton("압축 취소", () =>
        {
            _cancel!.IsEnabled = false;
            _status.Text = "취소 요청 중 · 임시 파일을 정리하고 있습니다…";
            _export?.Cancel();
        });
        _back = Actions.AddButton("프로젝트 검사", InspectProject, ButtonKind.Text);
        _back.IsVisible = bench.Current.Manuscript != null;
        buttons.Children.Add(_back);
        buttons.Children.Add(_cancel);
        buttons.Children.Add(_refresh);
        buttons.Children.Add(Actions.AddButton("닫기", () => { if (!_busy) Close(); }));
        buttons.Children.Add(_save);
        foreach (var button in buttons.Children) button.Margin = new Thickness(3);
        bottom.Children.Add(buttons);
        DockPanel.SetDock(bottom, Dock.Bottom);
        page.Children.Add(bottom);
        page.Children.Add(new ScrollViewer { Content = _details });
        Confirm.IsCheckedChanged += (_, _) => Update();
        _title.TextChanged += (_, _) => Update();
        Closing += (_, args) => { if (_busy) args.Cancel = true; };
        Update();
    }

    private void Update()
    {
        _cancel.IsVisible = _export != null;
        _cancel.IsEnabled = _export is { IsCancellationRequested: false };
        _back.IsEnabled = _refresh.IsEnabled = _all.IsEnabled = _title.IsEnabled = !_busy;
        Confirm.IsEnabled = !_busy && _review != null;
        _save.IsEnabled = Confirm.IsEnabled && Confirm.IsChecked == true && !string.IsNullOrWhiteSpace(_title.Text);
    }

    internal void Inspect()
    {
        if (_busy) return;
        Content = _exportPage;
        Operation = Check(_all.IsChecked == true);
    }

    private async Task Check(bool all)
    {
        _busy = true;
        _review = null;
        Confirm.IsChecked = false;
        _details.Children.Clear();
        _status.Text = "재생 파일, 분기와 Player 빌드를 확인하고 있습니다…";
        Update();
        try
        {
            var (review, problem, missing) = await Task.Run(() => _session.CheckDistribution(_project.Folder, _story, all));
            if (review == null)
            {
                _status.Text = "배포 차단 · 수정한 뒤 다시 검사하세요.";
                _details.Children.Add(new TextBlock { Text = problem, Foreground = Look.Blocked, TextWrapping = TextWrapping.Wrap });
                if (missing.Length > 0)
                {
                    _details.Children.Add(Actions.AddLine("아래 키를 복사해 리소스를 복구하세요. 검사 및 배포를 다시 열면 입력한 제목과 범위가 유지됩니다.",
                        Look.Detail, Look.Soft));
                    foreach (string item in missing)
                        _details.Children.Add(Look.PaintBox(new TextBox { Text = item, IsReadOnly = true }));
                    var fix = Look.Paint(new Button { Content = "리소스 열기" }, ButtonKind.Outline);
                    fix.Click += (_, _) => LeaveFor("리소스 열기");
                    _details.Children.Add(fix);
                }
                else if (_back.IsVisible)
                    _details.Children.Add(Look.Label("프로젝트 검사로 돌아가 원고와 재생 준비 상태를 확인할 수 있습니다.", Look.Detail, Look.Soft));
                return;
            }
            _status.Text = "표시된 이용 조건은 가져올 때의 기록입니다. 배포 권한은 직접 확인하세요.";
            _review = review;
            void Section(string text)
            {
                var heading = Look.Label(text, Look.BodySize, Look.Text, FontWeight.SemiBold);
                heading.Margin = new Thickness(0, 10, 0, 2);
                _details.Children.Add(heading);
            }
            // 긴 이용 조건도 잘리지 않도록 문단별로 표시한다.
            void Line(string value, IBrush color)
            {
                foreach (string paragraph in value.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    _details.Children.Add(new TextBlock
                    {
                        Text = paragraph,
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = Look.Detail,
                        Foreground = color
                    });
            }
            Line($"{review.Player}   ·   에피소드 {review.Episodes}개   ·   대사 ID {review.Lines}개   ·   압축 전 {review.Bytes / 1048576d:0.#} MiB", Look.LinkText);
            Section(review.Warnings.Length == 0 ? "배포 검사 통과" : $"확인 필요 · 경고 {review.Warnings.Length}건");
            if (review.Warnings.Length > 0) Line(string.Join("\n", review.Warnings), Look.TodoText);
            Section("크레디트와 이용 조건");
            Line(review.Credits, Look.Soft);
            Section($"포함 콘텐츠 {review.Content.Length}개");
            Line(string.Join("\n", review.Content), Look.Soft);
            Section($"Player 구성 파일 {review.Runtime.Length}개");
            Line(string.Join("\n", review.Runtime), Look.Soft);
        }
        finally { _busy = false; Update(); }
    }

    private async void PickDestination()
    {
        if (!_save.IsEnabled) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "ZIP 파일을 저장할 폴더" });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } parent) StartExport(parent);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            _status.Text = e.Message;
        }
    }

    internal void StartExport(string parent)
    {
        if (_save.IsEnabled && _review != null) Operation = Export(_review, parent, _title.Text!.Trim());
    }

    private async Task Export(DistributionReview review, string parent, string title)
    {
        if (_session.Saving) { _status.Text = "저장·합성 후 다시 검사하세요."; _review = null; Confirm.IsChecked = false; Update(); return; }
        using var operation = new CancellationTokenSource();
        _export = operation;
        _busy = true;
        Update();
        _status.Text = "점검한 파일을 다시 대조하고 Player와 함께 압축하고 있습니다…";
        try
        {
            var total = review.Content.Length + review.Runtime.Length + 1;
            var progress = new Progress<int>(done =>
            {
                if (_export == operation && !operation.IsCancellationRequested)
                    _status.Text = done < total ? $"압축 중 · {done}/{total}" : "원본 변경 여부를 확인하고 있습니다…";
            });
            var (file, problem) = await Task.Run(() => _session.ExportDistribution(review, parent, title, operation.Token, progress));
            if (file == null)
            {
                _review = null;
                Confirm.IsChecked = false;
                _status.Text = problem + " · 다시 검사 후 저장하세요.";
            }
            else
            {
                _busy = false;
                Close(file);
            }
        }
        finally { _export = null; _busy = false; Update(); }
    }
}
