using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

public partial class EntryEditViewModel : EntryFieldsEditViewModel
{
    [ObservableProperty] private DateTimeOffset _startDate;
    [ObservableProperty] private TimeSpan _startTime;
    [ObservableProperty] private DateTimeOffset _endDate;
    [ObservableProperty] private TimeSpan _endTime;

    public Action? CloseAction { get; set; }

    private readonly int _entryId;

    public EntryEditViewModel(EntryRowViewModel row) : this(row, row.Segments.First()) { }

    public EntryEditViewModel(EntryRowViewModel row, SegmentViewModel segment) : base(row)
    {
        _entryId = segment.EntryId;
        var startLocal = segment.StartLocal;
        var endLocal = segment.EndLocal;
        StartDate = new DateTimeOffset(startLocal.Date);
        StartTime = startLocal.TimeOfDay;
        EndDate = new DateTimeOffset(endLocal.Date);
        EndTime = endLocal.TimeOfDay;
    }

    [RelayCommand]
    private void Save()
    {
        if (SelectedProject == null) return;
        var startLocal = DateTime.SpecifyKind(StartDate.LocalDateTime.Date + StartTime, DateTimeKind.Local);
        var endLocal = DateTime.SpecifyKind(EndDate.LocalDateTime.Date + EndTime, DateTimeKind.Local);
        EntryRepository.UpdateEntry(_entryId, TicketNumber ?? string.Empty, Description ?? string.Empty,
            SelectedProject.Id, Tag ?? string.Empty, startLocal.ToUniversalTime(), endLocal.ToUniversalTime());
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
