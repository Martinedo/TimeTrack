using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTrack.Models;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

public partial class ClientsProjectsViewModel : ViewModelBase
{
    public ObservableCollection<Client> Clients { get; } = new();
    public ObservableCollection<Project> Projects { get; } = new();

    [ObservableProperty] private Client? _selectedClient;
    [ObservableProperty] private Project? _selectedProject;

    [ObservableProperty] private string _newClientName = string.Empty;

    [ObservableProperty] private string _newProjectName = string.Empty;
    [ObservableProperty] private string _newProjectColor = "#4A9EFF";
    [ObservableProperty] private Client? _newProjectClient;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public string[] Colors { get; } =
    {
        "#4A9EFF", "#E03D3D", "#3DB371", "#E0A93D",
        "#8E5BD8", "#3DCDD8", "#D83D8E", "#7A7A7A",
    };

    public ClientsProjectsViewModel()
    {
        Reload();
    }

    public void Reload()
    {
        var prevProjectClientId = NewProjectClient?.Id;
        Clients.Clear();
        foreach (var c in EntryRepository.LoadAllClients()) Clients.Add(c);
        Projects.Clear();
        foreach (var p in EntryRepository.LoadAllProjects()) Projects.Add(p);
        // Preserve selected "new project client" across reloads, fall back to first client.
        if (prevProjectClientId is int pid)
            NewProjectClient = Clients.FirstOrDefault(c => c.Id == pid) ?? Clients.FirstOrDefault();
        else
            NewProjectClient ??= Clients.FirstOrDefault();
    }

    [RelayCommand]
    private void AddClient()
    {
        if (string.IsNullOrWhiteSpace(NewClientName)) return;
        EntryRepository.AddClient(NewClientName.Trim());
        NewClientName = string.Empty;
        Reload();
    }

    [RelayCommand]
    private void SaveClient()
    {
        if (SelectedClient == null) return;
        EntryRepository.UpdateClient(SelectedClient.Id, SelectedClient.Name, SelectedClient.Archived);
        Reload();
    }

    [RelayCommand]
    private void ToggleClientArchive()
    {
        if (SelectedClient == null) return;
        EntryRepository.UpdateClient(SelectedClient.Id, SelectedClient.Name, !SelectedClient.Archived);
        Reload();
    }

    [RelayCommand]
    private void AddProject()
    {
        if (string.IsNullOrWhiteSpace(NewProjectName))
        {
            StatusMessage = "Enter a project name.";
            return;
        }
        var client = NewProjectClient ?? Clients.FirstOrDefault();
        if (client == null)
        {
            StatusMessage = "Create a client first.";
            return;
        }
        var color = string.IsNullOrWhiteSpace(NewProjectColor) ? Colors[0] : NewProjectColor;
        EntryRepository.AddProject(NewProjectName.Trim(), color, client.Id);
        NewProjectName = string.Empty;
        StatusMessage = $"Added project under \"{client.Name}\".";
        Reload();
    }

    [RelayCommand]
    private void SaveProject()
    {
        if (SelectedProject == null) return;
        EntryRepository.UpdateProject(SelectedProject.Id,
            SelectedProject.Name, SelectedProject.Color,
            SelectedProject.ClientId, SelectedProject.Archived);
        Reload();
    }

    /// <summary>Makes the selected project the default for new entries, or clears it if it already is.</summary>
    [RelayCommand]
    private void ToggleDefaultProject()
    {
        if (SelectedProject == null) return;
        var makeDefault = !SelectedProject.IsDefault;
        EntryRepository.SetDefaultProject(makeDefault ? SelectedProject.Id : null);
        StatusMessage = makeDefault
            ? $"\"{SelectedProject.Name}\" is now the default project."
            : "No default project set.";
        Reload();
    }

    [RelayCommand]
    private void ToggleProjectArchive()
    {
        if (SelectedProject == null) return;
        EntryRepository.UpdateProject(SelectedProject.Id,
            SelectedProject.Name, SelectedProject.Color,
            SelectedProject.ClientId, !SelectedProject.Archived);
        Reload();
    }
}
