using System;
using System.Linq;
using Avalonia.Controls;

namespace TimeTrack.Views;

/// <summary>
/// Filter/selector pair for a tag <see cref="AutoCompleteBox"/> whose text is a comma-separated
/// tag list ("billable, review"). Only the tag after the last comma is completed; tags already
/// typed earlier in the list are not offered again.
/// Use with FilterMode="Custom".
/// </summary>
public static class TagCompletion
{
    public static AutoCompleteFilterPredicate<string?> Filter { get; } = (search, item) =>
    {
        if (string.IsNullOrEmpty(item)) return false;
        var (prefix, current) = Split(search);
        if (current.Length == 0) return false;
        if (!item.Contains(current, StringComparison.OrdinalIgnoreCase)) return false;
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
}
