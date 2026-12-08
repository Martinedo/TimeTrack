using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TimeTrack.Services;
using TimeTrack.ViewModels;

namespace TimeTrack.Views;

public partial class MainWindow : Window
{
    private bool _reallyClose;
    private bool _handlersAttached;

    public MainWindow()
    {
        InitializeComponent();

        Opened += OnOpened;
        Closing += OnClosing;
        PositionChanged += OnPositionChanged;
        PropertyChanged += OnPropertyChanged;
    }

    private MainWindowViewModel? Vm => DataContext as MainWindowViewModel;

    private void OnOpened(object? sender, EventArgs e)
    {
        // Opened fires on every Show() (e.g. restoring from the tray), so wire the
        // view-model events only once; otherwise each dialog opens N times.
        if (!_handlersAttached && DataContext is MainWindowViewModel vm)
        {
            _handlersAttached = true;
            vm.RequestOpenClientsProjects += async () =>
            {
                await new ClientsProjectsWindow { DataContext = new ClientsProjectsViewModel() }.ShowDialog(this);
                vm.RefreshNowCommand.Execute(null);
            };
            vm.RequestOpenSettings += () => new SettingsWindow { DataContext = new SettingsViewModel() }.ShowDialog(this);
            vm.RequestEditEntry += async row =>
            {
                await new EntryEditWindow { DataContext = new EntryEditViewModel(row) }.ShowDialog(this);
                vm.RefreshEntries();
            };
            vm.RequestEditMergedEntry += async row =>
            {
                await new MergedEntryEditWindow { DataContext = new MergedEntryEditViewModel(row) }.ShowDialog(this);
                vm.RefreshEntries();
            };
            vm.RequestEditSegment += async (row, seg) =>
            {
                await new EntryEditWindow { DataContext = new EntryEditViewModel(row, seg) }.ShowDialog(this);
                vm.RefreshEntries();
            };
            vm.RequestEditRunningTimer += async () =>
            {
                var dlg = new RunningTimerEditWindow { DataContext = new RunningTimerEditViewModel(vm.Services.Timer) };
                await dlg.ShowDialog(this);
                vm.RefreshEntries();
            };
            vm.RequestPickCsvFile += async () =>
            {
                try
                {
                    var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    {
                        Title = "Import Toggl CSV",
                        AllowMultiple = false,
                        FileTypeFilter = new[]
                        {
                            new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } },
                            FilePickerFileTypes.All,
                        },
                    });
                    if (files.Count == 0) return null;
                    return files[0].TryGetLocalPath();
                }
                catch { return null; }
            };
            vm.RequestShowMessage += async msg =>
            {
                await new MessageWindow { DataContext = msg }.ShowDialog(this);
            };
            vm.RequestIdlePrompt += async ctx =>
            {
                var dlg = new IdlePromptWindow { DataContext = new IdlePromptViewModel(ctx) };
                var decision = await dlg.ShowDialog<IdleDecision?>(this);
                if (decision.HasValue) vm.ApplyIdleDecision(ctx, decision.Value);
            };
        }
        RestoreWindowState();
    }

    private void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ClientSizeProperty || e.Property == WindowStateProperty)
            SaveWindowState();
    }

    private void OnPositionChanged(object? sender, PixelPointEventArgs e)
    {
        SaveWindowState();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_reallyClose) return;
        if (DataContext is not MainWindowViewModel vm) return;

        var settings = new SettingsStore();
        settings.Load();
        if (settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
        }
        else
        {
            vm.OnShutdown();
        }
    }

    public void ForceClose()
    {
        _reallyClose = true;
        Close();
    }

    private void SaveWindowState()
    {
        if (DataContext == null) return;
        try
        {
            var settings = new SettingsStore();
            settings.Load();
            settings.Set(SettingsStore.KeyWindowMaximized, WindowState == WindowState.Maximized);
            if (WindowState == WindowState.Normal)
            {
                settings.Set(SettingsStore.KeyWindowX, Position.X);
                settings.Set(SettingsStore.KeyWindowY, Position.Y);
                settings.Set(SettingsStore.KeyWindowWidth, (int)ClientSize.Width);
                settings.Set(SettingsStore.KeyWindowHeight, (int)ClientSize.Height);
            }
        }
        catch { /* ignore */ }
    }

    private void RestoreWindowState()
    {
        try
        {
            var settings = new SettingsStore();
            settings.Load();
            var w = settings.GetInt(SettingsStore.KeyWindowWidth, 0);
            var h = settings.GetInt(SettingsStore.KeyWindowHeight, 0);
            var x = settings.GetInt(SettingsStore.KeyWindowX, int.MinValue);
            var y = settings.GetInt(SettingsStore.KeyWindowY, int.MinValue);
            var maxed = settings.GetBool(SettingsStore.KeyWindowMaximized, false);

            if (w > 300 && h > 200)
            {
                Width = w;
                Height = h;
            }
            if (x != int.MinValue && y != int.MinValue)
            {
                var pos = new PixelPoint(x, y);
                if (IsOnScreen(pos))
                    Position = pos;
                else
                    WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            if (maxed) WindowState = WindowState.Maximized;
        }
        catch { /* ignore */ }
    }

    private bool IsOnScreen(PixelPoint pos)
    {
        foreach (var screen in Screens.All)
        {
            var b = screen.Bounds;
            if (pos.X >= b.X - 50 && pos.Y >= b.Y - 50 &&
                pos.X <= b.X + b.Width - 50 && pos.Y <= b.Y + b.Height - 50)
                return true;
        }
        return false;
    }

    // --- Row interactions ---

    private static EntryRowViewModel? RowFor(object? sender)
    {
        if (sender is Control c)
        {
            var ctx = c.DataContext;
            if (ctx is EntryRowViewModel row) return row;
        }
        return null;
    }

    private static SegmentViewModel? SegmentFor(object? sender)
    {
        if (sender is Control c && c.DataContext is SegmentViewModel seg) return seg;
        return null;
    }

    private void OnCountBadgeClick(object? sender, RoutedEventArgs e)
    {
        if (RowFor(sender) is { } row) row.IsExpanded = !row.IsExpanded;
        e.Handled = true;
    }

    private void OnRowTapped(object? sender, TappedEventArgs e)
    {
        // Ignore taps that came from buttons inside the row (they handle themselves).
        if (e.Source is Control src && IsInsideButton(src)) return;
        if (RowFor(sender) is { } row) Vm?.EditRowCommand.Execute(row);
    }

    private static bool IsInsideButton(Control src)
    {
        Control? c = src;
        while (c != null)
        {
            if (c is Button) return true;
            c = c.Parent as Control;
        }
        return false;
    }

    private void OnPlayRow(object? sender, RoutedEventArgs e)
    {
        if (RowFor(sender) is { } row) Vm?.ReplayRowCommand.Execute(row);
        e.Handled = true;
    }

    // Click on the ticket # or description copies it and flashes a "Copied" badge.
    // An empty value isn't handled, so the tap falls through to the row (opens the editor).
    private async void OnCopyTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Panel panel || RowFor(sender) is not { } row) return;
        var text = panel.Tag as string == "ticket" ? row.TicketNumber : row.Description;
        if (string.IsNullOrEmpty(text)) return;
        e.Handled = true;

        if (!await CopyAsync(text)) return;
        var badge = panel.Children.OfType<Border>().FirstOrDefault(b => b.Classes.Contains("copiedBadge"));
        if (badge == null) return;
        badge.Classes.Set("show", true);
        await System.Threading.Tasks.Task.Delay(900);
        badge.Classes.Set("show", false);
    }

    private async System.Threading.Tasks.Task<bool> CopyAsync(string text)
    {
        var cb = Clipboard;
        if (cb == null) return false;
        try { await cb.SetTextAsync(text); return true; }
        catch { return false; }
    }

    private void OnDeleteSegment(object? sender, RoutedEventArgs e)
    {
        if (SegmentFor(sender) is { } seg) Vm?.DeleteSegmentCommand.Execute(seg);
        e.Handled = true;
    }

    private void OnSegmentTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control src && IsInsideButton(src)) return;
        if (SegmentFor(sender) is { } seg) Vm?.EditSegmentCommand.Execute(seg);
    }

    private void OnEditRunningTimer(object? sender, RoutedEventArgs e)
    {
        Vm?.EditRunningTimerCommand.Execute(null);
    }

    private void OnTicketSuggestionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is AutoCompleteBox acb && acb.SelectedItem is AutocompleteSuggestion s)
            Vm?.ApplySuggestionCommand.Execute(s);
    }

    private void OnDescriptionSuggestionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is AutoCompleteBox acb && acb.SelectedItem is AutocompleteSuggestion s)
            Vm?.ApplySuggestionCommand.Execute(s);
    }
}
