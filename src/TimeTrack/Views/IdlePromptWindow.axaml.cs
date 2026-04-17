using Avalonia.Controls;
using Avalonia.Interactivity;
using TimeTrack.ViewModels;

namespace TimeTrack.Views;

public partial class IdlePromptWindow : Window
{
    public IdlePromptWindow()
    {
        InitializeComponent();
        this.EnableEscapeToClose();
    }

    private void OnDiscard(object? sender, RoutedEventArgs e) => Close(IdleDecision.DiscardIdle);
    private void OnDiscardAndContinue(object? sender, RoutedEventArgs e) => Close(IdleDecision.DiscardAndContinue);
    private void OnKeep(object? sender, RoutedEventArgs e) => Close(IdleDecision.KeepIdle);
}
