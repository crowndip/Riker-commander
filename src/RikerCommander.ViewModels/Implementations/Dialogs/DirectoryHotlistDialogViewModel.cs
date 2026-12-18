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

public sealed partial class DirectoryHotlistDialogViewModel :
    ParameterizedDialogViewModelBase<DirectoryHotlistNavigationParameter>
{
    private readonly IFavouriteDirectoriesService _favouriteDirectoriesService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private string _currentDirectory;

    public ObservableCollection<string> Directories { get; } = new();

    [Reactive] private string _selectedDirectory;
    [Reactive] private string _statusMessage;

    public ICommand AddCurrentDirectoryCommand { get; }
    public ICommand RemoveSelectedCommand { get; }
    public ICommand OpenSelectedCommand { get; }

    public DirectoryHotlistDialogViewModel(
        IFavouriteDirectoriesService favouriteDirectoriesService,
        IFilesOperationsMediator filesOperationsMediator)
    {
        _favouriteDirectoriesService = favouriteDirectoriesService;
        _filesOperationsMediator = filesOperationsMediator;
        AddCurrentDirectoryCommand = ReactiveCommand.Create(AddCurrentDirectory);
        RemoveSelectedCommand = ReactiveCommand.Create(RemoveSelected);
        OpenSelectedCommand = ReactiveCommand.Create(OpenSelected);
    }

    public override void Activate(DirectoryHotlistNavigationParameter parameter)
    {
        _currentDirectory = parameter.CurrentDirectory;
        ReloadDirectories();
        SelectedDirectory = Directories.FirstOrDefault();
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
        SelectedDirectory = Directories.FirstOrDefault(path =>
            string.Equals(path, _currentDirectory, System.StringComparison.OrdinalIgnoreCase));
        StatusMessage = "Current directory added to the hotlist.";
    }

    private void RemoveSelected()
    {
        if (string.IsNullOrWhiteSpace(SelectedDirectory))
        {
            StatusMessage = "Select a directory to remove.";
            return;
        }

        var removedIndex = Directories.IndexOf(SelectedDirectory);
        _favouriteDirectoriesService.RemoveDirectory(SelectedDirectory);
        ReloadDirectories();
        SelectedDirectory = Directories.Count == 0
            ? null
            : Directories[System.Math.Min(removedIndex, Directories.Count - 1)];
        StatusMessage = "Selected directory removed from the hotlist.";
    }

    private void OpenSelected()
    {
        if (string.IsNullOrWhiteSpace(SelectedDirectory))
        {
            StatusMessage = "Select a directory to open.";
            return;
        }

        if (!Directory.Exists(SelectedDirectory))
        {
            StatusMessage = $"The favourite directory is not accessible: {SelectedDirectory}";
            return;
        }

        _filesOperationsMediator.ActiveFilesPanelViewModel.CurrentDirectory = SelectedDirectory;
        Close();
    }

    private void ReloadDirectories()
    {
        Directories.Clear();
        foreach (var directory in _favouriteDirectoriesService.FavouriteDirectories)
        {
            Directories.Add(directory);
        }
    }
}
