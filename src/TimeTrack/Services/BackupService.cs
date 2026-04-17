using System;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace TimeTrack.Services;

/// <summary>
/// Hourly + manual SQLite backup using the online backup API.
/// Skips the auto-run when nothing has changed since the last backup.
/// </summary>
public class BackupService
{
    private readonly SettingsStore _settings;

    /// <summary>Last time anything was mutated in the DB (set by callers on save).</summary>
    public DateTime LastChangeUtc { get; private set; } = DateTime.UtcNow;

    public DateTime? LastBackupUtc { get; private set; }

    public string? LastError { get; private set; }

    public BackupService(SettingsStore settings)
    {
        _settings = settings;
    }

    public void NoteChange() => LastChangeUtc = DateTime.UtcNow;

    /// <summary>Returns the path to the created backup file, or null if nothing was copied.</summary>
    public string? RunAutoBackup(bool timerRunning)
    {
        // Only back up when something has changed since the last backup, or a timer is running.
        if (!timerRunning && LastBackupUtc is { } lb && lb >= LastChangeUtc)
            return null;
        return BackupNow();
    }

    public string? BackupNow()
    {
        try
        {
            var folder = _settings.BackupFolder;
            if (string.IsNullOrWhiteSpace(folder))
            {
                LastError = "Backup folder is not configured.";
                return null;
            }
            Directory.CreateDirectory(folder);

            var local = DateTime.Now;
            var name = $"timetrack_{local:yyyy-MM-dd_HH-mm}.db";
            var dest = Path.Combine(folder, name);

            // If a file with this timestamp already exists, add a seconds suffix.
            if (File.Exists(dest))
                dest = Path.Combine(folder, $"timetrack_{local:yyyy-MM-dd_HH-mm-ss}.db");

            using (var src = new SqliteConnection($"Data Source={AppPaths.DatabasePath}"))
            using (var dst = new SqliteConnection($"Data Source={dest}"))
            {
                src.Open();
                dst.Open();
                src.BackupDatabase(dst);
            }

            LastBackupUtc = DateTime.UtcNow;
            LastError = null;
            PruneOldBackups(folder);
            return dest;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return null;
        }
    }

    private void PruneOldBackups(string folder)
    {
        try
        {
            var retention = Math.Max(1, _settings.BackupRetention);
            var files = Directory.EnumerateFiles(folder, "timetrack_*.db")
                .Select(f => new FileInfo(f))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ToList();
            foreach (var old in files.Skip(retention))
            {
                try { old.Delete(); } catch { /* ignore */ }
            }
        }
        catch { /* ignore */ }
    }
}
