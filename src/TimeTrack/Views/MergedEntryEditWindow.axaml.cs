using Avalonia.Controls;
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
}
