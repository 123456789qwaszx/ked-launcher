using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private async void OpenGameSettings(WorkbenchView current)
    {
        if (_session == null || OwnedWindows.Count != 0) return;
        var project = current.Project;
        var (doc, problem) = _session.OpenDialogue(project, _session.SelectedPlayer(project));
        if (doc == null) { SetStatus(problem!); return; }

        var draft = doc.Draft;
        var spec = draft.Design.Spec;
        const string title = "게임 화면 설정";
        var body = DialogBody(title, $"{project.Name}  ·  이 작품에만 적용됩니다.");
        var dialog = ProjectDialog(title, new ScrollViewer { Content = body });
        dialog.Width = 620;
        dialog.MaxHeight = 650;
        // 위치와 크기를 비교하기 위한 예시. 실제 게임의 연출이나 폰트를 재현하지 않는다.
        const double scale = 0.4;
        var scene = new Grid { Width = 1280 * scale, Height = 720 * scale, Background = Look.Nav, ClipToBounds = true };
        var pictures = new List<Bitmap>();
        Image Picture(byte[] bytes, Stretch stretch)
        {
            using var input = new MemoryStream(bytes);
            var bitmap = new Bitmap(input);
            pictures.Add(bitmap);
            return new Image { Source = bitmap, Stretch = stretch };
        }
        dialog.Closed += (_, _) => pictures.ForEach(b => b.Dispose());
        var box = new Grid { Height = 65, Width = 430, VerticalAlignment = VerticalAlignment.Bottom, ClipToBounds = true };
        try
        {
            if (draft.Design.Background is { } background) scene.Children.Add(Picture(background, Stretch.UniformToFill));
            box.Children.Add(Picture((draft.Current.Image ?? draft.Design.Frame).Bytes, Stretch.Fill));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            box.Background = Look.Text;
        }
        var sample = Look.Label(spec.Sample ?? "창문 너머로 여름의 마지막 햇살이 비쳤다.", Look.BodySize, Look.OnAccent);
        sample.Margin = new Thickness(24, 12);
        sample.TextWrapping = TextWrapping.Wrap;
        box.Children.Add(sample);
        scene.Children.Add(box);
        var date = new Border { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(8, 4), Background = Look.Nav, CornerRadius = Look.Radius, IsVisible = spec.DateTop != null,
            Child = Look.Label("7월 1일", 12, Look.Text, FontWeight.Bold) };
        scene.Children.Add(date);
        body.Children.Add(new Viewbox { Child = scene, Stretch = Stretch.Uniform, MaxHeight = 256 });
        body.Children.Add(Look.Label("크기와 위치 예시 · 실제 화면은 게임 실행에서 확인하세요.", Look.Caption, Look.Dim));

        var controls = new CardView("game-settings");
        var fields = new List<(Slider Slider, DialogueRange Range)>();
        var status = Look.Label(doc.Warning ?? "", Look.Detail, Look.TodoText);
        var reset = controls.AddButton("기본값으로", () => Reset(), ButtonKind.Text);
        var cancel = controls.AddButton("취소", dialog.Close);
        cancel.IsCancel = true;
        var save = controls.AddButton("저장", () => Save(), ButtonKind.Primary);
        status.TextWrapping = TextWrapping.Wrap;
        status.IsVisible = doc.Warning != null;
        void Update()
        {
            sample.FontSize = (draft.Current.Size ?? spec.Size.Default) * scale;
            box.Margin = new Thickness(0, 0, 0, (draft.Current.Bottom ?? spec.Bottom.Default) * scale);
            date.Margin = new Thickness(16, (draft.Current.DateTop ?? spec.DateTop?.Default ?? 0) * scale, 0, 0);
            save.IsEnabled = draft.Dirty && draft.Current.BrokenImage == null;
            reset.IsEnabled = fields.Any(f => f.Slider.Value != f.Range.Default);
        }
        void Field(string label, string name, DialogueRange range, int? initial, Action<int> set)
        {
            var slider = new Slider { Name = name, Minimum = range.Min, Maximum = range.Max, Value = initial ?? range.Default,
                SmallChange = 1, LargeChange = 5, TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(slider, label);
            fields.Add((slider, range));
            var caption = Look.Label(label, Look.BodySize, Look.Text);
            caption.Width = 136;
            DockPanel.SetDock(caption, Dock.Left);
            var value = Look.Label(slider.Value.ToString("0"), Look.BodySize, Look.LinkText, FontWeight.SemiBold);
            value.Width = 46;
            value.TextAlignment = TextAlignment.Right;
            DockPanel.SetDock(value, Dock.Right);
            slider.ValueChanged += (_, _) =>
            {
                var integer = (int)Math.Round(slider.Value);
                value.Text = integer.ToString();
                set(integer);
                Update();
            };
            body.Children.Add(new DockPanel { Children = { caption, value, slider } });
        }
        Field("대사 글자 크기", "DialogueSize", spec.Size, draft.Current.Size, n => draft.Change(draft.Current with { Size = n }));
        Field("대화창 아래 여백", "DialogueBottom", spec.Bottom, draft.Current.Bottom, n => draft.Change(draft.Current with { Bottom = n }));
        if (spec.DateTop is { } top)
            Field("날짜 위 여백", "DateTop", top, draft.Current.DateTop, n => draft.Change(draft.Current with { DateTop = n }));
        void Reset()
        {
            foreach (var (slider, range) in fields) slider.Value = range.Default;
        }
        void Save()
        {
            var error = !IsManagementTarget(project, Screen.Projects) || _session.Saving
                ? "작업 대상과 저장 상태를 확인하세요." : _session.SaveDialogue(doc);
            if (error != null) { status.Text = error; status.IsVisible = true; return; }
            dialog.Close();
            SetStatus($"‘{project.Name}’의 게임 화면 설정을 저장했습니다.");
        }
        Update();
        var actions = Across(8);
        actions.Children.Add(cancel);
        actions.Children.Add(save);
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        body.Children.Add(status);
        body.Children.Add(ActionBar(reset, actions));
        await dialog.ShowDialog(this);
    }
}
