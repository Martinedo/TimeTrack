using System;

namespace TimeTrack.Models;

public class TimeEntry
{
    public int Id { get; set; }

    public string TicketNumber { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>Comma-separated tags (as exported by Toggl), e.g. "billable, review". Empty when none.</summary>
    public string Tag { get; set; } = string.Empty;

    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    /// <summary>UTC ISO-8601.</summary>
    public DateTime StartTimeUtc { get; set; }

    /// <summary>UTC ISO-8601. Null while the timer is running.</summary>
    public DateTime? EndTimeUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public int DurationSeconds =>
        EndTimeUtc is { } end ? (int)Math.Max(0, (end - StartTimeUtc).TotalSeconds) : 0;
}
