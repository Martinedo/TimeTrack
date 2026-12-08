using System;
using System.Collections.Generic;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

/// <summary>
/// A single cumulated row in the entry list (same ticket+description+project on the same day).
/// Holds one or more segments; the display shows the sum and, when expanded, the segments.
/// </summary>
public class EntryRowViewModel : ViewModelBase
{
    public string TicketNumber { get; }
    public string Description { get; }
    public string Tag { get; }
    public int ProjectId { get; }
    public string ProjectName { get; }
    public string ProjectColor { get; }
    public string ClientName { get; }

    /// <summary>Individual segments merged into this row, in time order.</summary>
    public List<SegmentViewModel> Segments { get; }

    public TimeSpan Total { get; }
    public string TotalText => TimeMath.FormatHms(Total);
    public string HoursText => TimeMath.FormatQuarterHours(Total);

    public int Count => Segments.Count;
    public bool ShowCount => Count > 1;

    public bool HasTicket => !string.IsNullOrEmpty(TicketNumber);
    public bool HasTag => !string.IsNullOrEmpty(Tag);
    public bool HasDescription => !string.IsNullOrEmpty(Description);
    public string? DescriptionTip => HasDescription ? Description : null;

    private bool _isExpanded;
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public EntryRowViewModel(
        string ticketNumber,
        string description,
        string tag,
        int projectId,
        string projectName,
        string projectColor,
        string clientName,
        List<SegmentViewModel> segments)
    {
        TicketNumber = ticketNumber;
        Description = description;
        Tag = tag;
        ProjectId = projectId;
        ProjectName = projectName;
        ProjectColor = projectColor;
        ClientName = clientName;
        Segments = segments;

        var total = TimeSpan.Zero;
        foreach (var s in Segments) total += s.Duration;
        Total = total;
    }
}

public class SegmentViewModel
{
    public int EntryId { get; }
    public DateTime StartLocal { get; }
    public DateTime EndLocal { get; }
    public TimeSpan Duration { get; }

    public string RangeText => $"{StartLocal:HH:mm} – {EndLocal:HH:mm}";
    public string DurationText => TimeMath.FormatHms(Duration);

    public SegmentViewModel(int entryId, DateTime startLocal, DateTime endLocal)
    {
        EntryId = entryId;
        StartLocal = startLocal;
        EndLocal = endLocal;
        Duration = endLocal - startLocal;
        if (Duration < TimeSpan.Zero) Duration = TimeSpan.Zero;
    }
}
