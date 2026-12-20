using System.Runtime.InteropServices;
using Kl.Core;

namespace Kl.App;

internal static class WorkspaceWindows
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Bounds rect);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern nint GetLastActivePopup(nint window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int Style(nint window, int field);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, int attribute, out int result, int size);

    internal static Frame? Read(IStartedProcess process)
    {
        if (!OperatingSystem.IsWindows() || process.HasExited) return null;
        var h = process.Handle;
        if (h == 0 ||
            !IsWindowVisible(h) || !IsWindowEnabled(h) || IsIconic(h) || IsZoomed(h) ||
            (Style(h, -16) & 0x00C00000) == 0 || GetLastActivePopup(h) != h || !GetWindowRect(h, out var b))
            return null;
        try { if (DwmGetWindowAttribute(h, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return null; }
        catch (DllNotFoundException) { return null; }
        return new(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top);
    }

    internal static bool Move(IStartedProcess process, Frame frame)
    {
        nint handle = process.Handle;
        return handle != 0 && Read(process) != null && process.Handle == handle &&
            SetWindowPos(handle, 0, frame.X, frame.Y, frame.Width, frame.Height, 0x4014);
    }

    internal static bool Reached(Frame? frame, Frame target) => frame is { } f &&
        Math.Abs(target.X - f.X) < 4 && Math.Abs(target.Y - f.Y) < 4 &&
        Math.Abs(target.Width - f.Width) < 4 && Math.Abs(target.Height - f.Height) < 4;
}
