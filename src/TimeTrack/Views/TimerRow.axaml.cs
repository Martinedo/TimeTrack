using Avalonia.Controls;
using TimeTrack.Services;
using TimeTrack.ViewModels;

namespace TimeTrack.Views;

public partial class TimerRow : UserControl
{
    public TimerRow()
    {
        InitializeComponent();
    }

    private void OnSuggestionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is AutoCompleteBox { SelectedItem: AutocompleteSuggestion s } && DataContext is TimerSlotViewModel vm)
            vm.ApplySuggestionCommand.Execute(s);
    }
}
