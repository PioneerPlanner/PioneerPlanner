using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal static class MainWindowPlacement
{
    private const uint NearestMonitor = 2;
    private const uint RestoreToMaximized = 2;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const uint ShowMaximized = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        internal int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { internal int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePlacement
    {
        internal uint Length, Flags, ShowCmd;
        internal NativePoint MinPosition, MaxPosition;
        internal NativeRect NormalPosition;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        internal uint Size;
        internal NativeRect Monitor, Work;
        internal uint Flags;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(IntPtr window, ref NativePlacement placement);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref NativeRect rect, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    private static bool TryMonitor(IntPtr monitor, out MonitorInfo info)
    {
        info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info) &&
            info.Work.Right > info.Work.Left && info.Work.Bottom > info.Work.Top;
    }

    internal static SavedWindowPlacement? Capture(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return null;
        var placement = new NativePlacement { Length = (uint)Marshal.SizeOf<NativePlacement>() };
        if (!GetWindowPlacement(handle, ref placement) || !TryMonitor(MonitorFromWindow(handle, NearestMonitor), out var monitor))
            return null;
        // MainWindow is a normal top-level window: WINDOWPLACEMENT uses workspace
        // coordinates, whereas SetWindowPos and monitor bounds use screen coordinates.
        var rect = placement.NormalPosition;
        if (window.WindowState == WindowState.Normal && GetWindowRect(handle, out var actual))
            rect = actual;
        else
        {
            int dx = monitor.Work.Left - monitor.Monitor.Left;
            int dy = monitor.Work.Top - monitor.Monitor.Top;
            rect.Left += dx; rect.Right += dx;
            rect.Top += dy; rect.Bottom += dy;
        }
        var value = new SavedWindowPlacement(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top,
            placement.ShowCmd == ShowMaximized || window.WindowState == WindowState.Maximized ||
            (window.WindowState == WindowState.Minimized && (placement.Flags & RestoreToMaximized) != 0));
        return value.IsValid ? value : null;
    }

    internal static bool Restore(Window window, SavedWindowPlacement? value)
    {
        if (value?.IsValid != true) return false;
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return false;
        var rect = new NativeRect { Left = value.X, Top = value.Y, Right = value.X + value.Width, Bottom = value.Y + value.Height };
        if (!TryMonitor(MonitorFromRect(ref rect, NearestMonitor), out var monitor)) return false;
        var fit = value.Fit(monitor.Work.Left, monitor.Work.Top, monitor.Work.Right, monitor.Work.Bottom);
        // Keep the restored normal rectangle before maximizing. A minimized state is never restored.
        if (!SetWindowPos(handle, IntPtr.Zero, fit.X, fit.Y, fit.Width, fit.Height, NoZOrder | NoActivate)) return false;
        if (value.Maximized) window.WindowState = WindowState.Maximized;
        return true;
    }
}
