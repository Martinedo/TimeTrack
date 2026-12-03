using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using TimeTrack.Models;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

/// <summary>
/// Shared state of the entry edit dialogs: ticket, description, tag and project, plus the
/// autocomplete sources (past entries and used tags).
/// </summary>
public abstract partial class EntryFieldsEditViewModel : ViewModelBase
{
    [ObservableProperty] private string _ticketNumber = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private string _tag = string.Empty;
    [ObservableProperty] private Project? _selectedProject;
    [ObservableProperty] private ProjectPickItem? _selectedProjectItem;

    public ObservableCollection<ProjectPickItem> ProjectItems { get; } = new();
    public ObservableCollection<AutocompleteSuggestion> Suggestions { get; } = new();
    public ObservableCollection<string> TagSuggestions { get; } = new();

    protected EntryFieldsEditViewModel(EntryRowViewModel row)
    {
        foreach (var item in ProjectPickItem.Build(EntryRepository.LoadAllProjects()))
            ProjectItems.Add(item);
        foreach (var s in EntryRepository.LoadSuggestions())
            Suggestions.Add(s);
        foreach (var t in EntryRepository.LoadDistinctTags())
            TagSuggestions.Add(t);

        TicketNumber = row.TicketNumber;
        Description = row.Description;
        Tag = row.Tag;
        SelectProject(row.ProjectId);
    }

    /// <summary>Fills all fields from a past entry picked in the ticket/description autocomplete.</summary>
    public void ApplySuggestion(AutocompleteSuggestion s)
    {
        TicketNumber = s.TicketNumber;
        Description = s.Description;
        Tag = s.Tag;
        SelectProject(s.ProjectId);
    }

    private void SelectProject(int projectId)
    {
        var item = ProjectItems.FirstOrDefault(i => !i.IsHeader && i.Project?.Id == projectId);
        if (item == null) return;
        SelectedProjectItem = item;
        SelectedProject = item.Project;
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
}
