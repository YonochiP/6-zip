using System.Runtime.InteropServices;

namespace SixZip.Services;

public static class NativeWindow
{
    private static readonly IntPtr HwndTopMost = new(-1);
    private static readonly IntPtr HwndNoTopMost = new(-2);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    public static void SetTopMost(IntPtr windowHandle, bool topMost)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return;
        }

        SetWindowPos(
            windowHandle,
            topMost ? HwndTopMost : HwndNoTopMost,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    public static double GetDpiScale(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return 1.0;
        }

        var dpi = GetDpiForWindow(windowHandle);
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }
}
