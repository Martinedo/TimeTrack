using Avalonia.Controls;

namespace TimeTrack.Views;

public partial class ClientsProjectsWindow : Window
{
    public ClientsProjectsWindow()
    {
        InitializeComponent();
        this.EnableEscapeToClose();
    }

    private void OnCloseClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();
}
