using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

internal sealed partial class TemplateWindow
{
    private sealed record Edition(InstalledTemplate Game, UserRelease? Release)
    {
        public string Version => Release == null ? Game.Manifest.Version : $"v{Release.Number}";
    }

    private sealed record Choice(string Name, Edition[] Editions);

    private List<Choice> ProjectChoices()
    {
        var catalog = CatalogTemplate.From(_session.TemplateList());
        var choices = catalog.Where(t => t.Versions.Count > 0)
            .Select(t => new Choice(t.Info.Name, t.Versions.Select(g => new Edition(g, null)).ToArray())).ToList();
        foreach (var item in _session.UserTemplates())
        {
            var game = catalog.SelectMany(t => t.Versions).FirstOrDefault(item.Uses);
            if (game == null) continue;
            var editions = _session.Releases(item).OrderByDescending(r => r.Number)
                .Select(r => new Edition(game, r)).ToArray();
            if (editions.Length > 0) choices.Add(new($"{item.Name}  ·  {game.Label}", editions));
        }
        return choices;
    }

    private void Creation(InstalledTemplate? requested, UserRelease? release)
    {
        Page("새 프로젝트", false);
        _close.Content = "취소";
        _body.Spacing = 12;
        var choices = ProjectChoices();
        bool Matches(Edition e) => requested != null && e.Game.Fingerprint == requested.Fingerprint &&
            e.Game.Manifest.TemplateId == requested.Manifest.TemplateId &&
            e.Game.Manifest.Version == requested.Manifest.Version && e.Release == release;
        int index = requested == null ? 0 : choices.FindIndex(c => c.Editions.Any(Matches));
        var browse = Command("템플릿 둘러보기", ButtonKind.Link, () => { BrowseCatalog = true; Close(); });
        if (choices.Count == 0 || index < 0)
        {
            Height = MinHeight = 250;
            _body.Children.Add(Line(requested == null
                ? "사용할 수 있는 템플릿이 없습니다. 템플릿 목록에서 원하는 템플릿을 추가하거나 설치 상태를 확인하세요."
                : "선택한 템플릿 버전을 찾을 수 없습니다. 템플릿 목록에서 설치 상태를 확인하세요.", Look.Soft));
            _body.Children.Add(browse);
            FocusOn(browse);
            return;
        }

        _body.Children.Add(_form);
        var destination = Line("", Look.Dim);
        destination.TextWrapping = TextWrapping.NoWrap;
        destination.TextTrimming = TextTrimming.PathSegmentEllipsis;
        void Preview()
        {
            var parent = _parent.Text?.Trim() ?? "";
            var name = _name.Text?.Trim() ?? "";
            string path = name.Length == 0 || parent.Length == 0 ? "" : Path.Join(parent, name);
            destination.Text = path == "" ? "선택한 위치에 작품 이름으로 새 폴더를 만듭니다."
                : path;
            ToolTip.SetTip(destination, path == "" ? null : path);
        }
        _parent.TextChanged += (_, _) => Preview();
        _name.TextChanged += (_, _) => Preview();
        Preview();
        _form.Children.Add(destination);

        ComboBox Picker(string label, string id)
        {
            var picker = new ComboBox { Name = id, HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(picker, label);
            return picker;
        }
        var template = Picker("내 템플릿", "ProjectTemplate");
        var version = Picker("버전", "ProjectVersion");
        template.ItemsSource = choices.Select(c => c.Name).ToArray();
        template.SelectedIndex = index;
        var grid = new Grid { ColumnDefinitions = new("*,116"), ColumnSpacing = 12 };
        var versions = new StackPanel { Spacing = 8, Children = { Line("버전", Look.Text, 14, FontWeight.SemiBold), version } };
        Grid.SetColumn(versions, 1);
        grid.Children.Add(new StackPanel { Spacing = 8, Children = { Line("내 템플릿", Look.Text, 14, FontWeight.SemiBold), template } });
        grid.Children.Add(versions);
        _body.Children.Add(grid);
        var purpose = Line("", Look.Soft);
        _body.Children.Add(purpose);
        Edition? selected = null;
        void UpdateSelection()
        {
            selected = template.SelectedIndex < 0 ? null :
                choices[template.SelectedIndex].Editions.ElementAtOrDefault(version.SelectedIndex);
            purpose.Text = selected == null ? "" : CatalogTemplate.Describe(selected.Game).Purpose;
            _submit.IsEnabled = selected != null;
        }
        void SetVersions(int position)
        {
            version.ItemsSource = template.SelectedIndex < 0 ? Array.Empty<string>() :
                choices[template.SelectedIndex].Editions.Select(e => e.Version).ToArray();
            version.SelectedIndex = position;
            UpdateSelection();
        }
        template.SelectionChanged += (_, _) => SetVersions(0);
        version.SelectionChanged += (_, _) => UpdateSelection();
        SetVersions(requested == null ? 0 : Array.FindIndex(choices[index].Editions, Matches));

        var starter = new RadioButton { Content = "시작 자료", IsChecked = true };
        var sample = new RadioButton { Content = "견본 복사", Name = "UseSample" };
        var hint = Line("시작 자료에는 예시 대본이 포함될 수 있습니다.", Look.Soft);
        var original = hint.Text;
        sample.IsCheckedChanged += (_, _) => hint.Text = sample.IsChecked == true
            ? "견본 게임의 대본과 자료를 복사합니다. 원본은 그대로 유지됩니다." : original;
        _body.Children.Add(new Border { Height = 1, Background = Look.Line });
        _body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, Children = { starter, sample } });
        _body.Children.Add(hint);
        _submit.IsVisible = true;
        _submit.IsDefault = true;
        _submit.Click += async (_, _) =>
        {
            if (selected is { } edition) await Create(edition.Game, sample.IsChecked == true, edition.Release);
        };
        FocusOn(_name);
    }
}
