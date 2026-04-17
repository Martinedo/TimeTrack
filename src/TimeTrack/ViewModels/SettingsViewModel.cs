using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly SettingsStore _settings = new();

    [ObservableProperty] private string _backupFolder = string.Empty;
    [ObservableProperty] private int _backupRetention;
    [ObservableProperty] private int _idleThresholdMinutes;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _closeToTray;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public SettingsViewModel()
    {
        _settings.Load();
        BackupFolder = _settings.BackupFolder;
        BackupRetention = _settings.BackupRetention;
        IdleThresholdMinutes = _settings.IdleThresholdMinutes;
        StartWithWindows = StartupService.IsEnabled();
        CloseToTray = _settings.CloseToTray;
    }

    [RelayCommand]
    private void Save()
    {
        _settings.BackupFolder = BackupFolder;
        _settings.BackupRetention = BackupRetention;
        _settings.IdleThresholdMinutes = IdleThresholdMinutes;
        _settings.CloseToTray = CloseToTray;

        StartupService.SetEnabled(StartWithWindows);
        _settings.StartWithWindows = StartWithWindows;

        StatusMessage = "Saved.";
    }

    [RelayCommand]
    private void BackupNow()
    {
        var svc = new BackupService(_settings);
        var path = svc.BackupNow();
        StatusMessage = path != null
            ? $"Backup written: {path}"
            : $"Backup failed: {svc.LastError}";
    }
}
