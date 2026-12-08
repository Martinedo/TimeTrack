using System;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.EntityFrameworkCore;
using TimeTrack.Data;
using TimeTrack.Services;
using TimeTrack.ViewModels;
using TimeTrack.Views;

namespace TimeTrack;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;
    private MainWindow? _mainWindow;
    private MainWindowViewModel? _mainVm;
    private TrayIcon? _trayIcon;
    private readonly WindowIcon _idleIcon = LoadIcon("timetrack.ico");
    private readonly WindowIcon _runningIcon = LoadIcon("timetrack-running.ico");

    private static WindowIcon LoadIcon(string file) =>
        new(AssetLoader.Open(new Uri($"avares://TimeTrack/Assets/{file}")));

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        TimePickerAutoCommit.Register();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Enforce single instance. If another instance already holds the mutex, exit.
            _singleInstanceMutex = new Mutex(initiallyOwned: true, name: "Global\\TimeTrack.SingleInstance", out var created);
            if (!created)
            {
                // TODO: signal existing instance to focus its window. For now just exit.
                desktop.Shutdown();
                return;
            }

            AppPaths.EnsureDirectories();

            // Apply migrations so a fresh copy "just works".
            try
            {
                using var db = new TimeTrackDb();
                db.Database.Migrate();
                EnsureSeedData(db);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Database migration failed: " + ex);
            }

            _mainVm = new MainWindowViewModel();
            _mainWindow = new MainWindow { DataContext = _mainVm };
            desktop.MainWindow = _mainWindow;

            SetupTrayIcon(desktop);

            desktop.ShutdownRequested += (_, _) =>
            {
                _mainVm?.OnShutdown();
                _singleInstanceMutex?.ReleaseMutex();
                _singleInstanceMutex?.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void EnsureSeedData(TimeTrackDb db)
    {
        if (db.Clients.Any()) return;

        var defaultClient = new Models.Client { Name = "General" };
        db.Clients.Add(defaultClient);
        db.SaveChanges();

        var defaultProject = new Models.Project
        {
            Name = "General",
            Color = "#4A9EFF",
            ClientId = defaultClient.Id,
        };
        db.Projects.Add(defaultProject);
        db.SaveChanges();
    }

    private void SetupTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _trayIcon = new TrayIcon
        {
            Icon = _idleIcon,
            ToolTipText = "TimeTrack",
            IsVisible = true,
        };
        UpdateTrayState();
        if (_mainVm != null)
        {
            foreach (var slot in new[] { _mainVm.MainTimer, _mainVm.SecondTimer })
            {
                slot.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName is nameof(TimerSlotViewModel.IsRunning)
                                       or nameof(TimerSlotViewModel.TimerText))
                        UpdateTrayState();
                };
            }
        }

        var showHide = new NativeMenuItem("Show / Hide");
        showHide.Click += (_, _) => ToggleMainWindow();
        var quit = new NativeMenuItem("Quit");
        quit.Click += (_, _) => QuitApp(desktop);
        var toggleTimer = new NativeMenuItem("Start / Stop timer");
        toggleTimer.Click += (_, _) => Dispatcher.UIThread.Post(() => _mainVm?.MainTimer.StartStopCommand.Execute(null));

        var menu = new NativeMenu();
        menu.Add(showHide);
        menu.Add(toggleTimer);
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(quit);
        _trayIcon.Menu = menu;

        _trayIcon.Clicked += (_, _) => ToggleMainWindow();
    }

    /// <summary>Green icon + elapsed time in the tooltip while a timer runs.</summary>
    private void UpdateTrayState()
    {
        if (_trayIcon == null || _mainVm == null) return;
        var times = new[] { _mainVm.MainTimer, _mainVm.SecondTimer }
            .Where(s => s.IsRunning)
            .Select(s => s.TimerText)
            .ToList();
        var running = times.Count > 0;
        var icon = running ? _runningIcon : _idleIcon;
        if (!ReferenceEquals(_trayIcon.Icon, icon)) _trayIcon.Icon = icon;
        _trayIcon.ToolTipText = running ? $"TimeTrack – running {string.Join(" + ", times)}" : "TimeTrack – stopped";
    }

    private void ToggleMainWindow()
    {
        if (_mainWindow == null) return;
        if (_mainWindow.IsVisible)
            _mainWindow.Hide();
        else
        {
            _mainWindow.Show();
            _mainWindow.WindowState = WindowState.Normal;
            _mainWindow.Activate();
        }
    }

    private void QuitApp(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _mainVm?.OnShutdown();
        if (_trayIcon != null) _trayIcon.IsVisible = false;
        _mainWindow?.ForceClose();
        desktop.Shutdown();
    }
}
