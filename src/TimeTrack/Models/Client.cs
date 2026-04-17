using System.Collections.Generic;

namespace TimeTrack.Models;

public class Client
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Archived { get; set; }

    public List<Project> Projects { get; set; } = new();
}
