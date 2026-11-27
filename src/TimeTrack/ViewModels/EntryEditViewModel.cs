using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Models;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

public partial class EntryEditViewModel : ViewModelBase
{
    [ObservableProperty] private string _ticketNumber = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private string _tag = string.Empty;
    [ObservableProperty] private Project? _selectedProject;
    [ObservableProperty] private ProjectPickItem? _selectedProjectItem;
    [ObservableProperty] private DateTimeOffset _startDate;
    [ObservableProperty] private TimeSpan _startTime;
    [ObservableProperty] private DateTimeOffset _endDate;
    [ObservableProperty] private TimeSpan _endTime;

    public ObservableCollection<ProjectPickItem> ProjectItems { get; } = new();

    public Action? CloseAction { get; set; }

    private readonly int _entryId;

    public EntryEditViewModel(EntryRowViewModel row) : this(row, row.Segments.First()) { }

    public EntryEditViewModel(EntryRowViewModel row, SegmentViewModel segment)
    {
        foreach (var item in ProjectPickItem.Build(EntryRepository.LoadAllProjects()))
            ProjectItems.Add(item);

        TicketNumber = row.TicketNumber;
        Description = row.Description;
        Tag = row.Tag;
        var current = ProjectItems.FirstOrDefault(i => !i.IsHeader && i.Project?.Id == row.ProjectId);
        SelectedProjectItem = current;
        SelectedProject = current?.Project;

        _entryId = segment.EntryId;
        var startLocal = segment.StartLocal;
        var endLocal = segment.EndLocal;
        StartDate = new DateTimeOffset(startLocal.Date);
        StartTime = startLocal.TimeOfDay;
        EndDate = new DateTimeOffset(endLocal.Date);
        EndTime = endLocal.TimeOfDay;
    }

    partial void OnSelectedProjectItemChanged(ProjectPickItem? value)
    {
        if (value == null) { SelectedProject = null; return; }
        if (value.IsHeader)
        {
            // Re-snap to the previously selected project (can't select a header).
            SelectedProjectItem = ProjectItems.FirstOrDefault(i => !i.IsHeader && i.Project?.Id == SelectedProject?.Id);
            return;
        }
        SelectedProject = value.Project;
    }

    [RelayCommand]
    private void Save()
    {
        if (SelectedProject == null) return;
        var startLocal = DateTime.SpecifyKind(StartDate.LocalDateTime.Date + StartTime, DateTimeKind.Local);
        var endLocal = DateTime.SpecifyKind(EndDate.LocalDateTime.Date + EndTime, DateTimeKind.Local);
        EntryRepository.UpdateEntry(_entryId, TicketNumber, Description, SelectedProject.Id, Tag,
            startLocal.ToUniversalTime(), endLocal.ToUniversalTime());
        CloseAction?.Invoke();
    }

    [RelayCommand]
    private void Delete()
    {
        EntryRepository.DeleteEntry(_entryId);
        CloseAction?.Invoke();
    }

    [RelayCommand]
    private void Cancel() => CloseAction?.Invoke();
}
