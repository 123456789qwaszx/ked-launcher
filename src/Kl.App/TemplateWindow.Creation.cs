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

    private void Creation(InstalledTemplate? requested, UserRelease? release, bool preferSample)
    {
        Page("새 프로젝트", false);
        _close.Content = "취소";
        _body.Spacing = 10;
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
        destination.TextTrimming = TextTrimming.None;
        void Preview()
        {
            if (!_busy) Report("");
            var parent = _parent.Text?.Trim() ?? "";
            var name = _name.Text?.Trim() ?? "";
            string path = name.Length == 0 || parent.Length == 0 ? "" : Path.Join(parent, name);
            destination.Text = path == "" ? "선택한 위치에 작품 이름으로 새 폴더를 만듭니다."
                : $"만들 폴더 · {path}";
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
        var starter = new RadioButton { GroupName = "ProjectSource", Content = "시작 자료로 시작", IsChecked = true };
        var sample = new RadioButton { GroupName = "ProjectSource", Content = "견본으로 시작", Name = "UseSample" };
        var sampleNote = Line("", Look.Soft);
        Edition? selected = null;
        void UpdateSelection()
        {
            selected = template.SelectedIndex < 0 ? null :
                choices[template.SelectedIndex].Editions.ElementAtOrDefault(version.SelectedIndex);
            purpose.Text = selected == null ? "" : CatalogTemplate.Describe(selected.Game).Purpose;
            _only.IsEnabled = _submit.IsEnabled = selected != null;
            if (selected == null) return;
            sample.IsEnabled = selected.Game.HasSample;
            sampleNote.Text = sample.IsEnabled
                ? "견본의 대본과 자료를 편집용으로 복사합니다. 원본은 그대로 남습니다."
                : "이 버전은 견본을 제공하지 않습니다.";
            if (sample.IsEnabled && preferSample && Matches(selected)) sample.IsChecked = true;
            else starter.IsChecked = true;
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

        _body.Children.Add(new Border { Height = 1, Background = Look.Line });
        void Option(RadioButton button, TextBlock note)
        {
            note.Margin = new Thickness(32, 0, 0, 0);
            _body.Children.Add(new StackPanel { Children = { button, note } });
        }
        Option(starter, Line("템플릿의 기본 자료를 복사합니다. 예시 대본이 들어 있을 수 있습니다.", Look.Soft));
        Option(sample, sampleNote);
        _only.IsVisible = _submit.IsVisible = true;
        _submit.IsDefault = true;
        Task Submit(bool open) => selected is { } edition
            ? Create(edition.Game, sample.IsChecked == true, edition.Release, open)
            : Task.CompletedTask;
        _submit.Click += async (_, _) => await Submit(true);
        _only.Click += async (_, _) => await Submit(false);
        FocusOn(_name);
    }
}
