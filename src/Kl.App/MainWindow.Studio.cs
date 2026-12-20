using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private Control BuildStudio()
    {
        var head = MarketHead = new("studio");
        var library = _session!.StudioContents();
        bool changed = _chosen.RemoveWhere(p => !library.Items.Contains(p)) > 0;
        MarketRows.Clear();
        var page = new StackPanel { Spacing = 16 };
        var back = Across(6);
        back.Children.Add(head.AddButton("마켓", () => Navigate(Screen.Market), ButtonKind.Text));
        back.Children.Add(head.AddButton("보관함", () => Navigate(Screen.Library), ButtonKind.Text));
        page.Children.Add(ActionBar(head.AddLine("새 작품 만들기", Look.PageTitle, Look.Text, FontWeight.Bold), back));
        page.Children.Add(head.AddLine("원고 한 편을 고르고 필요한 에셋을 추가하세요. 배역과 장면은 프로젝트 편집 화면에서 지정합니다.", Look.BodySize, Look.Dim));
        var title = StudioName = Look.PaintBox(new TextBox
        {
            Text = _projectTitle,
            PlaceholderText = "새 작품 이름",
            MaxLength = 80,
            Height = Look.CommandHeight,
            VerticalContentAlignment = VerticalAlignment.Center
        });
        var create = head.AddButton("저장 위치 선택…", () => PickAndRun("새 작품 폴더를 만들 위치", StartStudio), ButtonKind.Primary);
        var summary = head.AddLine("", Look.Detail, Look.LinkText);
        var reset = head.AddButton("선택 해제", () => { _chosen.Clear(); Rebuild(); }, ButtonKind.Text);
        void Update()
        {
            int stories = _chosen.Count(p => p.Item.Unit.Kind == "원고");
            var selected = _chosen.FirstOrDefault(p => p.Item.Player != null)?.Item.Player;
            string? issue = selected == null ? null : _session.PlayerProblem(selected);
            bool conflict = _chosen.DistinctBy(p => p.Item.Unit.Target, StringComparer.OrdinalIgnoreCase).Count() != _chosen.Count;
            summary.Text = _marketBusy ? "선택한 항목을 확인 중입니다…" : conflict ? "이름이 겹치는 항목은 한 버전만 선택하세요." :
                issue ?? $"원고 {stories} / 1    ·    에셋 {_chosen.Count - stories - (selected == null ? 0 : 1)}개    ·    {selected?.Label ?? "기본 Player"}";
            create.IsEnabled = !_marketBusy && issue == null && stories == 1 && !conflict && !string.IsNullOrWhiteSpace(title.Text);
            reset.IsEnabled = !_marketBusy && _chosen.Count > 0;
        }
        title.TextChanged += (_, _) => { if (title == StudioName) { _projectTitle = title.Text ?? ""; Update(); } };
        title.IsEnabled = !_marketBusy;
        page.Children.Add(ActionBar(title, create));
        page.Children.Add(ActionBar(summary, reset));
        if (changed || library.Problems.Count > 0)
            page.Children.Add(head.AddLine(library.Problems.FirstOrDefault() ?? "변경된 패키지를 선택에서 제외했습니다.", Look.Detail, Look.TodoText));
        foreach (var (category, story, player) in new[]
        {
            ("01    시나리오", true, false),
            ("02    그림 · 소리 · 모션", false, false),
            ("03    Player 템플릿 · 선택하지 않으면 런처 기본값", false, true)
        })
        {
            var rows = library.Items.Where(p => (p.Item.Unit.Kind == "원고") == story && p.Item.Unit.IsPlayer == player).ToArray();
            var group = new StackPanel { Spacing = 0 };
            var label = head.AddLine(category, Look.BodySize, Look.Soft, FontWeight.SemiBold);
            label.Margin = Look.HeaderPadding;
            group.Children.Add(new Border { Background = Look.PanelHead, Child = label });
            if (rows.Length == 0)
            {
                var empty = head.AddLine(player ? "프로젝트 편집 화면에서도 Player를 선택할 수 있습니다." : story ? "마켓이나 내 프로젝트에서 원고를 먼저 담아 주세요." : "에셋은 작품을 만든 뒤에도 추가할 수 있습니다.", Look.Detail, Look.Dim);
                empty.Margin = Look.RowPadding;
                group.Children.Add(empty);
            }
            foreach (var part in rows)
            {
                var item = part.Item;
                var row = new CardView(item.Unit.Target);
                MarketRows.Add(row);
                var desc = new StackPanel { Spacing = 4 };
                desc.Children.Add(Trim(row.AddLine($"{item.Unit.Kind}    {part.Source?.Title ?? item.Unit.Name}", Look.BodySize, Look.Text, FontWeight.SemiBold)));
                desc.Children.Add(Trim(row.AddLine($"{part.Source?.Creator ?? "직접 등록"}  ·  {item.Unit.Target}  ·  {item.Id[..8]}", Look.Caption, Look.Dim)));
                if (part.Source != null) desc.Children.Add(row.AddLine(part.Source.Terms, Look.Caption, Look.Soft));
                string? problem = item.Player == null ? null : _session.PlayerProblem(item.Player);
                if (problem != null) desc.Children.Add(row.AddLine(problem, Look.Detail, Look.TodoText));
                bool chosen = _chosen.Contains(part);
                var toggle = row.AddButton(chosen ? "선택 취소" : "선택", () =>
                {
                    if (_marketBusy) return;
                    if (!_chosen.Remove(part))
                    {
                        if (story) _chosen.RemoveWhere(p => p.Item.Unit.Kind == "원고");
                        if (player) _chosen.RemoveWhere(p => p.Item.Unit.IsPlayer);
                        _chosen.Add(part);
                    }
                    Rebuild();
                }, chosen ? ButtonKind.Outline : ButtonKind.Text);
                toggle.IsEnabled = !_marketBusy && (chosen || problem == null);
                Control actions = toggle;
                if (item.Player is { Id: not PlayerTemplate.BuiltIn } template)
                {
                    var pair = Across(6);
                    pair.Children.Add(row.AddButton("파일 연결", () => ConnectTemplate(template), ButtonKind.Text));
                    pair.Children.Add(toggle);
                    actions = pair;
                }
                toggle.MinWidth = 98;
                row.Root = new Border
                {
                    Padding = Look.RowPadding,
                    Background = chosen ? Look.Selected : Look.Panel,
                    BorderThickness = new Thickness(0, 1, 0, 0),
                    BorderBrush = Look.Line,
                    Child = ActionBar(WithCover(desc, item, false), actions)
                };
                group.Children.Add(row.Root);
            }
            page.Children.Add(Look.Frame(group, Look.Panel));
        }
        Update();
        var scroll = Page(page, top: 24);
        scroll.Tag = Screen.Studio;
        if (_body.Child is ScrollViewer previous && Equals(previous.Tag, scroll.Tag))
        {
            var offset = previous.Offset;
            scroll.Loaded += (_, _) => scroll.Offset = offset;
        }
        return scroll;
    }

    internal void StartStudio(string parent)
    {
        if (!_marketBusy && _screen == Screen.Studio)
            MarketTask = AssembleProject(parent, StudioName.Text?.Trim() ?? "", [.. _chosen]);
    }

    private async Task AssembleProject(string parent, string name, StudioPart[] parts)
    {
        _marketBusy = true;
        Rebuild();
        ProjectRead result;
        try { result = await Task.Run(() => _session!.Assemble(parent, name, parts)); }
        finally { _marketBusy = false; }
        if (result.Project is not { } project)
        {
            Rebuild();
            SetStatus(result.Problem ?? "작품을 만들지 못했습니다.");
            return;
        }
        _chosen.Clear();
        _projectTitle = "";
        if (_screen == Screen.Studio && CanChangeProject())
            ShowProject(_session!.OpenProject(project.Folder), "작품을 만들었습니다. 「프로젝트 검사」에서 원고와 배정 상태, 다음 작업을 확인하세요.");
        else
        {
            Rebuild();
            SetStatus($"작품을 만들었습니다 · {project.Folder}");
        }
    }
}
