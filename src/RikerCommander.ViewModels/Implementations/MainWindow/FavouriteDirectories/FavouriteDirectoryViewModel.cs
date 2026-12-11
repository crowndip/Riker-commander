using System;
using System.Windows.Input;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Interfaces.MainWindow.Directories;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FavouriteDirectories;

public class FavouriteDirectoryViewModel : ViewModelBase, IFavouriteDirectoryViewModel
{
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IFavouriteDirectoriesService _favouriteDirectoriesService;

    public string FullPath { get; }

    public string DirectoryName { get; }

    public event EventHandler<FavouriteDirectoryMoveRequestedEventArgs> MoveRequested;

    public ICommand OpenCommand { get; }

    public ICommand RemoveCommand { get; }

    public ICommand RequestMoveCommand { get; }

    public FavouriteDirectoryViewModel(
        IFilesOperationsMediator filesOperationsMediator,
        IFavouriteDirectoriesService favouriteDirectoriesService,
        DirectoryModel directoryModel)
    {
        _filesOperationsMediator = filesOperationsMediator;
        _favouriteDirectoriesService = favouriteDirectoriesService;

        FullPath = directoryModel.FullPath;
        DirectoryName = directoryModel.Name;

        OpenCommand = ReactiveCommand.Create(Open);
        RemoveCommand = ReactiveCommand.Create(Remove);
        RequestMoveCommand = ReactiveCommand.Create<IFavouriteDirectoryViewModel>(RequestMoveTo);
    }

    private void Open() =>
        _filesOperationsMediator.ActiveFilesPanelViewModel.CurrentDirectory = FullPath;

    private void Remove() => _favouriteDirectoriesService.RemoveDirectory(FullPath);

    private void RequestMoveTo(IFavouriteDirectoryViewModel target) =>
        MoveRequested.Raise(this, new FavouriteDirectoryMoveRequestedEventArgs(target));
}