namespace TimeTrack.Services;

/// <summary>
/// Simple container of long-lived app services. Created once in App startup,
/// handed to view models via constructor, so we stay out of DI frameworks.
/// </summary>
public class AppServices
{
    public SettingsStore Settings { get; }
    public TimerService Timer { get; }
    public BackupService Backup { get; }

    public AppServices()
    {
        Settings = new SettingsStore();
        Timer = new TimerService();
        Backup = new BackupService(Settings);
    }
}
