using Avalonia.Controls;
using TimeTrack.ViewModels;

namespace TimeTrack.Views;

public partial class RunningTimerEditWindow : Window
{
    public RunningTimerEditWindow()
    {
        InitializeComponent();
        this.EnableEscapeToClose();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is RunningTimerEditViewModel vm)
                vm.CloseAction = Close;
        };
    }
}
