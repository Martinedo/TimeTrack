using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Models;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

public enum DateRangePreset
{
    Today,
    Last7Days,
    ThisMonth,
    LastMonth,
    Custom,
}

public static class DateRangePresetNames
{
    public static string Format(DateRangePreset p) => p switch
    {
        DateRangePreset.Today => "Today",
        DateRangePreset.Last7Days => "Last 7 days",
        DateRangePreset.ThisMonth => "This month",
        DateRangePreset.LastMonth => "Last month",
        DateRangePreset.Custom => "Custom",
        _ => p.ToString(),
    };
}

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly AppServices _services;
    private readonly DispatcherTimer _tick;
    private readonly DispatcherTimer _backupTimer;

    public MainWindowViewModel() : this(new AppServices()) { }

    public MainWindowViewModel(AppServices services)
    {
        _services = services;

        // Load settings and running-timer state, then cached lookups.
        _services.Settings.Load();
        _services.Timer.Load();
        _services.SecondTimer.Load();

        MainTimer = new TimerSlotViewModel(this, _services.Timer);
        SecondTimer = new TimerSlotViewModel(this, _services.SecondTimer);

        ReloadLookups();
        foreach (var slot in Slots)
        {
            slot.RestoreFromTimer();
            slot.Timer.EntryCommitted += _ => RefreshEntries();
        }

        // A second timer that is still running must never be hidden.
        _showSecondTimer = _services.Settings.ShowSecondTimer || SecondTimer.IsRunning;

        _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => OnTick();
        _tick.Start();

        _backupTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _backupTimer.Tick += (_, _) => OnBackupTick();
        _backupTimer.Start();

        _lastBackupAttempt = DateTime.UtcNow;

        RefreshEntries();
    }

    // --- Top bar state ---

    public TimerSlotViewModel MainTimer { get; }
    public TimerSlotViewModel SecondTimer { get; }
    private TimerSlotViewModel[] Slots => new[] { MainTimer, SecondTimer };

    [ObservableProperty] private bool _showSecondTimer;

    public ObservableCollection<Project> AllProjects { get; } = new();
    public ObservableCollection<Client> AllClients { get; } = new();

    public ObservableCollection<AutocompleteSuggestion> Suggestions { get; } = new();
    public ObservableCollection<string> TagSuggestions { get; } = new();

    /// <summary>The project flagged as default (falls back to the first active project).</summary>
    public Project? DefaultProject => AllProjects.FirstOrDefault(p => p.IsDefault) ?? AllProjects.FirstOrDefault();

    // --- Summary strip / filters ---

    [ObservableProperty] private Client? _filterClient;
    [ObservableProperty] private Project? _filterProject;
    [ObservableProperty] private DateRangePreset _dateRange = DateRangePreset.Today;
    [ObservableProperty] private DateTimeOffset? _customFrom;
    [ObservableProperty] private DateTimeOffset? _customTo;
    [ObservableProperty] private string _totalLabel = "TODAY TOTAL";
    [ObservableProperty] private string _totalText = "00:00:00";
    [ObservableProperty] private string _filterContext = string.Empty;
    [ObservableProperty] private bool _hasFilterContext;
    [ObservableProperty] private string _backupStatus = string.Empty;

    public ObservableCollection<Client> FilterClients { get; } = new();
    public ObservableCollection<Project> FilterProjects { get; } = new();

    public DateRangePreset[] DateRangePresets { get; } = new[]
    {
        DateRangePreset.Today,
        DateRangePreset.Last7Days,
        DateRangePreset.ThisMonth,
        DateRangePreset.LastMonth,
        DateRangePreset.Custom,
    };

    // --- Entry list ---

    public ObservableCollection<DayGroupViewModel> DayGroups { get; } = new();

    // --- Auto-backup bookkeeping ---

    private DateTime _lastBackupAttempt;

    // --- Events for the view to subscribe to (e.g. open secondary windows, show dialogs) ---

    public event Action? RequestOpenClientsProjects;
    public event Action? RequestOpenSettings;
    public event Action<IdlePromptContext>? RequestIdlePrompt;
    public event Action<EntryRowViewModel>? RequestEditEntry;
    public event Action<EntryRowViewModel>? RequestEditMergedEntry;
    public event Action<EntryRowViewModel, SegmentViewModel>? RequestEditSegment;
    public event Action<TimerService>? RequestEditRunningTimer;
    public event Func<System.Threading.Tasks.Task<string?>>? RequestPickCsvFile;
    public event Action<string>? RequestShowMessage;
    public event Action<string>? RequestShowError;

    public AppServices Services => _services;

    // Track idle state so we only prompt once per idle run.
    private bool _idlePromptShown;
    private DateTime? _idleStartedUtc;

    // -------------------------------------------------------------------

    private void ReloadLookups()
    {
        var clients = EntryRepository.LoadAllClients(includeArchived: false);
        var projects = EntryRepository.LoadAllProjects(includeArchived: false);

        // Remember the selections before the project list (and with it the combo boxes) is cleared.
        foreach (var slot in Slots) slot.BeginProjectReload();

        AllClients.Clear();
        foreach (var c in clients) AllClients.Add(c);

        AllProjects.Clear();
        foreach (var p in projects) AllProjects.Add(p);

        // Filter dropdowns also get an "All" entry modelled as null (handled in XAML).
        FilterClients.Clear();
        foreach (var c in clients) FilterClients.Add(c);
        FilterProjects.Clear();
        foreach (var p in projects) FilterProjects.Add(p);

        ReloadSuggestions();

        foreach (var slot in Slots) slot.EndProjectReload();
    }

    public void ReloadSuggestions()
    {
        var list = EntryRepository.LoadSuggestions();
        Suggestions.Clear();
        foreach (var s in list) Suggestions.Add(s);
        TagSuggestions.Clear();
        foreach (var t in EntryRepository.LoadDistinctTags()) TagSuggestions.Add(t);
    }

    private void OnTick()
    {
        var anyRunning = false;
        foreach (var slot in Slots)
        {
            if (!slot.Timer.IsRunning) continue;
            anyRunning = true;
            slot.Tick();
        }

        if (anyRunning)
        {
            CheckIdle();
        }
        else
        {
            _idlePromptShown = false;
            _idleStartedUtc = null;
        }
    }

    private void CheckIdle()
    {
        if (_idlePromptShown) return;
        var threshold = TimeSpan.FromMinutes(Math.Max(1, _services.Settings.IdleThresholdMinutes));
        var idle = IdleDetector.GetIdleTime();
        if (idle >= threshold)
        {
            if (_idleStartedUtc == null)
                _idleStartedUtc = DateTime.UtcNow - idle;
            var ctx = new IdlePromptContext
            {
                IdleStartedUtc = _idleStartedUtc!.Value,
                IdleDuration = idle,
            };
            _idlePromptShown = true;
            RequestIdlePrompt?.Invoke(ctx);
        }
        else
        {
            _idleStartedUtc = null;
        }
    }

    /// <summary>Idle time applies to the person, so the decision covers every running timer.</summary>
    public void ApplyIdleDecision(IdlePromptContext ctx, IdleDecision decision)
    {
        if (decision != IdleDecision.KeepIdle)
        {
            foreach (var slot in Slots)
            {
                var t = slot.Timer;
                if (!t.IsRunning) continue;
                var (ticket, description, tag, projectId) = (t.TicketNumber, t.Description, t.Tag, t.ProjectId ?? 0);
                t.Stop(ctx.IdleStartedUtc);
                if (decision == IdleDecision.DiscardAndContinue)
                    t.Start(ticket, description, projectId, tag);
            }
        }
        _idlePromptShown = false;
        _idleStartedUtc = null;
    }

    private void OnBackupTick()
    {
        // Run once per hour; check every minute so we don't sleep through the window.
        if ((DateTime.UtcNow - _lastBackupAttempt) < TimeSpan.FromHours(1)) return;
        _lastBackupAttempt = DateTime.UtcNow;
        var path = _services.Backup.RunAutoBackup(Slots.Any(s => s.Timer.IsRunning));
        if (path != null)
            BackupStatus = $"Backed up {Path.GetFileName(path)}";
        else if (_services.Backup.LastError != null)
            BackupStatus = "Backup failed: " + _services.Backup.LastError;
    }

    // --- Commands ---

    [RelayCommand]
    private void ReplayRow(EntryRowViewModel row)
    {
        if (row == null) return;

        // With a single row there is nothing to choose: the entry replaces whatever it tracks.
        if (!ShowSecondTimer)
        {
            MainTimer.Replay(row);
            return;
        }

        var ticket = row.TicketNumber.Trim();
        if (ticket.Length > 0 && Slots.Any(s => s.Timer.IsRunning &&
                string.Equals(s.Timer.TicketNumber.Trim(), ticket, StringComparison.OrdinalIgnoreCase)))
        {
            RequestShowError?.Invoke($"Ticket {ticket} is already running.");
            return;
        }

        var target = Slots.FirstOrDefault(s => s.IsEmpty);
        if (target == null)
        {
            RequestShowError?.Invoke("Both timer rows are in use. Stop or clear one of them first.");
            return;
        }
        target.Replay(row);
    }

    [RelayCommand]
    private void DeleteRow(EntryRowViewModel row)
    {
        if (row == null) return;
        foreach (var seg in row.Segments)
            EntryRepository.DeleteEntry(seg.EntryId);
        _services.Backup.NoteChange();
        RefreshEntries();
    }

    [RelayCommand]
    private void DeleteSegment(SegmentViewModel seg)
    {
        if (seg == null) return;
        EntryRepository.DeleteEntry(seg.EntryId);
        _services.Backup.NoteChange();
        RefreshEntries();
    }

    [RelayCommand]
    private void EditRow(EntryRowViewModel row)
    {
        if (row == null) return;
        if (row.Count > 1) RequestEditMergedEntry?.Invoke(row);
        else RequestEditEntry?.Invoke(row);
    }

    [RelayCommand]
    private void EditSegment(SegmentViewModel seg)
    {
        if (seg == null) return;
        var row = DayGroups.SelectMany(g => g.Rows).FirstOrDefault(r => r.Segments.Contains(seg));
        if (row == null) return;
        RequestEditSegment?.Invoke(row, seg);
    }

    [RelayCommand]
    private void ClearClientFilter() => FilterClient = null;

    [RelayCommand]
    private void ClearProjectFilter() => FilterProject = null;

    public void EditRunningTimer(TimerService timer)
    {
        if (timer.IsRunning) RequestEditRunningTimer?.Invoke(timer);
    }

    [RelayCommand]
    private void OpenClientsProjects()
    {
        RequestOpenClientsProjects?.Invoke();
    }

    [RelayCommand]
    private void OpenSettings()
    {
        RequestOpenSettings?.Invoke();
    }

    [RelayCommand]
    private void RefreshNow()
    {
        ReloadLookups();
        RefreshEntries();
    }

    [RelayCommand]
    private async System.Threading.Tasks.Task ImportCsvAsync()
    {
        if (RequestPickCsvFile == null) return;
        var path = await RequestPickCsvFile.Invoke();
        if (string.IsNullOrEmpty(path)) return;
        var importer = new CsvImportService();
        var result = importer.Import(path!);
        ReloadLookups();
        RefreshEntries();
        _services.Backup.NoteChange();
        var summary = $"Imported {result.Imported}, skipped {result.Skipped}. " +
                      $"Clients created: {result.ClientsCreated}, projects created: {result.ProjectsCreated}.";
        if (result.Errors.Count > 0)
            summary += "\n\nFirst issues:\n" + string.Join('\n', result.Errors.GetRange(0, Math.Min(result.Errors.Count, 10)));
        BackupStatus = $"Imported {result.Imported} entries";
        RequestShowMessage?.Invoke(summary);
    }

    [RelayCommand]
    private void ExportCsv()
    {
        var (fromUtc, toUtc) = GetFilteredRangeUtc();
        var rows = EntryRepository.LoadEntriesInRange(fromUtc, toUtc)
            .Where(e => e.EndTimeUtc != null)
            .Where(e => MatchesFilter(e))
            .OrderBy(e => e.StartTimeUtc)
            .ToList();

        var folder = _services.Settings.BackupFolder;
        if (string.IsNullOrWhiteSpace(folder)) folder = AppPaths.BaseDirectory;
        try { Directory.CreateDirectory(folder); } catch { folder = AppPaths.BaseDirectory; }

        var file = Path.Combine(folder, $"timetrack_export_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.csv");
        var sb = new StringBuilder();
        sb.AppendLine("start_local,end_local,duration_seconds,client,project,ticket,description,tag");
        foreach (var e in rows)
        {
            var sl = e.StartTimeUtc.ToLocal();
            var el = e.EndTimeUtc!.Value.ToLocal();
            var client = e.Project?.Client?.Name ?? string.Empty;
            var project = e.Project?.Name ?? string.Empty;
            sb.Append(sl.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',');
            sb.Append(el.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',');
            sb.Append(e.DurationSeconds.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(CsvEscape(client)).Append(',');
            sb.Append(CsvEscape(project)).Append(',');
            sb.Append(CsvEscape(e.TicketNumber)).Append(',');
            sb.Append(CsvEscape(e.Description)).Append(',');
            sb.Append(CsvEscape(e.Tag));
            sb.AppendLine();
        }
        File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
        BackupStatus = "Exported " + Path.GetFileName(file);
    }

    private static string CsvEscape(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var needsQuote = s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r');
        if (!needsQuote) return s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }

    // --- Filter change handlers (generated by ObservableProperty) ---

    partial void OnFilterClientChanged(Client? value) => RefreshEntries();
    partial void OnFilterProjectChanged(Project? value) => RefreshEntries();
    partial void OnDateRangeChanged(DateRangePreset value) => RefreshEntries();
    partial void OnCustomFromChanged(DateTimeOffset? value) { if (DateRange == DateRangePreset.Custom) RefreshEntries(); }
    partial void OnCustomToChanged(DateTimeOffset? value) { if (DateRange == DateRangePreset.Custom) RefreshEntries(); }

    // Hiding the second timer stops (and saves) it, so nothing keeps running out of sight.
    partial void OnShowSecondTimerChanged(bool value)
    {
        _services.Settings.ShowSecondTimer = value;
        if (!value && SecondTimer.IsRunning) SecondTimer.Stop();
    }

    // -------------------------------------------------------------------

    public (DateTime fromUtc, DateTime toUtc) GetFilteredRangeUtc()
    {
        var now = DateTime.Now;
        DateTime fromLocal, toLocal;
        switch (DateRange)
        {
            case DateRangePreset.Today:
                fromLocal = now.Date;
                toLocal = fromLocal.AddDays(1);
                break;
            case DateRangePreset.Last7Days:
                {
                    toLocal = now.Date.AddDays(1);
                    fromLocal = toLocal.AddDays(-7);
                    break;
                }
            case DateRangePreset.ThisMonth:
                fromLocal = new DateTime(now.Year, now.Month, 1);
                toLocal = fromLocal.AddMonths(1);
                break;
            case DateRangePreset.LastMonth:
                {
                    var first = new DateTime(now.Year, now.Month, 1);
                    fromLocal = first.AddMonths(-1);
                    toLocal = first;
                    break;
                }
            case DateRangePreset.Custom:
                fromLocal = (CustomFrom?.LocalDateTime.Date) ?? now.Date;
                toLocal = ((CustomTo?.LocalDateTime.Date) ?? now.Date).AddDays(1);
                break;
            default:
                fromLocal = now.Date;
                toLocal = fromLocal.AddDays(1);
                break;
        }

        var fromUtc = DateTime.SpecifyKind(fromLocal, DateTimeKind.Local).ToUniversalTime();
        var toUtc = DateTime.SpecifyKind(toLocal, DateTimeKind.Local).ToUniversalTime();
        return (fromUtc, toUtc);
    }

    private bool MatchesFilter(TimeEntry e)
    {
        if (FilterProject != null && e.ProjectId != FilterProject.Id) return false;
        if (FilterClient != null && e.Project?.ClientId != FilterClient.Id) return false;
        return true;
    }

    public void RefreshEntries()
    {
        var (fromUtc, toUtc) = GetFilteredRangeUtc();
        var raw = EntryRepository.LoadEntriesInRange(fromUtc, toUtc);

        // Convert raw entries to local segments, clipped to the filter window and split across
        // local midnight. The running entry (no end yet) is left out until it is stopped.
        var segments = new List<(DateTime StartLocal, DateTime EndLocal, TimeEntry Entry)>();
        foreach (var e in raw)
        {
            if (e.EndTimeUtc is not { } end) continue;
            if (!MatchesFilter(e)) continue;
            var start = e.StartTimeUtc;
            if (end < start) end = start;
            // Clip to window
            if (end <= fromUtc) continue;
            if (start >= toUtc) continue;
            var clippedStart = start < fromUtc ? fromUtc : start;
            var clippedEnd = end > toUtc ? toUtc : end;

            var localStart = clippedStart.ToLocalTime();
            var localEnd = clippedEnd.ToLocalTime();

            // Split at every local midnight between localStart and localEnd.
            var cursor = localStart;
            while (cursor < localEnd)
            {
                var nextMidnight = cursor.Date.AddDays(1);
                var segEnd = nextMidnight < localEnd ? nextMidnight : localEnd;
                segments.Add((cursor, segEnd, e));
                cursor = segEnd;
            }
        }

        // Group segments by local date, then by (ticket, description, projectId).
        var grouped = segments
            .GroupBy(s => s.StartLocal.Date)
            .OrderByDescending(g => g.Key)
            .Select(dayGroup =>
            {
                var rows = dayGroup
                    .GroupBy(s => new
                    {
                        Ticket = s.Entry.TicketNumber ?? string.Empty,
                        Desc = s.Entry.Description ?? string.Empty,
                        Tag = s.Entry.Tag ?? string.Empty,
                        s.Entry.ProjectId,
                    })
                    .Select(rg =>
                    {
                        var first = rg.First().Entry;
                        var segVms = rg
                            .OrderBy(x => x.StartLocal)
                            .Select(x => new SegmentViewModel(x.Entry.Id, x.StartLocal, x.EndLocal))
                            .ToList();
                        return new EntryRowViewModel(
                            rg.Key.Ticket,
                            rg.Key.Desc,
                            rg.Key.Tag,
                            rg.Key.ProjectId,
                            first.Project?.Name ?? "(no project)",
                            first.Project?.Color ?? "#888888",
                            first.Project?.Client?.Name ?? string.Empty,
                            segVms);
                    })
                    .OrderByDescending(r => r.Segments.Max(s => s.StartLocal))
                    .ToList();
                return new DayGroupViewModel(dayGroup.Key, rows);
            })
            .ToList();

        DayGroups.Clear();
        foreach (var g in grouped) DayGroups.Add(g);

        // Compute total for summary strip.
        var total = TimeSpan.Zero;
        foreach (var g in grouped) foreach (var r in g.Rows) total += r.Total;
        TotalText = TimeMath.FormatHms(total);

        var isFiltered = FilterClient != null || FilterProject != null || DateRange != DateRangePreset.Today;
        TotalLabel = isFiltered ? "FILTERED TOTAL" : "TODAY TOTAL";

        // Human-friendly summary of the active filter context.
        var parts = new List<string>();
        if (FilterClient != null) parts.Add("Client: " + FilterClient.Name);
        if (FilterProject != null) parts.Add("Project: " + FilterProject.Name);
        parts.Add("Range: " + DateRangePresetNames.Format(DateRange));
        HasFilterContext = FilterClient != null || FilterProject != null;
        FilterContext = HasFilterContext ? string.Join("  ·  ", parts) : string.Empty;
    }

    // Called by the view when it needs to shut things down cleanly.
    public void OnShutdown()
    {
        _tick.Stop();
        _backupTimer.Stop();
    }
}

public enum IdleDecision
{
    DiscardIdle,
    DiscardAndContinue,
    KeepIdle,
}

public class IdlePromptContext
{
    public DateTime IdleStartedUtc { get; set; }
    public TimeSpan IdleDuration { get; set; }
}
