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
        note.TextWrapping = TextWrapping.Wrap;
        bool showing = false;
        void Refresh()
        {
            bool busy = _session!.GameRunning(folder);
            if (button.Content != null && busy == showing) return;
            showing = busy;
            button.Content = busy ? "게임 창 보기" : "게임 실행";
            button.IsEnabled = busy || bench.Play.CanPlay;
            note.Text = busy ? "게임 창 보기는 현재 화면을 유지합니다. 미리보기는 프로젝트를 처음부터 재생합니다."
                : bench.Play.CanPlay ? "게임 실행은 별도 창에서 타이틀을 엽니다. 미리보기는 프로젝트부터 시작합니다."
                : bench.Play.Sub;
        }
        _refreshGame = Refresh;
        Refresh();
        button.Click += (_, _) =>
        {
            if (Remote?.Root == folder) { GameRemote(showing ? folder : null); return; }
            SetStatus(showing ? _session!.ShowGame(folder) : _session!.StartGame(folder).Message);
            Refresh();
        };
        return ActionBar(note, button);
    }
}
#endif
