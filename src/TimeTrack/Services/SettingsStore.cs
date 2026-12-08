using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TimeTrack.Data;
using TimeTrack.Models;

namespace TimeTrack.Services;

/// <summary>
/// Thin wrapper around the key/value Settings table. Loads all keys into memory on startup
/// and writes through immediately on change.
/// </summary>
public class SettingsStore
{
    public const string KeyBackupFolder = "backup.folder";
    public const string KeyBackupRetention = "backup.retention";
    public const string KeyIdleThresholdMinutes = "idle.thresholdMinutes";
    public const string KeyStartWithWindows = "startup.enabled";
    public const string KeyCloseToTray = "window.closeToTray";
    public const string KeyWindowX = "window.x";
    public const string KeyWindowY = "window.y";
    public const string KeyWindowWidth = "window.width";
    public const string KeyWindowHeight = "window.height";
    public const string KeyWindowMaximized = "window.maximized";

    public const string KeySecondTimerVisible = "timer.second.visible";
    public const string KeySecondTimerEntryId = "timer.second.entryId";

    private readonly Dictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase);

    public void Load()
    {
        using var db = new TimeTrackDb();
        _cache.Clear();
        foreach (var s in db.Settings.AsEnumerable())
            _cache[s.Key] = s.Value;
    }

    public string? GetString(string key) => _cache.TryGetValue(key, out var v) ? v : null;

    public string GetString(string key, string fallback) => GetString(key) ?? fallback;

    public int GetInt(string key, int fallback)
    {
        var v = GetString(key);
        return v != null && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : fallback;
    }

    public double GetDouble(string key, double fallback)
    {
        var v = GetString(key);
        return v != null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : fallback;
    }

    public bool GetBool(string key, bool fallback)
    {
        var v = GetString(key);
        return v != null && bool.TryParse(v, out var b) ? b : fallback;
    }

    public void Set(string key, string value)
    {
        _cache[key] = value;
        using var db = new TimeTrackDb();
        var row = db.Settings.FirstOrDefault(s => s.Key == key);
        if (row == null)
            db.Settings.Add(new Setting { Key = key, Value = value });
        else
            row.Value = value;
        db.SaveChanges();
    }

    public void Set(string key, int value) => Set(key, value.ToString(CultureInfo.InvariantCulture));
    public void Set(string key, double value) => Set(key, value.ToString("G", CultureInfo.InvariantCulture));
    public void Set(string key, bool value) => Set(key, value.ToString());

    // Typed helpers for common settings.

    public string BackupFolder
    {
        get => GetString(KeyBackupFolder, AppPaths.DefaultBackupsDirectory);
        set => Set(KeyBackupFolder, value);
    }

    public int BackupRetention
    {
        get => GetInt(KeyBackupRetention, 48);
        set => Set(KeyBackupRetention, value);
    }

    public int IdleThresholdMinutes
    {
        get => GetInt(KeyIdleThresholdMinutes, 5);
        set => Set(KeyIdleThresholdMinutes, value);
    }

    public bool StartWithWindows
    {
        get => GetBool(KeyStartWithWindows, false);
        set => Set(KeyStartWithWindows, value);
    }

    public bool ShowSecondTimer
    {
        get => GetBool(KeySecondTimerVisible, false);
        set => Set(KeySecondTimerVisible, value);
    }

    public bool CloseToTray
    {
        get => GetBool(KeyCloseToTray, true);
        set => Set(KeyCloseToTray, value);
    }
}
