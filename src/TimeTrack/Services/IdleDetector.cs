using System;
using System.Runtime.InteropServices;

namespace TimeTrack.Services;

/// <summary>
/// Wraps the Windows <c>GetLastInputInfo</c> API so we can ask how long the user has been
/// idle (no keyboard/mouse input). Only meaningful on Windows.
/// </summary>
public static class IdleDetector
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    /// <summary>Idle time since the last input event (kbd+mouse).</summary>
    public static TimeSpan GetIdleTime()
    {
        var lii = new LASTINPUTINFO();
        lii.cbSize = (uint)Marshal.SizeOf(lii);
        if (!GetLastInputInfo(ref lii)) return TimeSpan.Zero;
        var ticks = Environment.TickCount;
        var idleMs = unchecked((uint)ticks - lii.dwTime);
        return TimeSpan.FromMilliseconds(idleMs);
    }
}
