using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Models;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

/// <summary>
/// Edits the ticket/description/project of a cumulated (merged) row. The edits are applied to every
/// underlying segment so the row stays merged. Times are not editable here — open an individual
/// segment for that.
/// </summary>
public partial class MergedEntryEditViewModel : ViewModelBase
{
    [ObservableProperty] private string _ticketNumber = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private string _tag = string.Empty;
    [ObservableProperty] private Project? _selectedProject;
    [ObservableProperty] private ProjectPickItem? _selectedProjectItem;

    public ObservableCollection<ProjectPickItem> ProjectItems { get; } = new();
    public int SegmentCount { get; }
    public string SegmentCountText => $"Applies to {SegmentCount} merged segments";
    public string TotalText { get; }

    public Action? CloseAction { get; set; }

    private readonly List<int> _entryIds;

    public MergedEntryEditViewModel(EntryRowViewModel row)
    {
        foreach (var item in ProjectPickItem.Build(EntryRepository.LoadAllProjects()))
            ProjectItems.Add(item);

        TicketNumber = row.TicketNumber;
        Description = row.Description;
        Tag = row.Tag;
        var current = ProjectItems.FirstOrDefault(i => !i.IsHeader && i.Project?.Id == row.ProjectId);
        SelectedProjectItem = current;
        SelectedProject = current?.Project;

        _entryIds = row.Segments.Select(s => s.EntryId).Distinct().ToList();
        SegmentCount = _entryIds.Count;
        TotalText = row.TotalText;
    }

    partial void OnSelectedProjectItemChanged(ProjectPickItem? value)
    {
        if (value == null) { SelectedProject = null; return; }
        if (value.IsHeader)
        {
            SelectedProjectItem = ProjectItems.FirstOrDefault(i => !i.IsHeader && i.Project?.Id == SelectedProject?.Id);
            return;
        }
        SelectedProject = value.Project;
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
