using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Kl.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // 데스크톱 수명주기일 때만 주 창을 만든다 — 헤드리스 테스트에서는 주 창이 뜨지 않고,
        // 테스트가 직접 MainWindow를 만든다.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args = desktop.Args ?? [];
            string mode = WorkspaceStart.Mode(args);
            if (mode != "classic" &&
                MainWindow.OpenSession(out _) is { } session)
                desktop.MainWindow = new CompanionWindow(session, mode == "manage");
            else desktop.MainWindow = new MainWindow();
            _ = WorkspaceStart.Listen(desktop.MainWindow);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
