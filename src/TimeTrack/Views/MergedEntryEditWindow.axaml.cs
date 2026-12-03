using Avalonia.Controls;
using TimeTrack.Services;
using TimeTrack.ViewModels;

namespace TimeTrack.Views;

public partial class MergedEntryEditWindow : Window
{
    public MergedEntryEditWindow()
    {
        InitializeComponent();
        this.EnableEscapeToClose();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MergedEntryEditViewModel vm)
                vm.CloseAction = Close;
        };
    }

    private void OnSuggestionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is AutoCompleteBox { SelectedItem: AutocompleteSuggestion s } && DataContext is MergedEntryEditViewModel vm)
            vm.ApplySuggestion(s);
    }
}
