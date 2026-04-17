using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TimeTrack.ViewModels;

namespace TimeTrack.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        this.EnableEscapeToClose();
    }

    private async void OnBrowseBackupFolder(object? sender, RoutedEventArgs e)
    {
        try
        {
            var result = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Choose backup folder",
                AllowMultiple = false,
            });
            if (result.Count > 0 && DataContext is SettingsViewModel vm)
            {
                var path = result[0].TryGetLocalPath();
                if (!string.IsNullOrEmpty(path)) vm.BackupFolder = path!;
            }
        }
        catch { /* ignore */ }
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e) => Close();
}
