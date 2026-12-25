#if K05_MODULES
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    internal Window? StarterDialog { get; private set; }

    private async void ShowStarterDialog()
    {
        if (_session is not { } session || !CanChangeProject()) return;
        var body = DialogBody("새 작품", "선택한 템플릿의 시작 자료로 작품을 만듭니다.");
        var dialog = StarterDialog = ProjectDialog("새 작품", body);
        var name = Look.PaintBox(new TextBox { Name = "StarterName", MaxLength = 80, PlaceholderText = "작품 이름을 입력하세요" });
        var parent = Look.PaintBox(new TextBox { Name = "StarterParent", Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            PlaceholderText = "상위 폴더를 선택하세요" });
        var browse = ModuleButton("찾아보기", _ => PickAndRun("작품을 저장할 상위 폴더 선택", folder => parent.Text = folder, dialog));
        browse.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(browse, Dock.Right);
        var templates = session.ProjectTemplates();
        string? problem = templates.Length == 0 ? "템플릿 탭에서 먼저 템플릿을 추가하세요." : null;
        var picker = Look.PaintCombo(new ComboBox
        {
            ItemsSource = templates.Select(t => t.Label).ToArray(),
            SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = problem == null
        });
        var play = new CheckBox { Content = "만든 뒤 바로 실행", Foreground = Look.Text, IsChecked = true };
        var status = Look.Label(problem ?? "", Look.Detail, Look.Blocked);
        status.TextWrapping = TextWrapping.Wrap;
        status.IsVisible = problem != null;
        var buttons = Across(8);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var cancel = ModuleButton("취소", _ => dialog.Close());
        cancel.IsCancel = true;
        var create = Look.Paint(new Button { Content = "만들기", IsEnabled = problem == null }, ButtonKind.Primary);
        buttons.Children.Add(cancel);
        buttons.Children.Add(create);
        body.Children.Add(Look.Label("작품 이름", 13, Look.Text, FontWeight.SemiBold));
        body.Children.Add(name);
        body.Children.Add(Look.Label("템플릿", 13, Look.Text, FontWeight.SemiBold));
        body.Children.Add(picker);
        body.Children.Add(Look.Label("저장할 상위 폴더", 13, Look.Text, FontWeight.SemiBold));
        body.Children.Add(new DockPanel { Children = { browse, parent } });
        body.Children.Add(play);
        body.Children.Add(status);
        body.Children.Add(buttons);
        bool saving = false;
        dialog.Closing += (_, e) => e.Cancel = saving;
        create.Click += async (_, _) =>
        {
            if (saving || picker.SelectedIndex < 0) return;
            var template = templates[picker.SelectedIndex];
            string folder = parent.Text?.Trim() ?? "", title = name.Text?.Trim() ?? "";
            bool run = play.IsChecked == true;
            saving = true;
            body.IsEnabled = false;
            status.IsVisible = true;
            status.Foreground = Look.Dim;
            status.Text = "첫 장면을 준비하고 있습니다…";
            var result = await Task.Run(() => session.CreateTemplateProject(template, folder, title));
            saving = false;
            body.IsEnabled = true;
            if (result.Project is not { } project)
            {
                status.Foreground = Look.Blocked;
                status.Text = result.Problem;
                return;
            }
            dialog.Close();
            var read = session.OpenProject(project.Folder);
            ShowProject(read, "첫 장면을 만들었습니다.");
            if (run && read.Project != null) SetStatus(session.Play(KedProject.StoryFolderName, project.Folder).Message);
        };
        dialog.Opened += (_, _) => name.Focus();
        await dialog.ShowDialog(this);
        StarterDialog = null;
    }
}
#endif
