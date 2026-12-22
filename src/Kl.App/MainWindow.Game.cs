#if K05_MODULES
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{

    private Action? _refreshGame;

    private Control GameCommand(WorkbenchView bench)
    {
        string folder = bench.Project.Folder;
        var button = Look.Paint(new Button
        {
            Name = "GameCommand", Height = 44, MinWidth = 160, Padding = new Thickness(22, 0),
            FontSize = 15, FontWeight = FontWeight.Bold,
            HorizontalContentAlignment = HorizontalAlignment.Center
        }, ButtonKind.Primary);
        button.Resources["ButtonBackground"] = Gold;
        button.Resources["ButtonBackgroundPointerOver"] = Look.Brush("#FFE2A0");
        var note = Look.Label("", Look.Detail, Look.Soft);
        var package = _session!.PlaybackStatus(bench.Project).Package;
        note.TextWrapping = TextWrapping.Wrap;
        bool showing = false;
        void Refresh()
        {
            bool busy = _session!.GameRunning(folder);
            if (button.Content != null && busy == showing) return;
            showing = busy;
            button.Content = busy ? "게임 창 보기" : "게임 실행";
            button.IsEnabled = busy || bench.Play.CanPlay;
            note.Text = busy ? "게임 창 보기는 현재 화면을 유지합니다. 미리보기는 선택한 이야기를 처음부터 재생합니다."
                : bench.Play.CanPlay ? "게임 실행은 별도 창에서 타이틀을 엽니다. 미리보기는 선택한 이야기부터 시작합니다."
                : bench.Play.Sub;
            if (package != null) note.Text = package.Label + (busy ? " · 현재 게임 창으로 돌아갑니다." : " · 게임 홈을 엽니다.");
        }
        _refreshGame = Refresh;
        Refresh();
        button.Click += (_, _) =>
        {
            SetStatus(showing ? _session!.ShowGame(folder) : _session!.StartGame(folder, bench.Current!.Name).Message);
            Refresh();
        };
        return ActionBar(note, button);
    }

    private Control GameTemplates(WorkbenchView bench)
    {
        var project = bench.Project;
        var status = _session!.PlaybackStatus(project);
        if (status.Package != null) return GameCommand(bench);
        var options = _session.ProjectPlayers(project);
        var section = new StackPanel { Spacing = 12 };
        var title = new StackPanel { Spacing = 4 };
        title.Children.Add(Look.Label("게임 템플릿", Look.Detail, Gold, FontWeight.SemiBold));
        title.Children.Add(Look.Label("어떤 게임으로 시작할까요?", 22, Look.Text, FontWeight.Bold));
        section.Children.Add(title);
        if (status.Problem != null)
            section.Children.Add(Look.Label(status.Problem, Look.Detail, Look.TodoText));
        var cards = new StackPanel { Spacing = 10 };
        // 한 제품의 버전은 상세 설정에서 고른다. 작품에 고정된 판을 먼저 표시한다.
        foreach (var group in options.Items.GroupBy(item => item.Template.Id))
        {
            var item = group.FirstOrDefault(c => c.Template == status.Template)
                ?? group.FirstOrDefault(c => c.Problem == null) ?? group.First();
            var template = item.Template;
            bool selected = status.Template == template;
            bool standard = template.Id == PlayerTemplate.BuiltIn;
            var details = new StackPanel { Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
            string name = standard ? "정통 비주얼 노벨" : template.Id;
            details.Children.Add(Trim(Look.Label(name, 18, Look.Text, FontWeight.Bold)));
            details.Children.Add(Look.Label(standard ? "대사와 선택지로 진행하는 이야기" : "작품에 연결한 외부 Player",
                Look.BodySize, Look.Soft));
            string feature = item.Problem ?? PlayerDialog.Features(template);
            var info = Look.Label(feature, Look.Detail, item.Problem == null ? Look.Dim : Look.TodoText);
            info.TextWrapping = TextWrapping.Wrap;
            details.Children.Add(info);
            var action = Look.Paint(new Button
            {
                Content = selected ? "선택됨  ·  상세 설정" : item.Problem == null ? "선택 설정" : "연결 확인",
                VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(14, 8)
            }, ButtonKind.Outline);
            AutomationProperties.SetName(action, name + " · " + action.Content);
            action.Click += (_, _) => OpenPlayers(project, template);
            var body = new Grid { ColumnDefinitions = new(_narrow ? "128,16,*,12,Auto" : "260,24,*,20,Auto") };
            Grid.SetColumn(details, 2);
            Grid.SetColumn(action, 4);
            action.Margin = new Thickness(0, 0, 16, 0);
            details.Margin = new Thickness(0, 14);
            body.Children.Add(new Landscape(standard) { MinHeight = _narrow ? 100 : 136, ClipToBounds = true });
            body.Children.Add(details);
            body.Children.Add(action);
            cards.Children.Add(new Border
            {
                Background = Look.Tile, BorderBrush = selected ? Gold : Look.TileLine,
                BorderThickness = new Thickness(selected ? 2 : 1), CornerRadius = new CornerRadius(10),
                ClipToBounds = true, Child = body
            });
        }
        if (status is { Template: null, Problem: null })
            cards.Children.Add(Look.Label("외부 Player 선택됨 · 일반 재생만 가능", Look.BodySize, Look.Soft));
        if (cards.Children.Count > 0) section.Children.Add(cards);
        section.Children.Add(GameCommand(bench));
        return section;
    }

    // 템플릿 식별용 풍경. 사용자 원고와 개별 게임의 그림을 읽지 않는다.
    private sealed class Landscape(bool day) : Control
    {
        public override void Render(DrawingContext context)
        {
            double w = Bounds.Width, h = Bounds.Height;
            if (w <= 0 || h <= 0) return;
            var sky = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse(day ? "#495488" : "#161D46"), 0),
                    new GradientStop(Color.Parse(day ? "#F79672" : "#796BAA"), .52),
                    new GradientStop(Color.Parse(day ? "#FFD989" : "#E68FA1"), .8)
                }
            };
            context.FillRectangle(sky, new Rect(0, 0, w, h));
            void Dot(double x, double y, double r, string color) =>
                context.DrawEllipse(Look.Brush(color), null, new Point(x*w, y*h), r, r);
            for (int i = 1; i <= 18; i++) Dot(i*37%97/100.0, i*13%39/100.0, i%3 == 0 ? 1.1 : .6, "#FFE9C9");
            Dot(.68, .43, h*.20, "#34FFF9BE");
            Dot(.68, .43, h*.15, day ? "#FFF1B8" : "#DFF4FF");
            using var scale = context.PushTransform(Matrix.CreateScale(w/260, h/136));
            void Layer(string color, string path) => context.DrawGeometry(Look.Brush(color), null, Geometry.Parse(path));
            Layer(day ? "#BE6171" : "#575384", "M0,55 L30,68 66,49 92,70 135,52 161,76 202,63 224,75 260,55 V136 H0 Z");
            Layer(day ? "#893F61" : "#423A6B", "M0,77 Q44,47 110,84 T260,65 V136 H0 Z");
            Layer("#392D50", "M0,87 L41,79 41,63 45,63 48,48 51,63 55,63 55,82 64,82 64,71 Q64,63 76,55 Q88,63 88,71 L88,81 96,81 96,69 102,69 102,88 Q173,103 260,80 V136 H0 Z");
            for (int i = 0; i < 6; i++) Dot((45+i*8)/260.0, .55+i%2*.04, 1.4, "#FFD46E");
            Layer("#211E37", "M0,105 Q55,88 126,110 T260,88 V136 H0 Z");
            Layer("#161629", "M0,114 Q84,138 180,104 Q220,88 260,103 V136 H0 Z");
        }
    }
}
#endif
