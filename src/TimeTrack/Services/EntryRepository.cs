using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using TimeTrack.Data;
using TimeTrack.Models;

namespace TimeTrack.Services;

/// <summary>
/// Thin read/write helpers for time entries, clients and projects.
/// Each call opens its own DbContext.
/// </summary>
public static class EntryRepository
{
    // --- Clients ---

    public static List<Client> LoadAllClients(bool includeArchived = true)
    {
        using var db = new TimeTrackDb();
        var q = db.Clients.AsNoTracking();
        if (!includeArchived) q = q.Where(c => !c.Archived);
        return q.OrderBy(c => c.Name).ToList();
    }

    public static Client? FindClientByName(string name)
    {
        using var db = new TimeTrackDb();
        return db.Clients.AsNoTracking().FirstOrDefault(c => c.Name == name);
    }

    public static Project? FindProjectByNameAndClient(string name, int clientId)
    {
        using var db = new TimeTrackDb();
        return db.Projects.Include(p => p.Client).AsNoTracking()
            .FirstOrDefault(p => p.Name == name && p.ClientId == clientId);
    }

    public static int AddEntry(string ticket, string description, int projectId,
        DateTime startUtc, DateTime endUtc, string tag = "")
    {
        using var db = new TimeTrackDb();
        var now = DateTime.UtcNow;
        var entry = new Models.TimeEntry
        {
            TicketNumber = ticket ?? string.Empty,
            Description = description ?? string.Empty,
            Tag = tag ?? string.Empty,
            ProjectId = projectId,
            StartTimeUtc = startUtc,
            EndTimeUtc = endUtc,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.TimeEntries.Add(entry);
        db.SaveChanges();
        return entry.Id;
    }

    public static int AddClient(string name)
    {
        using var db = new TimeTrackDb();
        var c = new Client { Name = name };
        db.Clients.Add(c);
        db.SaveChanges();
        return c.Id;
    }

    public static void UpdateClient(int id, string name, bool archived)
    {
        using var db = new TimeTrackDb();
        var c = db.Clients.FirstOrDefault(x => x.Id == id);
        if (c == null) return;
        c.Name = name;
        var archiving = archived && !c.Archived;
        c.Archived = archived;
        if (archiving)
        {
            // Archiving a client archives all of its projects (plan decision).
            foreach (var p in db.Projects.Where(p => p.ClientId == id))
                p.Archived = true;
        }
        db.SaveChanges();
    }

    // --- Projects ---

    public static List<Project> LoadAllProjects(bool includeArchived = true)
    {
        using var db = new TimeTrackDb();
        var q = db.Projects.Include(p => p.Client).AsNoTracking();
        if (!includeArchived) q = q.Where(p => !p.Archived && (p.Client == null || !p.Client.Archived));
        return q.OrderBy(p => p.Name).ToList();
    }

    public static int AddProject(string name, string color, int clientId)
    {
        using var db = new TimeTrackDb();
        var p = new Project { Name = name, Color = color, ClientId = clientId };
        db.Projects.Add(p);
        db.SaveChanges();
        return p.Id;
    }

    public static void UpdateProject(int id, string name, string color, int clientId, bool archived)
    {
        using var db = new TimeTrackDb();
        var p = db.Projects.FirstOrDefault(x => x.Id == id);
        if (p == null) return;
        p.Name = name;
        p.Color = color;
        p.ClientId = clientId;
        p.Archived = archived;
        db.SaveChanges();
    }

    /// <summary>Marks one project as the default for new entries (clears the flag on all others). Pass null to clear.</summary>
    public static void SetDefaultProject(int? projectId)
    {
        using var db = new TimeTrackDb();
        foreach (var p in db.Projects)
            p.IsDefault = projectId.HasValue && p.Id == projectId.Value;
        db.SaveChanges();
    }

    // --- Time entries ---

    /// <summary>
    /// Load raw entries (EndTimeUtc != null) that overlap [startUtc, endUtc).
    /// Also returns the running entry if any.
    /// </summary>
    public static List<TimeEntry> LoadEntriesInRange(DateTime startUtc, DateTime endUtc)
    {
        using var db = new TimeTrackDb();
        return db.TimeEntries
            .Include(e => e.Project)
                .ThenInclude(p => p!.Client)
            .AsNoTracking()
            .Where(e =>
                e.StartTimeUtc < endUtc &&
                (e.EndTimeUtc == null || e.EndTimeUtc > startUtc))
            .OrderByDescending(e => e.StartTimeUtc)
            .ToList();
    }

    public static void UpdateEntryFields(int id, string ticket, string description, int projectId, string tag)
    {
        using var db = new TimeTrackDb();
        var e = db.TimeEntries.FirstOrDefault(x => x.Id == id);
        if (e == null) return;
        e.TicketNumber = ticket ?? string.Empty;
        e.Description = description ?? string.Empty;
        e.Tag = tag ?? string.Empty;
        e.ProjectId = projectId;
        e.UpdatedAtUtc = DateTime.UtcNow;
        db.SaveChanges();
    }

    public static void UpdateEntry(int id, string ticket, string description, int projectId, string tag, DateTime startUtc, DateTime endUtc)
    {
        using var db = new TimeTrackDb();
        var e = db.TimeEntries.FirstOrDefault(x => x.Id == id);
        if (e == null) return;
        e.TicketNumber = ticket ?? string.Empty;
        e.Description = description ?? string.Empty;
        e.Tag = tag ?? string.Empty;
        e.ProjectId = projectId;
        e.StartTimeUtc = startUtc;
        e.EndTimeUtc = endUtc;
        e.UpdatedAtUtc = DateTime.UtcNow;
        db.SaveChanges();
    }

    public static void DeleteEntry(int id)
    {
        using var db = new TimeTrackDb();
        var e = db.TimeEntries.FirstOrDefault(x => x.Id == id);
        if (e == null) return;
        db.TimeEntries.Remove(e);
        db.SaveChanges();
    }

    /// <summary>
    /// Distinct (ticket, description, projectId) triples from past entries, ordered by
    /// last-used desc then frequency desc. Used by the autocomplete.
    /// </summary>
    public static List<AutocompleteSuggestion> LoadSuggestions(int limit = 200)
    {
        using var db = new TimeTrackDb();
        var rows = db.TimeEntries
            .AsNoTracking()
            .Where(e => e.EndTimeUtc != null)
            .GroupBy(e => new { e.TicketNumber, e.Description, e.ProjectId, e.Tag })
            .Select(g => new AutocompleteSuggestion
            {
                TicketNumber = g.Key.TicketNumber ?? string.Empty,
                Description = g.Key.Description ?? string.Empty,
                ProjectId = g.Key.ProjectId,
                Tag = g.Key.Tag ?? string.Empty,
                LastUsedUtc = g.Max(e => e.StartTimeUtc),
                Frequency = g.Count(),
            })
            .OrderByDescending(s => s.LastUsedUtc)
            .ThenByDescending(s => s.Frequency)
            .Take(limit)
            .ToList();
        return rows;
    }

    /// <summary>
    /// Distinct individual tags used so far (the comma-separated Tag field is split), most
    /// frequently used first. Used by the tag autocomplete.
    /// </summary>
    public static List<string> LoadDistinctTags()
    {
        using var db = new TimeTrackDb();
        var raw = db.TimeEntries
            .AsNoTracking()
            .Where(e => e.Tag != "")
            .GroupBy(e => e.Tag)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToList();
        return raw
            .SelectMany(r => r.Key.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => (Tag: t, r.Count)))
            .GroupBy(x => x.Tag, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Sum(x => x.Count))
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First().Tag)
            .ToList();
    }
}

public class AutocompleteSuggestion
{
    public string TicketNumber { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int ProjectId { get; set; }
    public string Tag { get; set; } = string.Empty;
    public DateTime LastUsedUtc { get; set; }
    public int Frequency { get; set; }
}
