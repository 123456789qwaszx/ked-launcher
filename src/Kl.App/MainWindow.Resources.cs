using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private enum ResourceTab { Project, Missing, Library }
    private ResourceTab _resourceTab;
    private string _resourceQuery = "", _resourceKind = AllKinds;
    private const string AllKinds = "모든 종류";
    private string? _resourceSelection;
    private bool _showUnassigned;
    private ProjectView? _resourceProject;
    internal Task LoadingResources { get; private set; } = Task.CompletedTask;
    internal CardView ResourceHead { get; private set; } = new("");
    internal CardView ResourceDetail { get; private set; } = new("");

    private sealed record ResourceEntry(string Id, string Name, string Kind, string Note, ContentUnit? Unit,
        ResourceUse[] Uses, StudioPart? Part = null, CastingField? Field = null);

    private void OpenResources(WorkbenchView current)
    {
        _resourceProject = current.Project;
        ChangeResourceTab(ResourceTab.Project);
        Navigate(Screen.ProjectResources);
    }

    private void ChangeResourceTab(ResourceTab tab)
    {
        _resourceTab = tab;
        _resourceSelection = null;
        _resourceKind = AllKinds;
        _resourceQuery = "";
        _showUnassigned = false;
    }

    private Control BuildResources()
    {
        var head = ResourceHead = new("resources");
        ResourceDetail = new("");
        var project = _session!.Project()?.Project;
        var back = head.AddButton("프로젝트 목록", () => Navigate(Screen.Projects), ButtonKind.Text);
        back.Content = Look.Icon("M20 12H4 M11 5L4 12L11 19", Look.Soft, 21);
        back.Padding = new Thickness(3);
        ToolTip.SetTip(back, "프로젝트 목록 (Esc)");
        AutomationProperties.SetName(back, "프로젝트 목록");
        if (project == null || project.Folder != _resourceProject?.Folder || project.Manifest != _resourceProject.Manifest)
            return new StackPanel { Margin = new Thickness(20), Spacing = 12,
                Children = { back, head.AddLine("프로젝트가 변경되었습니다. 목록에서 다시 선택하세요.", 14, Look.TodoText) } };

        var header = new StackPanel { Spacing = 12 };
        var left = Across(10);
        left.Children.Add(back);
        left.Children.Add(head.AddLine("프로젝트 리소스", 19, Look.Text, FontWeight.Bold));
        DockPanel.SetDock(left, Dock.Left);
        var name = Trim(head.AddLine(project.Name, Look.Detail, Look.Dim), project.Folder);
        name.Margin = new Thickness(12, 0, 0, 0);
        var actions = Across(6);
        actions.Children.Add(head.AddButton("새로 고침", Rebuild, ButtonKind.Text));
        if (project.Story?.Manuscript != null)
            actions.Children.Add(head.AddButton("캐릭터·배경 설정", () => StartAssignment(head, project)));
        var add = head.AddButton("파일 추가…", () =>
        {
            if (CurrentResources(head, project)) OpenRegistration();
        });
        add.IsEnabled = !_libraryBusy;
        actions.Children.Add(WithIcon(add, Look.AddIcon));
        header.Children.Add(ActionBar(new DockPanel { Children = { left, name } }, actions));
        DockPanel.SetDock(header, Dock.Top);
        var content = new Border { Margin = new Thickness(0, 12, 0, 0),
            Child = Look.Label("프로젝트와 보관함을 확인하고 있습니다…", Look.BodySize, Look.Dim) };
        var page = new DockPanel { Margin = new Thickness(12, 16), Children = { header, content } };
        ContentRegistration.EnableDrop(page, files =>
        {
            if (!CurrentResources(head, project) || _libraryBusy || files.Count == 0) return;
            if (files.Count == 1 && files[0].EndsWith(".kedpack", StringComparison.OrdinalIgnoreCase))
            {
                SelectSource();
                Navigate(Screen.Library);
                OpenPackage(files[0]);
            }
            else OpenFiles(files);
        });
        LoadingResources = Load();
        return page;

        async Task Load()
        {
            ResourceInventory data;
            try { data = await Task.Run(() => _session.ResourcesFor(project)); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                if (ResourceHead == head)
                    content.Child = head.AddLine("자료를 읽을 수 없습니다. " + e.Message, Look.Detail, Look.TodoText);
                return;
            }
            if (ResourceHead != head || _screen != Screen.ProjectResources || !IsVisible) return;
            if (_session.Project()?.Project is not { } current || current.Manifest != project.Manifest || current.Folder != project.Folder)
            {
                Rebuild();
                return;
            }
            content.Child = ResourceBrowser(head, project, data);
        }
    }

    private bool CurrentResources(CardView head, ProjectView project) =>
        ResourceHead == head && IsManagementTarget(project, Screen.ProjectResources) && !_session!.Saving;

    private void ShowFileLocation(string path) => ReportLocation(_session!.ShowFileLocation(path));

    private void ReportLocation(string? problem) =>
        SetStatus(problem == null ? "" : $"위치를 열 수 없습니다. {problem}");

    private void StartAssignment(CardView head, ProjectView project, CastingField? field = null)
    {
        if (!CurrentResources(head, project) || Casting != null || !LoadingCasting.IsCompleted) return;
        LoadingCasting = ReadCasting(_session!, project, Screen.ProjectResources, field?.Key);
    }

    private static string ResourceKind(string kind) => kind switch { "인물" => "캐릭터", "소리" => "오디오", _ => kind };

    private static ResourceEntry[] ResourceEntries(ResourceInventory data, ResourceTab tab)
    {
        if (tab == ResourceTab.Library)
            return data.Library.Select(p => new ResourceEntry(p.Item.Id, p.Source?.Title ?? p.Item.Unit.Name,
                ResourceKind(p.Item.Unit.Kind), p.Source?.Creator ?? "보관함", p.Item.Unit, [], p))
                .OrderBy(x => x.Kind).ThenBy(x => x.Name).ToArray();
        if (tab == ResourceTab.Missing)
        {
            var missing = data.Uses.Where(u => u.Missing).GroupBy(u => u.Path).Select(g =>
            {
                var unit = new ContentUnit(UnitPath(g.Key));
                return new ResourceEntry(g.Key, unit.Kind == "인물" ? g.Key["assets/portraits/".Length..] : unit.Name,
                    ResourceKind(unit.Kind), "파일 없음", null, g.ToArray(), Field: g.Select(u => u.Field).FirstOrDefault(f => f != null));
            });
            var optional = data.Unassigned.Select(f => new ResourceEntry(f.Key, f.Label,
                f.Kind switch { CastingKind.Portrait => "캐릭터", CastingKind.Background => "배경", _ => "배경 음악" },
                "미배정 · 선택 사항", null, [], Field: f));
            return [.. missing, .. optional];
        }
        static string UnitPath(string path) => path.Split('/') is ["assets", "portraits", var who, ..]
            ? $"assets/portraits/{who}" : path;
        var refs = data.Uses.Where(u => !u.Missing).ToLookup(u => UnitPath(u.Path));
        return data.Project.Select(u =>
        {
            var uses = refs[u.Target].ToArray();
            var note = string.Join(" · ", uses.Select(r => r.Role).Distinct().OrderBy(r => r == "템플릿"));
            return new ResourceEntry(u.Target, u.Name, ResourceKind(u.Kind), note, u, uses);
        }).OrderBy(x => x.Kind switch { "캐릭터" => 0, "배경" => 1, _ => 2 }).ThenBy(x => x.Kind).ThenBy(x => x.Name).ToArray();
    }

    private Control ResourceBrowser(CardView head, ProjectView project, ResourceInventory data)
    {
        var tabs = Across(4);
        var search = CollectionSearch("이름 · 종류 · 사용처 검색", _resourceQuery);
        search.Name = "ResourceSearch";
        AutomationProperties.SetName(search, "리소스 검색");
        var top = new StackPanel { Spacing = 10 };
        top.Children.Add(ActionBar(tabs, search));
        top.Children.Add(new Border { Height = 1, Background = Look.Line });
        if (data.Problems.Count > 0)
        {
            var warning = Trim(head.AddLine("일부 정보를 읽지 못했습니다 · " + data.Problems[0], Look.Detail, Look.TodoText),
                string.Join("\n", data.Problems));
            top.Children.Add(warning);
        }
        var filters = new DockPanel();
        top.Children.Add(filters);
        top.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(top, Dock.Top);
        var details = new ScrollViewer { Width = 252, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var side = new Border { Margin = new Thickness(14, 0, 0, 0), Child = details, Background = Look.Panel,
            CornerRadius = Look.Radius, BorderThickness = new Thickness(1), BorderBrush = Look.Line };
        DockPanel.SetDock(side, Dock.Right);
        var list = new ListBox { Name = "ResourceList", Background = Look.Body, Padding = new Thickness(0),
            ItemTemplate = new FuncDataTemplate<ResourceEntry>((entry, _) => entry == null ? null : ResourceRow(entry, project)) };
        list.Styles.Add(new Style(s => s.OfType<ListBoxItem>().Class(":selected").Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters = { new Setter(ContentPresenter.BackgroundProperty, Look.Selected),
                new Setter(ContentPresenter.BorderBrushProperty, Look.Accent), new Setter(ContentPresenter.BorderThicknessProperty, new Thickness(3, 0, 0, 0)) }
        });
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(list, "리소스 목록");
        var host = new Border();
        var body = new DockPanel { Children = { top, side, host } };
        ResourceEntry[] entries = [];
        var missing = data.Uses.Where(u => u.Missing).DistinctBy(u => u.Path).Count();
        Dictionary<ResourceTab, Button> buttons = [];
        void Tab(ResourceTab tab, string label, int count)
        {
            var button = head.AddButton(label, () =>
            {
                if (_resourceTab == tab || head != ResourceHead) return;
                ChangeResourceTab(tab);
                search.Text = "";
                ChooseTab();
            }, ButtonKind.Text, 13);
            button.Padding = new Thickness(8, 7);
            button.CornerRadius = default;
            button.BorderThickness = new Thickness(0, 0, 0, 2);
            button.Content = $"{label}  {count}";
            buttons.Add(tab, button);
            tabs.Children.Add(button);
        }
        var countLabel = Look.Label("", Look.Detail, Look.Dim);
        Tab(ResourceTab.Project, "이 프로젝트", data.Project.Count);
        Tab(ResourceTab.Missing, "필요한 자료", missing);
        Tab(ResourceTab.Library, "내 자료", data.Library.Count);
        void ChooseTab()
        {
            foreach (var (tab, button) in buttons)
            {
                bool active = tab == _resourceTab;
                button.BorderBrush = active ? Look.Accent : Look.Transparent;
                button.FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal;
                button.Foreground = active ? Look.Text : tab == ResourceTab.Missing && missing > 0 ? Look.TodoText : Look.Dim;
                AutomationProperties.SetItemStatus(button, active ? "현재 목록" : "");
            }
            entries = ResourceEntries(data, _resourceTab);
            var kinds = new[] { AllKinds }.Concat(entries.Select(e => e.Kind).Distinct()).ToArray();
            if (!kinds.Contains(_resourceKind)) _resourceKind = AllKinds;
            var kind = Look.PaintCombo(new ComboBox { Width = 116, ItemsSource = kinds, SelectedItem = _resourceKind });
            AutomationProperties.SetName(kind, "리소스 종류");
            kind.SelectionChanged += (_, _) => { _resourceKind = kind.SelectedItem as string ?? AllKinds; Fill(); };
            filters.Children.Clear();
            DockPanel.SetDock(kind, Dock.Left);
            filters.Children.Add(kind);
            if (_resourceTab == ResourceTab.Missing && data.Unassigned.Count > 0)
            {
                var toggle = new CheckBox { Name = "ShowUnassigned", Content = $"미배정 {data.Unassigned.Count}개 함께 보기",
                    IsChecked = _showUnassigned, Foreground = Look.Soft, FontSize = Look.Detail };
                toggle.IsCheckedChanged += (_, _) => { _showUnassigned = toggle.IsChecked == true; Fill(); };
                DockPanel.SetDock(toggle, Dock.Right);
                filters.Children.Add(toggle);
            }
            if (_resourceTab == ResourceTab.Library)
            {
                var library = Look.Paint(new Button { Content = "보관함 열기" }, ButtonKind.Link);
                library.Click += (_, _) => { SelectSource(); Navigate(Screen.Library); };
                DockPanel.SetDock(library, Dock.Right);
                filters.Children.Add(library);
            }
            countLabel.Margin = new Thickness(12, 0, 10, 0);
            filters.Children.Add(countLabel);
            Fill();
        }
        void Fill()
        {
            string query = _resourceQuery.Trim();
            bool Match(string s) => s.Contains(query, StringComparison.OrdinalIgnoreCase);
            var shown = entries.Where(e => (_showUnassigned || e.Unit != null || e.Uses.Length > 0) &&
                (_resourceKind == AllKinds || e.Kind == _resourceKind) &&
                (Match(e.Name) || Match(e.Kind) || Match(e.Note) || Match(e.Unit?.Target ?? e.Id) ||
                    e.Uses.Any(u => Match(u.Location)))).ToArray();
            countLabel.Text = _resourceTab switch
            {
                ResourceTab.Missing => $"누락 파일 {missing}개 · 미배정은 선택 사항입니다.",
                ResourceTab.Library => "여러 작품에서 쓸 수 있는 보관함 자료입니다.",
                _ => $"{shown.Length}개 · 이 작품에 저장된 자료"
            };
            side.IsVisible = shown.Length > 0;
            var selected = shown.FirstOrDefault(e => e.Id == _resourceSelection) ?? shown.FirstOrDefault();
            list.ItemsSource = shown;
            if (selected != null)
            {
                host.Child = list;
                list.SelectedItem = selected;
                list.ScrollIntoView(selected);
                return;
            }
            ResourceDetail = new("");
            details.Content = null;
            bool filtered = query.Length > 0 || _resourceKind != AllKinds;
            var (title, help) = filtered ? ("검색 결과가 없습니다.", "다른 이름이나 종류로 찾아보세요.") : _resourceTab switch
            {
                ResourceTab.Missing when data.Problems.Count != 0 => ("확인된 누락 파일이 없습니다.", "읽지 못한 항목은 다시 확인하세요."),
                ResourceTab.Missing => ("확인된 누락 파일이 없습니다.", data.Unassigned.Count > 0
                    ? "원고의 미배정 항목은 필요한 경우에만 설정하세요." : "작품의 자료를 변경했다면 새로 고침을 누르세요."),
                ResourceTab.Library => ("보관한 자료가 없습니다.", "프로젝트에서 자료를 선택하고 ‘보관함에 담기’를 누르세요."),
                _ => ("프로젝트에 자료가 없습니다.", "PNG나 WAV 파일을 끌어 놓거나 ‘내 자료’에서 복사하세요.")
            };
            host.Child = CollectionPrompt(title, help, Across(0));
        }
        search.TextChanged += (_, _) =>
        {
            if (head != ResourceHead || _screen != Screen.ProjectResources) return;
            _resourceQuery = search.Text ?? "";
            Fill();
        };
        list.SelectionChanged += (_, _) =>
        {
            if (head != ResourceHead || list.SelectedItem is not ResourceEntry entry) return;
            _resourceSelection = entry.Id;
            details.Content = ResourceInspector(head, project, entry, data, id =>
            {
                ChangeResourceTab(ResourceTab.Library);
                search.Text = "";
                _resourceSelection = id;
                ChooseTab();
            });
            details.ScrollToHome();
        };
        ChooseTab();
        return body;
    }

    private Control ResourceRow(ResourceEntry entry, ProjectView project)
    {
        var panel = new DockPanel { Margin = new Thickness(2, 5) };
        if (entry.Unit != null)
        {
            var cover = MaterialCover(entry.Unit, entry.Part?.Item, project.Folder, 64, 40);
            DockPanel.SetDock(cover, Dock.Left);
            cover.Margin = new Thickness(0, 0, 12, 0);
            panel.Children.Add(cover);
        }
        bool missing = entry.Unit == null && entry.Uses.Length > 0;
        var note = Trim(Look.Label(entry.Note, Look.Caption, missing ? Look.TodoText : Look.Soft));
        note.MaxWidth = 112;
        note.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(note, Dock.Right);
        panel.Children.Add(note);
        var text = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Trim(Look.Label(entry.Name, Look.BodySize, Look.Text, FontWeight.SemiBold)));
        var sub = entry.Kind + (entry.Field is { Detail.Length: > 0 } field ? " · " + field.Detail : "");
        text.Children.Add(Trim(Look.Label(sub, Look.Caption, Look.Dim)));
        panel.Children.Add(text);
        AutomationProperties.SetName(panel, $"{entry.Kind} · {entry.Name} · {entry.Note}");
        return panel;
    }

    private Control ResourceInspector(CardView head, ProjectView project, ResourceEntry entry, ResourceInventory data, Action<string> find)
    {
        var view = ResourceDetail = new(entry.Id);
        var body = new StackPanel { Spacing = 6, Margin = new Thickness(12) };
        void Line(string text, IBrush ink, double size = Look.Detail) => body.Children.Add(view.AddLine(text, size, ink));
        void ActionButton(string label, Action action, bool enabled = true, ButtonKind kind = ButtonKind.Primary)
        {
            var button = view.AddButton(label, () =>
            {
                if (enabled && view == ResourceDetail && !_libraryBusy && CurrentResources(head, project)) action();
            }, kind);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.MinHeight = 36;
            button.IsEnabled = enabled && !_libraryBusy;
            body.Children.Add(button);
        }
        body.Children.Add(view.AddLine(entry.Name, 18, Look.Text, FontWeight.SemiBold));
        Line(entry.Kind, Look.Dim);
        if (entry.Unit is { } unit)
        {
            var item = entry.Part?.Item;
            if (unit.Kind == "인물")
                body.Children.Add(PortraitDetail(unit, item == null ? project.Folder : null, item, null, compact: true));
            else if (unit.Kind is not ("소리" or "모션"))
                body.Children.Add(MaterialCover(unit, item, project.Folder, double.NaN, 126, full: true));
            Line(unit.Target, Look.Soft);
            if (entry.Part is { } part)
            {
                if (part.Source is { } source) Line($"{source.Creator} · {source.Terms}", Look.Soft);
                Line($"{part.Item.Count}개 파일 · {part.Item.Bytes:N0} B · {part.Item.Id[..8]}", Look.Dim, Look.Caption);
                var conflict = LauncherSession.ContentConflict(project.Folder, unit);
                ActionButton("이 작품에 복사", () => LibraryTask = TransferResource(head, project,
                    () => _session!.ApplyReviewedContent(project, part), $"‘{project.Name}’에 복사했습니다."), conflict.Problem == null);
                if (conflict.Problem != null) Line(conflict.Problem, Look.TodoText);
            }
            else
            {
                ActionButton(unit.Kind == "인물" ? "캐릭터 폴더 열기" : "파일 위치 열기",
                    () => ReportLocation(_session!.ShowProjectResourceLocation(project.Folder, unit)), kind: ButtonKind.Text);
                ActionButton("보관함에 담기", () => LibraryTask = TransferResource(head, project,
                    () => _session!.StoreContent(project.Folder, unit), "보관함에 담았습니다."), kind: ButtonKind.Outline);
            }
        }
        else
        {
            if (entry.Uses.Length > 0)
            {
                Line("파일 없음", Look.TodoText);
                Line(entry.Id, Look.Soft);
                var path = entry.Id.Split('/');
                bool portrait = path is ["assets", "portraits", ..];
                string target = portrait ? $"assets/portraits/{path[2]}" : entry.Id;
                var candidate = data.Library.FirstOrDefault(p => p.Item.Unit.Target.Equals(target, StringComparison.OrdinalIgnoreCase));
                if (candidate != null)
                {
                    Line("내 자료에 같은 경로의 항목이 있습니다.", Look.Soft);
                    ActionButton("내 자료에서 확인", () => find(candidate.Item.Id));
                }
                if (!portrait && path.Length == 3)
                    ActionButton("파일 선택…", () => OpenFiles([], new ContentUnit(entry.Id)),
                        kind: candidate == null ? ButtonKind.Primary : ButtonKind.Outline);
                else
                {
                    Line("위 경로의 파일을 복구한 뒤 새로 고침을 누르세요.", Look.Dim);
                    ActionButton("폴더에서 확인", () => ShowFolder(project.Folder), kind: ButtonKind.Outline);
                }
            }
            else Line("원고에 아직 배정하지 않았습니다. 장면에 따라 비워 두어도 됩니다.", Look.Soft);
            if (entry.Field is { } field)
                ActionButton(entry.Uses.Length == 0 ? "배정하기…" : "다른 자료로 배정…", () => StartAssignment(head, project, field),
                    kind: entry.Uses.Length == 0 ? ButtonKind.Primary : ButtonKind.Text);
        }
        if (entry.Uses.Length > 0)
        {
            body.Children.Add(new Border { Height = 1, Background = Look.Line, Margin = new Thickness(0, 5) });
            body.Children.Add(view.AddLine("사용처", Look.BodySize, Look.Text, FontWeight.SemiBold));
            foreach (var group in entry.Uses.GroupBy(u => u.Role).OrderBy(g => g.Key == "템플릿"))
            {
                var places = group.Select(u => u.Location).Distinct().ToArray();
                if (group.Key == "템플릿")
                {
                    var title = view.AddLine($"{TemplateLabel.Family(project.Template.Id)} 템플릿 기본 자료", Look.Detail, Look.Soft);
                    ToolTip.SetTip(title, places[0]);
                    body.Children.Add(title);
                    continue;
                }
                Line(group.Key + (places.Length > 1 ? $" · {places.Length}곳" : ""), Look.LinkText);
                foreach (var location in places.Take(5))
                {
                    var parts = location.Split(" · ");
                    var label = location.StartsWith("game/script/") && parts.Length == 4
                        ? $"{parts[1]} · {parts[2]}" : location;
                    var place = view.AddLine(label, Look.Detail, Look.Soft);
                    ToolTip.SetTip(place, location);
                    body.Children.Add(place);
                }
                if (places.Length > 5) Line($"외 {places.Length - 5}곳", Look.Dim, Look.Caption);
            }
        }
        return body;
    }

    private async Task TransferResource(CardView head, ProjectView project, Func<LibraryResult> transfer, string success)
    {
        _libraryBusy = true;
        SetStatus("자료를 확인하고 있습니다…");
        try
        {
            var result = await Task.Run(transfer);
            if (CurrentResources(head, project)) SetStatus((result.Problem ?? success) + result.WarningText);
        }
        finally
        {
            _libraryBusy = false;
            if (_screen is Screen.ProjectResources or Screen.Library) Rebuild();
        }
    }
}
