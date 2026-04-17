using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

/// <summary>
/// Adjusts the start time of the currently running timer without stopping it.
/// </summary>
public partial class RunningTimerEditViewModel : ViewModelBase
{
    private readonly TimerService _timer;

    [ObservableProperty] private DateTimeOffset _startDate;
    [ObservableProperty] private TimeSpan _startTime;

    public Action? CloseAction { get; set; }

    public RunningTimerEditViewModel(TimerService timer)
    {
        _timer = timer;
        var startLocal = (_timer.StartedAtUtc ?? DateTime.UtcNow).ToLocalTime();
        StartDate = new DateTimeOffset(startLocal.Date);
        StartTime = startLocal.TimeOfDay;
    }

    [RelayCommand]
    private void Save()
    {
        if (!_timer.IsRunning) { CloseAction?.Invoke(); return; }
        var newStartLocal = DateTime.SpecifyKind(StartDate.LocalDateTime.Date + StartTime, DateTimeKind.Local);
        var newStartUtc = newStartLocal.ToUniversalTime();
        if (newStartUtc > DateTime.UtcNow) newStartUtc = DateTime.UtcNow;
        _timer.SetRunningStart(newStartUtc);
        CloseAction?.Invoke();
    }

    [RelayCommand]
    private void Stop()
    {
        _timer.Stop();
        CloseAction?.Invoke();
    }

    [RelayCommand]
    private void Cancel() => CloseAction?.Invoke();
}
