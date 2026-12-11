using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Models;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

/// <summary>
/// One timer row in the top bar: its input fields and the <see cref="TimerService"/> behind them.
/// </summary>
public partial class TimerSlotViewModel : ViewModelBase
{
    private readonly MainWindowViewModel _main;

    /// <summary>
    /// True while the fields are being filled programmatically (startup restore, lookup reload).
    /// Suppresses the "edit the running entry live" handlers, which would otherwise write
    /// half-restored values back to the running entry.
    /// </summary>
    private bool _syncingFields;

    private int? _projectIdBeforeReload;

    public TimerSlotViewModel(MainWindowViewModel main, TimerService timer)
    {
        _main = main;
        Timer = timer;
        Timer.Changed += OnTimerChanged;
    }

    public TimerService Timer { get; }

    [ObservableProperty] private string _ticketNumber = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private string _tag = string.Empty;
    [ObservableProperty] private Project? _selectedProject;
    [ObservableProperty] private string _timerText = "00:00:00";
    [ObservableProperty] private bool _isRunning;

    public ObservableCollection<Project> AllProjects => _main.AllProjects;
    public ObservableCollection<AutocompleteSuggestion> Suggestions => _main.Suggestions;
    public ObservableCollection<string> TagSuggestions => _main.TagSuggestions;

    /// <summary>Not running and nothing typed in, so an entry can be put here without losing anything.</summary>
    public bool IsEmpty => !Timer.IsRunning
                           && string.IsNullOrWhiteSpace(TicketNumber)
                           && string.IsNullOrWhiteSpace(Description)
                           && string.IsNullOrWhiteSpace(Tag);

    public void RestoreFromTimer()
    {
        if (!Timer.IsRunning) return;
        _syncingFields = true;
        try
        {
            TicketNumber = Timer.TicketNumber;
            Description = Timer.Description;
            Tag = Timer.Tag;
            if (Timer.ProjectId is int pid && AllProjects.FirstOrDefault(p => p.Id == pid) is { } running)
                SelectedProject = running;
        }
        finally { _syncingFields = false; }
        IsRunning = true;
        TimerText = TimeMath.FormatHms(Timer.Elapsed);
    }

    public void BeginProjectReload()
    {
        _projectIdBeforeReload = SelectedProject?.Id;
        _syncingFields = true;
    }

    /// <summary>Lookups are fresh instances, so re-pick the selection by id, else the default project.</summary>
    public void EndProjectReload()
    {
        try
        {
            SelectedProject = AllProjects.FirstOrDefault(p => p.Id == _projectIdBeforeReload) ?? _main.DefaultProject;
        }
        finally { _syncingFields = false; }
    }

    public void Tick()
    {
        Timer.SplitAtLocalMidnightIfNeeded();
        TimerText = TimeMath.FormatHms(Timer.Elapsed);
    }

    /// <summary>Stop the running entry and clear the fields for the next one.</summary>
    public void Stop()
    {
        Timer.Stop();
        TicketNumber = string.Empty;
        Description = string.Empty;
        Tag = string.Empty;
        SelectedProject = _main.DefaultProject;
        _main.Services.Backup.NoteChange();
        _main.ReloadSuggestions();
        _main.RefreshEntries();
    }

    private void Start()
    {
        if (SelectedProject == null) return;
        Timer.Start(TicketNumber, Description, SelectedProject.Id, Tag);
        _main.Services.Backup.NoteChange();
        _main.RefreshEntries();
    }

    /// <summary>Restart a past entry on this timer, stopping whatever it is tracking now.</summary>
    public void Replay(EntryRowViewModel row)
    {
        // Stop first, so the new values aren't written into the entry that is being stopped.
        if (Timer.IsRunning) Timer.Stop();
        Tag = row.Tag;
        TicketNumber = row.TicketNumber;
        Description = row.Description;
        if (AllProjects.FirstOrDefault(x => x.Id == row.ProjectId) is { } p) SelectedProject = p;
        Start();
    }

    [RelayCommand]
    private void StartStop()
    {
        if (Timer.IsRunning) Stop();
        else Start();
    }

    [RelayCommand]
    private void ApplySuggestion(AutocompleteSuggestion? s)
    {
        if (s == null) return;
        Tag = s.Tag;
        TicketNumber = s.TicketNumber;
        Description = s.Description;
        if (AllProjects.FirstOrDefault(x => x.Id == s.ProjectId) is { } p) SelectedProject = p;
        if (!Timer.IsRunning) Start();
    }

    [RelayCommand]
    private void EditRunningTimer() => _main.EditRunningTimer(Timer);

    private void OnTimerChanged()
    {
        IsRunning = Timer.IsRunning;
        if (!IsRunning) TimerText = "00:00:00";
    }

    // If the user edits the fields while the timer is running, update the running entry live.
    partial void OnTicketNumberChanged(string value) => UpdateRunning();
    partial void OnDescriptionChanged(string value) => UpdateRunning();
    partial void OnTagChanged(string value) => UpdateRunning();
    partial void OnSelectedProjectChanged(Project? value) => UpdateRunning();

    private void UpdateRunning()
    {
        if (!_syncingFields && Timer.IsRunning && SelectedProject != null)
            Timer.UpdateRunning(TicketNumber, Description, SelectedProject.Id, Tag);
    }
}
