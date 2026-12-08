using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace TimeTrack.Views;

/// <summary>
/// Makes every <see cref="TimePicker"/> commit and close its flyout as soon as a minute value is
/// clicked, so the user doesn't have to press the accept (✓) button each time.
/// </summary>
public static class TimePickerAutoCommit
{
    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        InputElement.TappedEvent.AddClassHandler<TimePickerPresenter>(OnPresenterTapped,
            RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private static void OnPresenterTapped(TimePickerPresenter presenter, TappedEventArgs e)
    {
        if (e.Source is not Visual source || !IsInMinuteSelector(source, presenter)) return;

        // Let the selector apply the tapped value first, then press the accept button.
        Dispatcher.UIThread.Post(() =>
        {
            foreach (var v in presenter.GetVisualDescendants())
            {
                if (v is Button { Name: "PART_AcceptButton" } accept)
                {
                    accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return;
                }
            }
        }, DispatcherPriority.Background);
    }

    private static bool IsInMinuteSelector(Visual source, TimePickerPresenter presenter)
    {
        Visual? v = source;
        while (v != null && v != presenter)
        {
            if (v is Control { Name: "PART_MinuteSelector" }) return true;
            v = v.GetVisualParent();
        }
        return false;
    }
}
