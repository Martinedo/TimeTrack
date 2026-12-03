using Avalonia.Controls;
using TimeTrack.Services;
using TimeTrack.ViewModels;

namespace TimeTrack.Views;

public partial class EntryEditWindow : Window
{
    public EntryEditWindow()
    {
        InitializeComponent();
        this.EnableEscapeToClose();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is EntryEditViewModel vm)
                vm.CloseAction = Close;
        };
    }

    private void OnSuggestionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is AutoCompleteBox { SelectedItem: AutocompleteSuggestion s } && DataContext is EntryEditViewModel vm)
            vm.ApplySuggestion(s);
    }
}
