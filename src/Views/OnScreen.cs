using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CasualNoMore;

/// <summary>Uma janela aberta no centro de outra pequena, num canto da tela, ficaria com um pedaço para fora: traz tudo para dentro do monitor.</summary>
static class OnScreen
{
    public static void Keep(Window window) => window.Loaded += (_, _) =>
    {
        if (window.Owner is not { } owner) return;
        var handle = new WindowInteropHelper(window).Handle;
        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        const int nearest = 2, noSize = 0x0001, noOrder = 0x0004, noActivate = 0x0010;
        if (!GetWindowRect(handle, out var at) || !GetMonitorInfo(MonitorFromWindow(new WindowInteropHelper(owner).Handle, nearest), ref monitor)) return;
        var (x, y) = (Into(at.Left, at.Right, monitor.Work.Left, monitor.Work.Right), Into(at.Top, at.Bottom, monitor.Work.Top, monitor.Work.Bottom));
        if ((x, y) != (at.Left, at.Top)) SetWindowPos(handle, 0, x, y, 0, 0, noSize | noOrder | noActivate);
    };

    /// <summary>Onde começa um trecho para caber entre os limites. Se for maior do que eles, vale o começo.</summary>
    internal static int Into(int start, int end, int from, int to) => Math.Max(from, Math.Min(start, to - (end - start)));

    [StructLayout(LayoutKind.Sequential)]
    struct Box { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct MonitorInfo { public int Size; public Box Monitor, Work; public int Flags; }

    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window, out Box box);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint window, int flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, int flags);
}
