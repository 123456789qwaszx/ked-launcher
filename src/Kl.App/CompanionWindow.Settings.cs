using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    internal Window BuildToolbarSettings(string modeFile)
    {
        var dialog = new Window
        {
            Title = "도구 모음 설정", Background = Look.Body, Width = 420,
            SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var body = new StackPanel { Margin = new Thickness(22), Spacing = 10 };
        body.Children.Add(Look.Label("런처 시작 방식", 16, Look.Text, FontWeight.Bold));
        body.Children.Add(Look.Label("KedLauncher.exe를 직접 열 때 적용됩니다.", 13, Look.Soft));
        string initial = WorkspaceStart.ReadMode(modeFile);
        string selected = initial;
        void Choice(string mode, string label)
        {
            var button = new RadioButton { Content = label, IsChecked = mode == initial };
            button.IsCheckedChanged += (_, _) => { if (button.IsChecked == true) selected = mode; };
            body.Children.Add(button);
        }
        Choice("game", "시작 시 게임 실행 · 도구 모음 함께 열기");
        Choice("manage", "프로젝트 관리 창과 도구 모음");
        Choice("classic", "큰 런처 창만 열기");
        body.Children.Add(Look.Label("Start-Studio.cmd는 항상 게임 실행을 시도합니다.", 12, Look.Soft));
        body.Children.Add(new Separator());
        body.Children.Add(Look.Label("현재 도구 모음", 16, Look.Text, FontWeight.Bold));
        body.Children.Add(Look.Label("고정과 위치는 이번 실행에만 적용됩니다.", 12, Look.Soft));
        var pin = new ComboBox
        {
            ItemsSource = new[] { "KED 창에서만 고정", "항상 위에 고정", "고정 해제" },
            SelectedIndex = (int)_pin, HorizontalAlignment = HorizontalAlignment.Stretch
        };
        Avalonia.Automation.AutomationProperties.SetName(pin, "도구 모음 고정");
        body.Children.Add(pin);
        var move = new CheckBox { Content = "도구 모음을 화면 위쪽으로 이동" };
        body.Children.Add(move);
        var problem = Look.Label("", 13, Look.TodoText);
        problem.IsVisible = false;
        body.Children.Add(problem);
        var cancel = new Button { Content = "취소", IsCancel = true };
        var save = Look.Paint(new Button { Content = "저장" }, ButtonKind.Primary);
        cancel.Click += (_, _) => dialog.Close();
        save.Click += (_, _) =>
        {
            if (selected != initial)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(modeFile)!);
                    File.WriteAllText(modeFile, selected);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    problem.Text = "시작 방식을 저장할 수 없습니다. 폴더 권한을 확인하세요.";
                    problem.IsVisible = true;
                    return;
                }
            }
            if (pin.SelectedIndex >= 0)
            {
                if (_pin != Pin.Always) _beforeAlways = _pin;
                _pin = (Pin)pin.SelectedIndex;
            }
            if (move.IsChecked == true) PositionBar(true);
            Note(selected == initial ? "도구 모음 설정 적용됨" : "다음 런처 실행부터 시작 방식이 변경됩니다.");
            dialog.Close();
        };
        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8, Children = { cancel, save } });
        dialog.Content = body;
        return dialog;
    }
}
