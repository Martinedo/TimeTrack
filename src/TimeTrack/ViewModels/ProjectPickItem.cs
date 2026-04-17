using System.Collections.Generic;
using System.Linq;
using TimeTrack.Models;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

/// <summary>
/// A single entry in a project picker that groups by client (Toggl-style).
/// A picker item is either a client header (IsHeader=true) or a selectable project.
/// </summary>
public class ProjectPickItem
{
    public bool IsHeader { get; init; }
    public string Display { get; init; } = string.Empty;
    public string Color { get; init; } = "#888888";
    public Project? Project { get; init; }

    public static List<ProjectPickItem> Build(IEnumerable<Project> projects)
    {
        var list = new List<ProjectPickItem>();
        var groups = projects
            .GroupBy(p => p.Client?.Name ?? "(no client)")
            .OrderBy(g => g.Key);

        foreach (var g in groups)
        {
            list.Add(new ProjectPickItem
            {
                IsHeader = true,
                Display = g.Key.ToUpperInvariant(),
            });
            foreach (var p in g.OrderBy(x => x.Name))
            {
                list.Add(new ProjectPickItem
                {
                    IsHeader = false,
                    Display = p.Name,
                    Color = p.Color ?? "#888888",
                    Project = p,
                });
            }
        }
        return list;
    }
}
