using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed record DirectoryHotlistEntry(string FullPath, string DisplayName);

public sealed partial class DirectoryHotlistDialogViewModel :
    ParameterizedDialogViewModelBase<DirectoryHotlistNavigationParameter>
{
    private readonly IFavouriteDirectoriesService _favouriteDirectoriesService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private string _currentDirectory;
    private DirectoryHotlistEntry _selectedEntry;

    public ObservableCollection<DirectoryHotlistEntry> Directories { get; } = new();

    public DirectoryHotlistEntry SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedEntry, value);
            DisplayName = value?.DisplayName ?? string.Empty;
        }
    }
    public string SelectedDirectory => SelectedEntry?.FullPath;

    [Reactive] private string _displayName;
    [Reactive] private string _statusMessage;

    public ICommand AddCurrentDirectoryCommand { get; }
    public ICommand RemoveSelectedCommand { get; }
    public ICommand OpenSelectedCommand { get; }
    public ICommand SaveDisplayNameCommand { get; }
    public ICommand MoveSelectedUpCommand { get; }
    public ICommand MoveSelectedDownCommand { get; }
    public ICommand MoveSelectedToTopCommand { get; }
    public ICommand MoveSelectedToBottomCommand { get; }

    public DirectoryHotlistDialogViewModel(
        IFavouriteDirectoriesService favouriteDirectoriesService,
        IFilesOperationsMediator filesOperationsMediator)
    {
        _favouriteDirectoriesService = favouriteDirectoriesService;
        _filesOperationsMediator = filesOperationsMediator;
        AddCurrentDirectoryCommand = ReactiveCommand.Create(AddCurrentDirectory);
        RemoveSelectedCommand = ReactiveCommand.Create(RemoveSelected);
        OpenSelectedCommand = ReactiveCommand.Create(OpenSelected);
        SaveDisplayNameCommand = ReactiveCommand.Create(SaveDisplayName);
        MoveSelectedUpCommand = ReactiveCommand.Create(() => MoveSelected(-1));
        MoveSelectedDownCommand = ReactiveCommand.Create(() => MoveSelected(1));
        MoveSelectedToTopCommand = ReactiveCommand.Create(() => MoveSelectedToBoundary(toEnd: false));
        MoveSelectedToBottomCommand = ReactiveCommand.Create(() => MoveSelectedToBoundary(toEnd: true));
    }

    public override void Activate(DirectoryHotlistNavigationParameter parameter)
    {
        _currentDirectory = parameter.CurrentDirectory;
        ReloadDirectories();
        SelectedEntry = Directories.FirstOrDefault();
        StatusMessage = Directories.Count == 0 ? "No favourite directories yet." : string.Empty;
    }

    private void AddCurrentDirectory()
    {
        if (string.IsNullOrWhiteSpace(_currentDirectory) || !Directory.Exists(_currentDirectory))
        {
            StatusMessage = "The active directory is not accessible and cannot be added.";
            return;
        }

        _favouriteDirectoriesService.AddDirectory(_currentDirectory);
        ReloadDirectories();
        SelectedEntry = Directories.FirstOrDefault(entry =>
            string.Equals(entry.FullPath, _currentDirectory, StringComparison.OrdinalIgnoreCase));
        StatusMessage = "Current directory added to the hotlist.";
    }

    private void SaveDisplayName()
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select a directory to rename.";
            return;
        }

        _favouriteDirectoriesService.SetDirectoryName(SelectedEntry.FullPath, DisplayName);
        ReloadDirectories();
        SelectedEntry = Directories.First(entry =>
            string.Equals(entry.FullPath, SelectedDirectory, StringComparison.OrdinalIgnoreCase));
        StatusMessage = "Directory display name saved.";
    }

    private void RemoveSelected()
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select a directory to remove.";
            return;
        }

        var selectedPath = SelectedEntry.FullPath;
        var removedIndex = Directories.IndexOf(SelectedEntry);
        _favouriteDirectoriesService.RemoveDirectory(selectedPath);
        ReloadDirectories();
        SelectedEntry = Directories.Count == 0
            ? null
            : Directories[Math.Min(removedIndex, Directories.Count - 1)];
        StatusMessage = "Selected directory removed from the hotlist.";
    }

    private void MoveSelected(int offset)
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select a directory to reorder.";
            return;
        }

        MoveSelectedToIndex(Directories.IndexOf(SelectedEntry) + offset);
    }

    private void MoveSelectedToBoundary(bool toEnd)
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select a directory to reorder.";
            return;
        }

        MoveSelectedToIndex(toEnd ? Directories.Count - 1 : 0);
    }

    private void MoveSelectedToIndex(int toIndex)
    {
        var fromIndex = Directories.IndexOf(SelectedEntry);
        if (toIndex < 0 || toIndex >= Directories.Count || toIndex == fromIndex)
        {
            StatusMessage = "The selected directory is already at the list boundary.";
            return;
        }

        var selectedPath = SelectedEntry.FullPath;
        _favouriteDirectoriesService.MoveDirectory(fromIndex, toIndex);
        ReloadDirectories();
        SelectedEntry = Directories.First(entry =>
            string.Equals(entry.FullPath, selectedPath, StringComparison.OrdinalIgnoreCase));
        StatusMessage = "Directory order saved.";
    }

    private void OpenSelected()
    {
        if (SelectedEntry is null)
        {
            StatusMessage = "Select a directory to open.";
            return;
        }

        if (!Directory.Exists(SelectedEntry.FullPath))
        {
            StatusMessage = $"The favourite directory is not accessible: {SelectedEntry.FullPath}";
            return;
        }

        _filesOperationsMediator.ActiveFilesPanelViewModel.CurrentDirectory = SelectedEntry.FullPath;
        Close();
    }

    private void ReloadDirectories()
    {
        Directories.Clear();
        foreach (var directory in _favouriteDirectoriesService.FavouriteDirectories)
        {
            var displayName = _favouriteDirectoriesService.GetDirectoryName(directory);
            if (string.IsNullOrWhiteSpace(displayName))
            {
                var trimmedPath = directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                displayName = Path.GetFileName(trimmedPath);
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    displayName = directory;
                }
            }
            Directories.Add(new DirectoryHotlistEntry(directory, displayName));
        }
    }
}
