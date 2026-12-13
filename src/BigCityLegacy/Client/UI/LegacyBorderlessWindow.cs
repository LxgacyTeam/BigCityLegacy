using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

internal static class LegacyBorderlessWindow
{
    private const int Style = -16;
    private const int WindowChrome = 0x00CF0000;
    private const uint FrameChanged = 0x0020;
    private const uint NoActivate = 0x0010;
    private const uint NoOwnerZOrder = 0x0200;
    private const uint KeepPositionSizeAndZOrder = 0x0007;
    private static readonly IntPtr NotTopmost = new IntPtr(-2);
    private static IntPtr window;
    private static int originalChrome;
    private static bool originalBackgroundMode;
    private static bool enabled;
    private static int applyFrames;
    internal static bool Supported => Application.platform == RuntimePlatform.WindowsPlayer;
    internal static bool Active => enabled;

    internal static void Apply(int width, int height)
    {
        if (!enabled)
        {
            originalBackgroundMode = Application.runInBackground;
            enabled = true;
        }
        Application.runInBackground = true;
        if (Screen.fullScreenMode != FullScreenMode.Windowed)
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
        // Unity applies the display mode at the end of the frame.
        applyFrames = 60;
    }

    internal static void Tick()
    {
        if (!enabled || applyFrames <= 0) return;
        applyFrames--;
        if (Screen.fullScreenMode != FullScreenMode.Windowed) return;

        if (window == IntPtr.Zero || !IsWindow(window))
        {
            window = FindGameWindow();
            if (window == IntPtr.Zero) return;
            originalChrome = GetWindowLong(window, Style) & WindowChrome;
        }

        var monitor = MonitorFromWindow(window, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return;
        int style = GetWindowLong(window, Style);
        SetWindowLong(window, Style, style & ~WindowChrome);
        var bounds = info.Monitor;
        if (SetWindowPos(window, NotTopmost, bounds.Left, bounds.Top, bounds.Right - bounds.Left,
                bounds.Bottom - bounds.Top, FrameChanged | NoActivate | NoOwnerZOrder))
            applyFrames = 0;
    }

    internal static void Restore()
    {
        if (!enabled) return;
        enabled = false;
        applyFrames = 0;
        Application.runInBackground = originalBackgroundMode;
        if (window != IntPtr.Zero && IsWindow(window))
        {
            int style = GetWindowLong(window, Style);
            SetWindowLong(window, Style, (style & ~WindowChrome) | originalChrome);
            SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
                KeepPositionSizeAndZOrder | FrameChanged | NoActivate | NoOwnerZOrder);
        }
        window = IntPtr.Zero;
    }

    private static IntPtr FindGameWindow()
    {
        uint pid;
        using (var process = Process.GetCurrentProcess()) pid = (uint)process.Id;
        IntPtr found = IntPtr.Zero;
        var className = new StringBuilder(64);
        EnumWindows((handle, _) =>
        {
            GetWindowThreadProcessId(handle, out uint windowPid);
            if (windowPid != pid || !IsWindowVisible(handle)) return true;
            className.Length = 0;
            GetClassName(handle, className, className.Capacity);
            if (!string.Equals(className.ToString(), "UnityWndClass", StringComparison.Ordinal)) return true;
            found = handle;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        internal int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        internal int Size;
        internal Rect Monitor, Work;
        internal uint Flags;
    }

    private delegate bool WindowVisitor(IntPtr handle, IntPtr arg);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor, IntPtr arg);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr handle);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr handle, StringBuilder name, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowLong(IntPtr handle, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowLong(IntPtr handle, int index, int value);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr handle, IntPtr insertAfter,
        int x, int y, int width, int height, uint flags);
}
