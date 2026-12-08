using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace TimeTrack.Views;

/// <summary>
/// Filter/selector pair for a tag <see cref="AutoCompleteBox"/> whose text is a comma-separated
/// tag list ("billable, review"). Only the tag after the last comma is completed; tags already
/// typed earlier in the list are not offered again. An empty current tag matches every tag, so
/// the full list is shown when the box is focused (see <see cref="OpenOnFocusProperty"/>).
/// Use with FilterMode="Custom" and MinimumPrefixLength="0".
/// </summary>
public static class TagCompletion
{
    public static AutoCompleteFilterPredicate<string?> Filter { get; } = (search, item) =>
    {
        if (string.IsNullOrEmpty(item)) return false;
        var (prefix, current) = Split(search);
        if (current.Length > 0 && !item.Contains(current, StringComparison.OrdinalIgnoreCase)) return false;
        var already = prefix.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return !already.Contains(item, StringComparer.OrdinalIgnoreCase);
    };

    public static AutoCompleteSelector<string?> Selector { get; } = (search, item) =>
    {
        var (prefix, _) = Split(search);
        return prefix.Length == 0 ? item ?? string.Empty : prefix + " " + item;
    };

    /// <summary>Splits "a, b, c" into ("a, b,", "c").</summary>
    private static (string Prefix, string Current) Split(string? text)
    {
        text ??= string.Empty;
        var i = text.LastIndexOf(',');
        return i < 0 ? (string.Empty, text.Trim()) : (text[..(i + 1)], text[(i + 1)..].Trim());
    }

    /// <summary>When true, the drop-down opens as soon as the box is focused or clicked.</summary>
    public static readonly AttachedProperty<bool> OpenOnFocusProperty =
        AvaloniaProperty.RegisterAttached<AutoCompleteBox, bool>("OpenOnFocus", typeof(TagCompletion));

    public static bool GetOpenOnFocus(AutoCompleteBox box) => box.GetValue(OpenOnFocusProperty);
    public static void SetOpenOnFocus(AutoCompleteBox box, bool value) => box.SetValue(OpenOnFocusProperty, value);

    static TagCompletion()
    {
        OpenOnFocusProperty.Changed.AddClassHandler<AutoCompleteBox>((box, e) =>
        {
            box.GotFocus -= OnGotFocus;
            box.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
            if (e.NewValue is true)
            {
                box.GotFocus += OnGotFocus;
                box.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased,
                    RoutingStrategies.Bubble, handledEventsToo: true);
            }
        });
    }

    private static void OnGotFocus(object? sender, FocusChangedEventArgs e) => Open(sender);
    private static void OnPointerReleased(object? sender, PointerReleasedEventArgs e) => Open(sender);

    private static void Open(object? sender)
    {
        if (sender is not AutoCompleteBox box) return;
        // Post so the inner TextBox finishes its own focus/pointer handling first.
        Dispatcher.UIThread.Post(() =>
        {
            if (box.IsKeyboardFocusWithin && !box.IsDropDownOpen)
                box.IsDropDownOpen = true;
        });
    }
}
