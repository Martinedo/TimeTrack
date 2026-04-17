using Avalonia.Controls;
using Avalonia.Input;

namespace TimeTrack.Views;

internal static class WindowExtensions
{
    /// <summary>Close the window when the user presses Escape.</summary>
    public static void EnableEscapeToClose(this Window window)
    {
        window.KeyDown += (_, e) =>
        {
            if (!e.Handled && e.Key == Key.Escape)
            {
                window.Close();
                e.Handled = true;
            }
        };
    }
}
