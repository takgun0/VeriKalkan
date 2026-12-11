using System.Runtime.InteropServices;
using System.Text;

namespace VeriKalkan.Core.Usage;

/// <summary>Masaüstünde görünen üst düzey pencereleri olan uygulamaları bulur.</summary>
public sealed class WindowedApps(IProcessResolver resolver) : IWindowedApps
{
    private const int DwmwaCloaked = 14;

    public bool HasVisibleWindow(string key)
    {
        var found = false;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || GetWindowTextLength(hwnd) == 0 || IsCloaked(hwnd))
                return true;
            GetWindowThreadProcessId(hwnd, out var pid);
            if (resolver.Resolve((int)pid)?.Key == key)
            {
                found = true;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>Askıya alınmış Store uygulamalarının pencereleri "görünür" ama gizlenmiş olur.</summary>
    private static bool IsCloaked(IntPtr hwnd) =>
        DwmGetWindowAttribute(hwnd, DwmwaCloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0;

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
}
