using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Drives;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Environment.Interfaces;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.MainWindow.Drives;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Factories.Implementations;

public class DriveViewModelFactory : IDriveViewModelFactory
{
    private readonly IFileSizeFormatter _fileSizeFormatter;
    private readonly IPathService _pathService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IUnmountedDriveService _unmountedDriveService;
    private readonly IMountedDriveService _mountedDriveService;
    private readonly IPlatformService _platformService;

    public DriveViewModelFactory(
        IFileSizeFormatter fileSizeFormatter,
        IPathService pathService,
        IFilesOperationsMediator filesOperationsMediator,
        IUnmountedDriveService unmountedDriveService,
        IMountedDriveService mountedDriveService,
        IPlatformService platformService)
    {
        _fileSizeFormatter = fileSizeFormatter;
        _pathService = pathService;
        _filesOperationsMediator = filesOperationsMediator;
        _unmountedDriveService = unmountedDriveService;
        _mountedDriveService = mountedDriveService;
        _platformService = platformService;
    }

    public IDriveViewModel Create(DriveModel driveModel) =>
        new DriveViewModel(_fileSizeFormatter, _pathService, _filesOperationsMediator,
            _mountedDriveService, _platformService, driveModel);

    public IDriveViewModel Create(UnmountedDriveModel unmountedDriveModel) =>
        new UnmountedDriveViewModel(_unmountedDriveService, unmountedDriveModel);
}