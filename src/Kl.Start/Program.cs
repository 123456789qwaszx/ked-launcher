using System.Diagnostics;
using System.Runtime.InteropServices;
using Kl.Core;

internal static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint flags);

    public static int Main()
    {
        try
        {
            using var child = Process.Start(GameStart.Prepare(AppContext.BaseDirectory));
            if (child == null) throw new InvalidOperationException("Player를 시작할 수 없습니다.");
            return 0;
        }
        catch (Exception error)
        {
            string message = "압축을 모두 푼 뒤 쓰기 가능한 폴더에서 실행하세요.\n\n" + error.Message;
            if (OperatingSystem.IsWindows()) MessageBoxW(IntPtr.Zero, message, "작품 실행 오류", 16);
            else Console.Error.WriteLine(message);
            return 1;
        }
    }
}
