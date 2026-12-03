namespace TimeTrack.Models;

public class Project
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#4A9EFF";
    public bool Archived { get; set; }

    /// <summary>The project preselected for new entries. At most one project has this set.</summary>
    public bool IsDefault { get; set; }

    public int ClientId { get; set; }
    public Client? Client { get; set; }
}
