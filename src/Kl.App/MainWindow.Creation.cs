using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private ProjectCreation? _creation;

    private void PickNewProject() => PickNewProject(null);

    private void PickNewProject(InstalledTemplate? game, UserRelease? release = null)
    {
        if (_session == null || _creation != null || Templates != null || _switching || !CanChangeProject()) return;
        _creation = new ProjectCreation(this, _session, game, release);
        Navigate(Screen.NewProject);
    }

    // 창 크기나 도구 상태가 바뀌어도 작성 중인 이름, 위치, 선택은 같은 화면에 남겨 둔다.
    private sealed class ProjectCreation : Grid
    {
        private sealed record Edition(InstalledTemplate Game, UserRelease? Release)
        {
            public string Version => Release == null ? Game.Manifest.Version : $"v{Release.Number}";
        }

        private sealed record Choice(CatalogTemplate Item, string Name, Edition[] Editions, bool Custom = false)
        {
            public bool Ready => Editions.Length > 0;
            public bool Available => Ready || Item.Available;
        }

        private readonly MainWindow _owner;
        private readonly LauncherSession _session;
        private readonly Control _gallery;
        private readonly StackPanel _rows = new();
        private readonly Button _sort = Command("이름 ↑", ButtonKind.Text);
        private readonly StackPanel _feedback = new() { Spacing = 8 };
        private readonly StackPanel _form = new() { Spacing = 14 };
        private readonly TextBox _name = Look.PaintBox(new TextBox { Name = "WorkName", PlaceholderText = "프로젝트 이름 입력", MaxLength = 80 });
        private readonly TextBox _parent = Look.PaintBox(new TextBox { Name = "ParentFolder", PlaceholderText = "저장할 상위 폴더" });
        private readonly TextBlock _destination = Trim(Note("", size: Look.Caption));
        private readonly ComboBox _version = Look.PaintCombo(new ComboBox { Name = "ProjectVersion", MinWidth = 104 });
        private readonly DockPanel _versionRow;
        private readonly TextBlock _notice = Note("");
        private readonly Button _submit = Command("프로젝트 만들기", ButtonKind.Primary);
        private readonly Button _cancel = Command("추가 취소");
        private bool _descending;
        private TemplateRow? _selected;
        private CancellationTokenSource? _adding;
        public Screen Origin { get; }
        public bool Busy { get; private set; }

        public ProjectCreation(MainWindow owner, LauncherSession session, InstalledTemplate? game, UserRelease? release)
        {
            _owner = owner;
            _session = session;
            Origin = owner.Screen;
            _versionRow = ActionBar(Heading("버전"), _version);
            ColumnDefinitions = new("*,358");
            _gallery = BuildGallery();
            var settings = BuildSettings();
            SetColumn(settings, 1);
            Children.Add(_gallery);
            Children.Add(settings);
            SizeChanged += (_, e) => ColumnDefinitions[1].Width = new(e.NewSize.Width < 860 ? 280 : 358);
            PreviewPath();
            Reload(game, release);
            Loaded += (_, _) => { _name.Focus(); _name.SelectAll(); };
        }

        private static Button Command(string label, ButtonKind kind = ButtonKind.Outline) =>
            Look.Paint(new Button { Content = label, MinHeight = 34, Padding = new Thickness(12, 6),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center }, kind);

        private static TextBlock Note(string text, IBrush? brush = null, double size = Look.Detail)
        {
            var note = Look.Label(text, size, brush ?? Look.Dim);
            note.TextWrapping = TextWrapping.Wrap;
            return note;
        }

        private static TextBlock Heading(string text, double size = 14) =>
            Look.Label(text, size, Look.Text, FontWeight.SemiBold);

        private Control BuildGallery()
        {
            var back = Command("뒤로", ButtonKind.Text);
            back.Content = Look.Icon("M20 12H4 M11 5L4 12L11 19", Look.Soft, 21);
            back.Padding = new Thickness(6);
            AutomationProperties.SetName(back, "뒤로");
            ToolTip.SetTip(back, "뒤로 (Esc)");
            back.Click += (_, _) => _owner.Navigate(Origin);
            var title = Across(8);
            title.Children.Add(back);
            title.Children.Add(Heading("새 프로젝트", 22));
            var import = Command("템플릿 가져오기…");
            import.Click += (_, _) => _owner.ManageTemplates(install: true);
            var header = ActionBar(title, import);
            header.Margin = new Thickness(-5, 0, 0, 8);
            DockPanel.SetDock(header, Dock.Top);
            _sort.FontSize = Look.Caption;
            _sort.Padding = new Thickness(26, 0, 6, 0);
            _sort.Click += (_, _) =>
            {
                _descending = !_descending;
                _sort.Content = _descending ? "이름 ↓" : "이름 ↑";
                SortRows();
            };
            var columns = Columns(_sort, Note("용도", size: Look.Caption), Note("태그", size: Look.Caption), header: true);
            columns.Margin = new Thickness(3, 0, 0, 0);
            var more = Note("상세", size: Look.Caption);
            more.HorizontalAlignment = HorizontalAlignment.Center;
            var table = new StackPanel
            {
                Children = { Line(columns, more, Look.Nav), _rows }
            };
            var catalog = new StackPanel
            {
                Spacing = 12, Margin = new Thickness(0, 8, 0, 14),
                Children = { Heading("템플릿 선택", 16), Look.Frame(table, Look.Panel) }
            };
            return new DockPanel
            {
                Margin = new Thickness(20, 18, 20, 0),
                Children = { header, new ScrollViewer { Content = catalog } }
            };
        }

        private Control BuildSettings()
        {
            AutomationProperties.SetName(_name, "프로젝트 이름");
            AutomationProperties.SetName(_parent, "저장할 상위 폴더");
            AutomationProperties.SetName(_version, "템플릿 버전");
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            _parent.Text = documents;
            int number = 1;
            while (Path.Exists(Path.Join(documents, $"새 프로젝트 {number}"))) number++;
            _name.Text = $"새 프로젝트 {number}";
            _name.TextChanged += (_, _) => PreviewPath();
            _parent.TextChanged += (_, _) => PreviewPath();
            var browse = Command("찾아보기");
            browse.Content = Look.Icon(Look.FolderIcon, Look.Soft, 18);
            browse.Padding = new Thickness(9, 6);
            AutomationProperties.SetName(browse, "저장 위치 선택");
            ToolTip.SetTip(browse, "저장 위치 선택");
            browse.Click += async (_, _) => await Browse();
            _form.Children.Add(_versionRow);
            _form.Children.Add(new StackPanel { Spacing = 7, Children = { Heading("프로젝트 이름"), _name } });
            _form.Children.Add(new StackPanel { Spacing = 7, Children = { Heading("저장 위치"), ActionBar(_parent, browse), _destination } });
            _version.SelectionChanged += (_, _) =>
            {
                if (_version.SelectedIndex >= 0 && _version.SelectedIndex != _selected?.EditionIndex)
                    _selected?.SetEdition(_version.SelectedIndex);
            };
            _submit.IsDefault = true;
            _submit.Click += async (_, _) => await Submit();
            _cancel.Click += (_, _) => _adding?.Cancel();
            _cancel.IsVisible = false;
            _submit.HorizontalAlignment = HorizontalAlignment.Stretch;
            _submit.MinHeight = 39;
            _notice.Name = "CreationNotice";
            _notice.MaxLines = 4;
            _notice.TextTrimming = TextTrimming.CharacterEllipsis;
            var settings = new StackPanel
            {
                Spacing = 10, Margin = new Thickness(18, 22, 18, 18),
                Children = { _form, _submit, _notice, _cancel, _feedback }
            };
            _submit.Margin = new Thickness(0, 6, 0, 0);
            return new Border
            {
                BorderBrush = Look.Line, BorderThickness = new Thickness(1, 0, 0, 0), Background = Look.PanelHead,
                Child = new ScrollViewer { Content = settings }
            };
        }

        private async Task Browse()
        {
            try
            {
                var folders = await _owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                    { Title = "프로젝트를 저장할 상위 폴더" });
                if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path) _parent.Text = path;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
            { Report(e.Message, true); }
        }

        private void PreviewPath()
        {
            if (!Busy && _selected != null) Report("");
            string name = _name.Text?.Trim() ?? "", parent = _parent.Text?.Trim() ?? "";
            string? path = name.Length > 0 && parent.Length > 0 ? Path.Join(parent, name) : null;
            _destination.Text = path == null ? "이 위치에 프로젝트 이름으로 폴더를 만듭니다." : $"만들 폴더 · {ProjectRow.ShortPath(path, 30)}";
            ToolTip.SetTip(_destination, path);
            ToolTip.SetTip(_parent, parent);
        }

        private void Report(string text, bool error = false)
        {
            _notice.IsVisible = text.Length != 0;
            _feedback.IsVisible = !_notice.IsVisible;
            _notice.Text = text;
            _notice.Foreground = error ? Look.Blocked : Look.Soft;
            ToolTip.SetTip(_notice, text);
        }

        private List<Choice> Choices()
        {
            var catalog = _session.TemplateCatalog();
            var result = catalog.Select(t => new Choice(t, t.Info.Name, t.Versions.Select(g => new Edition(g, null)).ToArray())).ToList();
            foreach (var item in _session.UserTemplates())
            {
                var source = catalog.FirstOrDefault(t => t.Id == item.BaseId);
                var game = source?.Versions.FirstOrDefault(item.Uses);
                if (game == null) continue;
                var editions = _session.Releases(item).OrderByDescending(r => r.Number)
                    .Select(r => new Edition(game, r)).ToArray();
                if (editions.Length > 0) result.Add(new(source!, item.Name, editions, true));
            }
            return result;
        }

        public void Reload(InstalledTemplate? requested = null, UserRelease? release = null)
        {
            var choices = Choices();
            var previous = _selected?.Edition;
            var last = _selected?.Choice;
            bool Matches(Edition e) => requested != null && e.Game.Fingerprint == requested.Fingerprint &&
                e.Game.Manifest.TemplateId == requested.Manifest.TemplateId &&
                e.Game.Manifest.Version == requested.Manifest.Version && e.Release == release;
            var choice = requested != null ? choices.FirstOrDefault(c => c.Editions.Any(Matches))
                : choices.FirstOrDefault(c => c.Item.Id == last?.Item.Id && c.Name == last.Name && c.Custom == last.Custom);
            _selected = null;
            _rows.Children.Clear();
            foreach (var item in choices) _rows.Children.Add(new TemplateRow(this, item));
            SortRows();
            if (requested != null && choice == null)
            {
                _versionRow.IsVisible = false;
                _feedback.Children.Clear();
                Report("선택한 버전을 찾을 수 없습니다. 템플릿을 다시 선택하세요.", true);
                UpdateActions();
                return;
            }
            choice ??= choices.FirstOrDefault(c => c.Ready) ?? choices.FirstOrDefault(c => c.Available) ?? choices[0];
            var row = _rows.Children.Cast<TemplateRow>().First(r => r.Choice == choice);
            int index = Array.FindIndex(choice.Editions, e => requested != null ? Matches(e) :
                e.Game.Fingerprint == previous?.Game.Fingerprint && e.Release == previous.Release);
            if (index > 0) row.SetEdition(index);
            Select(row);
        }

        private void SortRows()
        {
            var rows = _rows.Children;
            var order = rows.Cast<TemplateRow>().OrderBy(r => r.Choice.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (_descending) order.Reverse();
            for (int i = 0; i < order.Count; i++)
                if (rows[i] != order[i]) rows.Move(rows.IndexOf(order[i]), i);
        }

        private void Select(TemplateRow row)
        {
            if (_selected == row) return;
            Report("");
            _selected?.Mark(false);
            _selected = row;
            row.Mark(true);
            var choice = row.Choice;
            var item = choice.Item;
            _versionRow.IsVisible = choice.Editions.Length > 1;
            _version.SelectedIndex = -1;
            _version.ItemsSource = choice.Editions.Select(e => e.Version).ToArray();
            if (choice.Ready) _version.SelectedIndex = row.EditionIndex;
            _feedback.Children.Clear();
            var hint = choice.Ready ? $"{choice.Name} 템플릿으로 만들고 바로 엽니다." :
                item.Available ? $"동봉된 {choice.Name}을 추가하고 바로 엽니다." :
                item.NeedsRepair ? "설치된 템플릿을 확인하세요." :
                "준비 중인 템플릿입니다. 다른 템플릿을 선택하거나 가져오세요.";
            var message = Note(hint, choice.Available ? Look.Dim : Look.TodoText, choice.Available ? Look.Caption : Look.Detail);
            message.TextAlignment = TextAlignment.Center;
            _feedback.Children.Add(message);
            if (item.NeedsRepair && !choice.Ready)
            {
                var repair = Command("설치 관리…");
                repair.Click += (_, _) => _owner.ManageTemplates(family: item.Id);
                _feedback.Children.Add(repair);
            }
            UpdateActions();
        }

        private static Grid Line(Control columns, Control details, IBrush background)
        {
            var line = new Grid { ColumnDefinitions = new("*,44"), Background = background };
            SetColumn(details, 1);
            line.Children.Add(columns);
            line.Children.Add(details);
            return line;
        }

        // 좁은 창에서는 태그를 이름 옆에 두고 용도를 그 아래에 표시한다.
        private static Grid Columns(Control name, TextBlock purpose, Control tags, bool header = false)
        {
            var grid = new Grid { RowDefinitions = new("Auto,Auto"), Children = { name, purpose, tags } };
            void ArrangeColumns(bool narrow)
            {
                grid.ColumnDefinitions = narrow ? new("*,148") : new("108,*,148");
                SetColumn(tags, narrow ? 1 : 2);
                SetColumn(purpose, narrow ? 0 : 1);
                SetRow(purpose, narrow ? 1 : 0);
                SetColumnSpan(purpose, narrow ? 2 : 1);
                purpose.IsVisible = !narrow || !header;
                purpose.FontSize = narrow || header ? Look.Caption : Look.Detail;
                purpose.Margin = narrow ? new Thickness(26, 4, 8, 0) : new Thickness(0, 0, 10, 0);
            }
            ArrangeColumns(false);
            grid.SizeChanged += (_, e) =>
            {
                bool narrow = e.NewSize.Width < 532;
                if (narrow != (grid.ColumnDefinitions.Count == 2)) ArrangeColumns(narrow);
            };
            return grid;
        }

        private sealed class TemplateRow : StackPanel
        {
            private readonly ProjectCreation _page;
            private readonly Grid _line;
            private readonly Button _pick;
            private readonly Button _toggle = Command("", ButtonKind.Text);
            private readonly Control _check = Look.Icon("M5 12L10 17L19 7", Look.AccentHover, 16, 2.5);
            private readonly Border _details = new() { Background = Look.Body, IsVisible = false };
            private readonly TextBlock _purpose = Note("", Look.Soft);
            private readonly WrapPanel _tags = new() { VerticalAlignment = VerticalAlignment.Center };
            public Choice Choice { get; }
            public int EditionIndex { get; private set; }
            public Edition? Edition => Choice.Editions.ElementAtOrDefault(EditionIndex);
            private TemplateInfo Info => Edition is { } edition ? CatalogTemplate.Describe(edition.Game) : Choice.Item.Info;

            public TemplateRow(ProjectCreation page, Choice choice)
            {
                _page = page;
                Choice = choice;
                var name = new Grid { ColumnDefinitions = new("26,*") };
                var label = Trim(Look.Label(choice.Name, 14, Look.LinkText, FontWeight.SemiBold));
                label.Margin = new Thickness(0, 0, 6, 0);
                Grid.SetColumn(label, 1);
                name.Children.Add(_check);
                name.Children.Add(label);
                _pick = Look.Paint(new Button
                {
                    Name = "TemplateCard", Content = Columns(name, _purpose, _tags),
                    HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
                    MinHeight = 44, Padding = new Thickness(0, 8)
                }, ButtonKind.Text);
                _pick.CornerRadius = default;
                _pick.BorderThickness = new Thickness(3, 0, 0, 0);
                AutomationProperties.SetName(_pick, choice.Name);
                _pick.Click += (_, _) => page.Select(this);
                _pick.KeyDown += (_, e) =>
                {
                    if (e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Up or Key.Down)) return;
                    var rows = page._rows.Children;
                    int index = rows.IndexOf(this) + (e.Key == Key.Down ? 1 : -1);
                    if (index >= 0 && index < rows.Count && rows[index] is TemplateRow target)
                    {
                        target._pick.Focus();
                        page.Select(target);
                    }
                    e.Handled = true;
                };
                _toggle.Name = "TemplateDetails";
                _toggle.CornerRadius = default;
                _toggle.HorizontalAlignment = HorizontalAlignment.Stretch;
                _toggle.VerticalAlignment = VerticalAlignment.Stretch;
                _toggle.Click += (_, _) => Expand(!_details.IsVisible);
                _line = Line(_pick, _toggle, Look.Panel);
                Children.Add(_line);
                Children.Add(_details);
                SetEdition(0);
                Mark(false);
                Expand(false);
            }

            public void Mark(bool selected)
            {
                _check.IsVisible = selected;
                _line.Background = selected ? Look.Selected : Look.Panel;
                _pick.BorderBrush = selected ? Look.Accent : Look.Transparent;
                AutomationProperties.SetItemStatus(_pick, selected ? "선택됨" : "");
            }

            public void SetEdition(int index)
            {
                EditionIndex = index;
                var info = Info;
                _purpose.Text = Choice.Custom ? $"{info.Name} 기반 · {info.Purpose}" : info.Purpose;
                _tags.Children.Clear();
                foreach (var tag in info.Tags)
                {
                    var badge = Look.Badge(tag);
                    badge.Margin = new Thickness(0, 2, 4, 2);
                    badge.Padding = new Thickness(5, 2);
                    _tags.Children.Add(badge);
                }
                var state = Choice.Custom ? "내 템플릿" : Choice.Ready ? "설치됨" : Choice.Available ? "동봉" :
                    Choice.Item.NeedsRepair ? "설치 확인" : "준비 중";
                AutomationProperties.SetHelpText(_pick, $"{state} · {_purpose.Text} · {string.Join(", ", info.Tags)}");
                ToolTip.SetTip(_pick, $"{Choice.Name} {Edition?.Version} · {state}");
                if (_details.IsVisible) Expand(true);
            }

            private void Expand(bool open)
            {
                string action = open ? "접기" : "펼치기";
                AutomationProperties.SetName(_toggle, $"{Choice.Name} 상세 설명 {action}");
                ToolTip.SetTip(_toggle, $"상세 설명 {action}");
                _toggle.Content = Look.Icon(open ? Look.DownIcon : "M9 6L15 12L9 18", open ? Look.LinkText : Look.Soft, 18);
                _details.IsVisible = open;
                _details.Child = null;
                if (!open) return;
                var info = Info;
                var content = new StackPanel { Spacing = 10, Margin = new Thickness(16, 12),
                    Children = { Note($"{info.SuitableFor} {info.Flow}", Look.Soft) } };
                _page._owner.AddScreenshots(content, Choice.Item.Id, info, Edition?.Game, new CardView("preview"), compact: true);
                _details.Child = content;
            }
        }

        private void UpdateActions()
        {
            _submit.IsEnabled = !Busy && _selected?.Choice is { Available: true } choice &&
                !_owner._templateAdds.ContainsKey(choice.Item.Id);
            _cancel.IsVisible = _adding != null;
            _owner._navigation.IsEnabled = _form.IsEnabled = _gallery.IsEnabled = !Busy;
        }

        private async Task Submit()
        {
            if (Busy || !_submit.IsEnabled || _selected == null || !_owner.CanChangeProject()) return;
            string parent = _parent.Text?.Trim() ?? "", name = _name.Text?.Trim() ?? "";
            if (name.Length == 0 || parent.Length == 0)
            {
                Report(name.Length == 0 ? "프로젝트 이름을 입력하세요." : "저장 위치를 선택하세요.", true);
                (name.Length == 0 ? _name : _parent).Focus();
                return;
            }
            if (_session.WorkspaceFolder != null || _session.Project()?.Project is { } current && _session.WorkspaceInUse(current.Folder))
            {
                Report("작업 공간과 게임, 편집기를 닫은 뒤 새 프로젝트를 만드세요.", true);
                return;
            }
            var choice = _selected.Choice;
            var edition = _selected.Edition;
            Busy = true;
            UpdateActions();
            ProjectRead read;
            try
            {
                var game = edition?.Game;
                if (game == null)
                {
                    if (await Task.Run(() => _session.CheckProjectDestination(parent, name)) is { } problem)
                    {
                        Report($"프로젝트를 만들 수 없습니다 · {problem}", true);
                        return;
                    }
                    using var cancel = _adding = new CancellationTokenSource();
                    UpdateActions();
                    Report($"{choice.Name} 템플릿을 추가하고 있습니다…");
                    var result = await Task.Run(() => _session.AddTemplateAsync(choice.Item.Id, cancel.Token));
                    _adding = null;
                    game = result.Package;
                    if (game != null) Reload(game);
                    if (game == null || cancel.IsCancellationRequested)
                    {
                        Report(result.Problem ?? "프로젝트 생성을 취소했습니다.", !cancel.IsCancellationRequested);
                        return;
                    }
                }
                Report("프로젝트를 만들고 있습니다…");
                read = await Task.Run(() => _session.CreateTemplateProject(game, parent, name, release: edition?.Release));
            }
            finally
            {
                _adding = null;
                Busy = false;
                UpdateActions();
            }
            if (read.Project == null)
            {
                Report($"프로젝트를 만들 수 없습니다 · {read.Problem}", true);
                _name.Focus();
                return;
            }
            _owner.OpenCreatedProject(read.Project.Folder);
        }
    }
}
