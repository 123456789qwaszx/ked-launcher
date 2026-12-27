using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Kl.App.Tests;

/// <summary>
/// 화면 없는 UI 검증의 실행 자리 — 형제 툴(ked-motion-tool-characterRig)의 것과 같다.
///
/// <b>왜 Avalonia.Headless.XUnit을 쓰지 않는가</b> — 그 어댑터(12.1.1)는 xunit v3를 끌고 오는데
/// 이 저장소는 xunit 2.9.2다. 어댑터 없이 세션을 직접 몰면 <c>[Fact]</c> 그대로 쓸 수 있다.
///
/// 세션은 프로세스당 하나다. Avalonia는 UI 스레드가 하나뿐이라 테스트마다 새로 만들 수 없다.
/// </summary>
internal static class HeadlessUi
{
    private static readonly Lazy<HeadlessUnitTestSession> SessionHandle =
        new(() => HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder)));

    /// <summary>한 테스트가 UI 스레드를 이보다 오래 잡으면 멈춘 것으로 보고 실패시킨다 — 러너가 통째로 죽는 대신 어느 테스트인지 남긴다.</summary>
    public static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(90);

    /// <summary>UI 스레드에서 본문을 돌리고 끝날 때까지 기다린다.</summary>
    public static void Run(Action body, [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        Task task = SessionHandle.Value.Dispatch(body, CancellationToken.None);

        if (Task.WaitAny(task, Task.Delay(Watchdog)) != 0)
        {
            throw new TimeoutException($"헤드리스 UI 테스트 '{caller}'가 {Watchdog.TotalSeconds}초 안에 끝나지 않았다 — UI 스레드가 멈췄다.");
        }

        task.GetAwaiter().GetResult();
    }

    /// <summary>
    /// UI 스레드 안에서 화면의 비동기 일(받기 · 새로 고침)이 끝날 때까지 디스패처를 돌린다 —
    /// 그 일의 뒷부분이 UI 스레드로 돌아와야 끝나므로, 막고 기다리면 영영 끝나지 않는다.
    /// </summary>
    public static void Pump(Task task)
    {
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);

        while (!task.IsCompleted)
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("화면의 비동기 일이 30초 안에 끝나지 않았다.");
            }

            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }

        Dispatcher.UIThread.RunJobs();
        task.GetAwaiter().GetResult();
    }
}

/// <summary>
/// 헤드리스 앱 진입점. 실제 <see cref="App"/>을 그대로 쓴다 — 테마·리소스가 진짜와 같아야
/// "그려진다"가 의미를 갖는다. 헤드리스에서는 주 창이 뜨지 않고 테스트가 직접 만든다.
/// </summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder
        .Configure<App>()
        .UseSkiaIfRendering()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = !RenderShots.Enabled });
}

/// <summary>
/// 눈으로 볼 장면을 그림 파일로 뽑는 길 — <c>KL_RENDER_DIR</c>이 있을 때만 켜진다(그때는 헤드리스가 Skia로 진짜 그린다).
/// 보통의 테스트 실행에서는 꺼져 있어 아무것도 그리지 않는다.
/// </summary>
internal static class RenderShots
{
    public static string? Directory => Environment.GetEnvironmentVariable("KL_RENDER_DIR") is { Length: > 0 } d ? d : null;

    public static bool Enabled => Directory is not null;

    public static AppBuilder UseSkiaIfRendering(this AppBuilder builder) => Enabled ? builder.WithInterFont().UseSkia() : builder;

    public static void Save(TopLevel window, string name)
    {
        if (Directory is not { } directory)
        {
            return;
        }

        System.IO.Directory.CreateDirectory(directory);
        Dispatcher.UIThread.RunJobs();
        using Bitmap? frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(directory, name + ".png"), new PngBitmapEncoderOptions());
    }
}
