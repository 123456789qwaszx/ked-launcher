using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal Task AddingMaterials { get; private set; } = Task.CompletedTask;

    private async void AddMaterials(string name, BasicMaterial[] items)
    {
        if (_screen != Screen.Materials || !AddingMaterials.IsCompleted || _session == null || !CanChangeProject()) return;
        StopMaterialAudio();
        var projects = _session.RecentProjects.Select(folder => _session.ReadEditableProject(folder).Project)
            .OfType<ProjectView>().ToArray();
        const string title = "프로젝트에 추가";
        string note = items.Length == 1
            ? $"{name}  ·  {items[0].Category}  ·  {Path.GetFileName(items[0].File.FilePath)}"
            : $"{name} 세트  ·  {items.Length}개\n{string.Join(", ", items.Select(x => x.Name))}";
        var body = DialogBody(title, note);
        var dialog = ProjectDialog(title, new ScrollViewer { Content = body, MaxHeight = Math.Max(360, Bounds.Height - 70) });
        var buttons = Across(8);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var cancel = Look.Paint(new Button { Content = "취소", IsCancel = true }, ButtonKind.Outline);
        cancel.Click += (_, _) => dialog.Close();
        buttons.Children.Add(cancel);
        if (projects.Length == 0)
        {
            body.Children.Add(Look.Label("먼저 프로젝트를 만들거나 기존 프로젝트 폴더를 추가하세요.", Look.BodySize, Look.Text));
            var go = Look.Paint(new Button { Content = "프로젝트로 이동" }, ButtonKind.Primary);
            go.Click += (_, _) => { dialog.Close(); Navigate(Screen.Projects); };
            buttons.Children.Add(go);
            body.Children.Add(buttons);
            await dialog.ShowDialog(this);
            return;
        }

        var names = projects.Select(p => projects.Count(other => other.Name == p.Name) > 1
            ? $"{p.Name}   ·   {p.Folder}" : p.Name).ToArray();
        var target = Look.PaintCombo(new ComboBox { ItemsSource = names, HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = Math.Max(0, Array.FindIndex(projects, p => p.Folder == ProjectDetails.Tool)) });
        AutomationProperties.SetName(target, "대상 프로젝트");
        var path = Look.Label("", Look.Detail, Look.Dim);
        path.TextWrapping = TextWrapping.Wrap;
        var status = Look.Label("", Look.BodySize, Look.Soft);
        status.TextWrapping = TextWrapping.Wrap;
        var add = Look.Paint(new Button { Content = "추가", MinWidth = 88, HorizontalContentAlignment = HorizontalAlignment.Center },
            ButtonKind.Primary);
        buttons.Children.Add(add);
        body.Children.Add(Look.Label("대상 프로젝트", Look.Detail, Look.Text, FontWeight.SemiBold));
        body.Children.Add(target);
        body.Children.Add(path);
        body.Children.Add(status);
        body.Children.Add(buttons);

        void Refresh()
        {
            add.IsEnabled = false;
            if (target.SelectedIndex < 0) return;
            var project = projects[target.SelectedIndex];
            path.Text = project.Folder;
            var review = LauncherSession.ReviewDestinations(project.Folder);
            var checks = items.Select(item => review(item.File.Unit())).ToArray();
            var error = checks.FirstOrDefault(x => !x.Exists && x.Problem != null).Problem;
            int skipped = checks.Count(x => x.Exists);
            status.Foreground = error != null ? Look.Blocked : Look.Soft;
            status.Text = error ?? (skipped == items.Length ? "같은 이름의 소재가 이미 있습니다. 기존 파일을 유지합니다."
                : skipped > 0 ? $"같은 이름의 소재 {skipped}개를 제외하고 {items.Length - skipped}개를 추가합니다."
                : "프로젝트에 사본을 추가합니다. 현재 장면과 배정은 그대로 유지됩니다.");
            add.IsEnabled = error == null && items.Length != skipped;
        }
        target.SelectionChanged += (_, _) => Refresh();
        Refresh();

        bool busy = false;
        dialog.Closing += (_, e) => { if (busy) e.Cancel = true; };
        add.Click += (_, _) =>
        {
            if (!busy && add.IsEnabled && target.SelectedIndex >= 0)
                AddingMaterials = Save(projects[target.SelectedIndex]);
        };
        async Task Save(ProjectView project)
        {
            busy = true;
            buttons.IsEnabled = target.IsEnabled = false;
            status.Text = "소재를 추가하고 있습니다…";
            var result = await Task.Run(() => _session.AddBasicMaterials(project, items));
            busy = false;
            if (result.Problem != null)
            {
                buttons.IsEnabled = target.IsEnabled = true;
                status.Foreground = Look.Blocked;
                status.Text = result.Problem;
                return;
            }
            dialog.Close();
            SetStatus($"{project.Name}  ·  {name}  ·  {result.Added}개 추가" +
                (result.Skipped > 0 ? $"  ·  같은 이름 {result.Skipped}개 건너뜀" : ""));
        }
        await dialog.ShowDialog(this);
    }
}
