using System;
using System.Linq;
using TimeTrack.Data;
using TimeTrack.Models;

namespace TimeTrack.Services;

/// <summary>
/// Owns one running time entry. There are two instances (main and second timer); the id of the
/// second timer's entry is kept in the settings so each recovers its own entry after a restart.
/// Call <see cref="Load"/> on startup to recover any in-flight running entry.
/// </summary>
public class TimerService
{
    private readonly SettingsStore _settings;
    private readonly bool _isSecond;

    public TimerService(SettingsStore settings, bool isSecond = false)
    {
        _settings = settings;
        _isSecond = isSecond;
    }

    /// <summary>The database id of the currently running entry, or null.</summary>
    public int? RunningEntryId { get; private set; }

    public DateTime? StartedAtUtc { get; private set; }
    public string TicketNumber { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Tag { get; private set; } = string.Empty;
    public int? ProjectId { get; private set; }

    /// <summary>Raised whenever the running state or its editable fields change.</summary>
    public event Action? Changed;

    /// <summary>Raised whenever a completed time entry has been persisted (id argument).</summary>
    public event Action<int>? EntryCommitted;

    public bool IsRunning => RunningEntryId.HasValue;

    public TimeSpan Elapsed => StartedAtUtc is { } s ? DateTime.UtcNow - s : TimeSpan.Zero;

    /// <summary>Recover any running entry persisted from a previous session.</summary>
    public void Load()
    {
        using var db = new TimeTrackDb();
        var secondId = _settings.GetInt(SettingsStore.KeySecondTimerEntryId, 0);
        var running = db.TimeEntries
            .Where(e => e.EndTimeUtc == null && (e.Id == secondId) == _isSecond)
            .OrderByDescending(e => e.StartTimeUtc)
            .FirstOrDefault();
        if (running != null)
        {
            RunningEntryId = running.Id;
            StartedAtUtc = DateTime.SpecifyKind(running.StartTimeUtc, DateTimeKind.Utc);
            TicketNumber = running.TicketNumber ?? string.Empty;
            Description = running.Description ?? string.Empty;
            Tag = running.Tag ?? string.Empty;
            ProjectId = running.ProjectId;
            Changed?.Invoke();
        }
    }

    public void Start(string ticket, string description, int projectId, string tag = "")
    {
        if (IsRunning) return;
        var now = DateTime.UtcNow;
        using var db = new TimeTrackDb();
        var entry = new TimeEntry
        {
            TicketNumber = ticket ?? string.Empty,
            Description = description ?? string.Empty,
            Tag = tag ?? string.Empty,
            ProjectId = projectId,
            StartTimeUtc = now,
            EndTimeUtc = null,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.TimeEntries.Add(entry);
        db.SaveChanges();

        SetRunningEntryId(entry.Id);
        StartedAtUtc = now;
        TicketNumber = entry.TicketNumber;
        Description = entry.Description;
        Tag = entry.Tag;
        ProjectId = entry.ProjectId;
        Changed?.Invoke();
    }

    /// <summary>Stop and persist the end time. Optionally override the end time (used by idle-discard).</summary>
    public void Stop(DateTime? endTimeUtc = null)
    {
        if (RunningEntryId is not int id) return;
        var now = endTimeUtc ?? DateTime.UtcNow;
        using var db = new TimeTrackDb();
        var entry = db.TimeEntries.FirstOrDefault(e => e.Id == id);
        if (entry != null)
        {
            if (now < entry.StartTimeUtc) now = entry.StartTimeUtc;
            entry.EndTimeUtc = now;
            entry.UpdatedAtUtc = DateTime.UtcNow;
            db.SaveChanges();
        }
        var committedId = RunningEntryId.Value;
        SetRunningEntryId(null);
        StartedAtUtc = null;
        TicketNumber = string.Empty;
        Description = string.Empty;
        Tag = string.Empty;
        ProjectId = null;
        Changed?.Invoke();
        EntryCommitted?.Invoke(committedId);
    }

    private void SetRunningEntryId(int? id)
    {
        RunningEntryId = id;
        if (_isSecond) _settings.Set(SettingsStore.KeySecondTimerEntryId, id ?? 0);
    }

    /// <summary>Adjust the start time of the running entry in place.</summary>
    public void SetRunningStart(DateTime newStartUtc)
    {
        if (RunningEntryId is not int id) return;
        if (newStartUtc > DateTime.UtcNow) newStartUtc = DateTime.UtcNow;
        using var db = new TimeTrackDb();
        var entry = db.TimeEntries.FirstOrDefault(e => e.Id == id);
        if (entry == null) return;
        entry.StartTimeUtc = newStartUtc;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        db.SaveChanges();
        StartedAtUtc = DateTime.SpecifyKind(newStartUtc, DateTimeKind.Utc);
        Changed?.Invoke();
    }

    /// <summary>Update the editable fields of the running entry in place, without stopping.</summary>
    public void UpdateRunning(string ticket, string description, int projectId, string tag)
    {
        if (RunningEntryId is not int id) return;
        using var db = new TimeTrackDb();
        var entry = db.TimeEntries.FirstOrDefault(e => e.Id == id);
        if (entry == null) return;
        entry.TicketNumber = ticket ?? string.Empty;
        entry.Description = description ?? string.Empty;
        entry.Tag = tag ?? string.Empty;
        entry.ProjectId = projectId;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        db.SaveChanges();

        TicketNumber = entry.TicketNumber;
        Description = entry.Description;
        Tag = entry.Tag;
        ProjectId = entry.ProjectId;
        Changed?.Invoke();
    }

    /// <summary>
    /// Splits the currently running entry at local midnight: stops the current entry at the
    /// previous midnight and starts a fresh one at the same moment. Called by the tick loop
    /// when a running timer crosses local midnight.
    /// </summary>
    public void SplitAtLocalMidnightIfNeeded()
    {
        if (RunningEntryId is not int id || StartedAtUtc is not DateTime started) return;

        var startedLocal = started.ToLocalTime();
        var nextMidnightUtc = TimeMath.NextLocalMidnightUtc(startedLocal);
        if (DateTime.UtcNow < nextMidnightUtc) return;

        using var db = new TimeTrackDb();
        var entry = db.TimeEntries.FirstOrDefault(e => e.Id == id);
        if (entry == null) return;

        entry.EndTimeUtc = nextMidnightUtc;
        entry.UpdatedAtUtc = DateTime.UtcNow;

        var next = new TimeEntry
        {
            TicketNumber = entry.TicketNumber,
            Description = entry.Description,
            Tag = entry.Tag,
            ProjectId = entry.ProjectId,
            StartTimeUtc = nextMidnightUtc,
            EndTimeUtc = null,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow,
        };
        db.TimeEntries.Add(next);
        db.SaveChanges();

        SetRunningEntryId(next.Id);
        StartedAtUtc = nextMidnightUtc;
        Changed?.Invoke();
        EntryCommitted?.Invoke(entry.Id);
    }
}
