using System;
using System.IO;

namespace TimeTrack.Services;

/// <summary>
/// Resolves portable data paths next to the executable. No %APPDATA% usage.
/// </summary>
public static class AppPaths
{
    public static string BaseDirectory { get; } = ResolveBaseDirectory();

    public static string DatabasePath { get; } = Path.Combine(BaseDirectory, "timetrack.db");
    public static string LogsDirectory { get; } = Path.Combine(BaseDirectory, "logs");
    public static string DefaultBackupsDirectory { get; } = Path.Combine(BaseDirectory, "backups");

    public static string ExecutablePath { get; } = ResolveExecutablePath();

    private static string ResolveBaseDirectory()
    {
        // AppContext.BaseDirectory is the app's own folder in both `dotnet run`
        // and published single-file scenarios. Environment.ProcessPath points at
        // the host (e.g. C:\Program Files\dotnet\dotnet.exe) during `dotnet run`,
        // so it is not safe to use as the data directory.
        return AppContext.BaseDirectory.TrimEnd('\\', '/');
    }

    private static string ResolveExecutablePath()
    {
        // For the Start-with-Windows registry entry we want *our* exe, not the host.
        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe) &&
            string.Equals(Path.GetFileNameWithoutExtension(exe), "TimeTrack", StringComparison.OrdinalIgnoreCase))
        {
            return exe;
        }
        return Path.Combine(BaseDirectory, "TimeTrack.exe");
    }

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(BaseDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
