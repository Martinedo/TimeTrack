using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

/// <summary>
/// Edits the ticket/description/project of a cumulated (merged) row. The edits are applied to every
/// underlying segment so the row stays merged. Times are not editable here — open an individual
/// segment for that.
/// </summary>
public partial class MergedEntryEditViewModel : EntryFieldsEditViewModel
{
    public int SegmentCount { get; }
    public string SegmentCountText => $"Applies to {SegmentCount} merged segments";
    public string TotalText { get; }

    public Action? CloseAction { get; set; }

    private readonly List<int> _entryIds;

    public MergedEntryEditViewModel(EntryRowViewModel row) : base(row)
    {
        _entryIds = row.Segments.Select(s => s.EntryId).Distinct().ToList();
        SegmentCount = _entryIds.Count;
        TotalText = row.TotalText;
    }

    [RelayCommand]
    private void Save()
    {
        if (SelectedProject == null) return;
        foreach (var id in _entryIds)
            EntryRepository.UpdateEntryFields(id, TicketNumber ?? string.Empty,
                Description ?? string.Empty, SelectedProject.Id, Tag ?? string.Empty);
        CloseAction?.Invoke();
    }

    [RelayCommand]
    private void DeleteAll()
    {
        foreach (var id in _entryIds)
            EntryRepository.DeleteEntry(id);
        CloseAction?.Invoke();
    }

    [RelayCommand]
    private void Cancel() => CloseAction?.Invoke();
}
