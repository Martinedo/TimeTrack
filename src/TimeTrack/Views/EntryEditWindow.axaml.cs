using Avalonia.Controls;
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
}
