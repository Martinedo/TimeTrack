using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TimeTrack.Views;

public partial class MessageWindow : Window
{
    public MessageWindow()
    {
        InitializeComponent();
        this.EnableEscapeToClose();
    }

    private void OnOk(object? sender, RoutedEventArgs e) => Close();
}
