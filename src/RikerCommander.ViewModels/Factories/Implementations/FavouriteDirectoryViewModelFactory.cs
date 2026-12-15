using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.MainWindow.FavouriteDirectories;
using RikerCommander.ViewModels.Interfaces.MainWindow.Directories;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Factories.Implementations;

public class FavouriteDirectoryViewModelFactory : IFavouriteDirectoryViewModelFactory
{
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IPathService _pathService;
    private readonly IFavouriteDirectoriesService _favouriteDirectoriesService;

    public FavouriteDirectoryViewModelFactory(
        IFilesOperationsMediator filesOperationsMediator,
        IPathService pathService,
        IFavouriteDirectoriesService favouriteDirectoriesService)
    {
        _filesOperationsMediator = filesOperationsMediator;
        _pathService = pathService;
        _favouriteDirectoriesService = favouriteDirectoriesService;
    }

    public IFavouriteDirectoryViewModel Create(string directory)
    {
        var directoryModel = new DirectoryModel
        {
            FullPath = directory,
            Name = _pathService.GetFileName(_pathService.RightTrimPathSeparators(directory))
        };

        return new FavouriteDirectoryViewModel(_filesOperationsMediator, _favouriteDirectoriesService,
            directoryModel);
    }
}