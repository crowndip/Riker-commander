using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions.Drives;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.Drives;

public class DrivesListViewModel : ViewModelBase, IDrivesListViewModel
{
    private readonly IMountedDriveService _mountedDriveService;
    private readonly IUnmountedDriveService _unmountedDriveService;
    private readonly IDriveViewModelFactory _driveViewModelFactory;
    private readonly IApplicationDispatcher _applicationDispatcher;
    private readonly IDrivesUpdateService _drivesUpdateService;
    private Task _initializationTask;

    private readonly Dictionary<DriveModel, IDriveViewModel> _mountedDrivesDictionary;
    private readonly Dictionary<UnmountedDriveModel, IDriveViewModel> _unmountedDrivesDictionary;

    public IEnumerable<IDriveViewModel> Drives =>
        _mountedDrivesDictionary.Values.Concat(_unmountedDrivesDictionary.Values);

    public DrivesListViewModel(
        IMountedDriveService mountedDriveService,
        IUnmountedDriveService unmountedDriveService,
        IDrivesUpdateService drivesUpdateService,
        IDriveViewModelFactory driveViewModelFactory,
        IApplicationDispatcher applicationDispatcher)
    {
        _mountedDriveService = mountedDriveService;
        _unmountedDriveService = unmountedDriveService;
        _driveViewModelFactory = driveViewModelFactory;
        _applicationDispatcher = applicationDispatcher;
        _drivesUpdateService = drivesUpdateService;

        _mountedDrivesDictionary = new Dictionary<DriveModel, IDriveViewModel>();
        _unmountedDrivesDictionary = new Dictionary<UnmountedDriveModel, IDriveViewModel>();

        SubscribeToEvents();
        LoadDrives();
    }

    public Task InitializeAsync(IReadOnlyCollection<string> directories)
    {
        SetDirectories(directories);
        return _initializationTask ??= InitializeCoreAsync(directories.ToArray());
    }

    private async Task InitializeCoreAsync(string[] directories)
    {
        await Task.Run(() => _mountedDriveService.ReloadMountedDrives(directories));
        _drivesUpdateService.Start();
    }

    public void SetDirectories(IReadOnlyCollection<string> directories) =>
        _drivesUpdateService.SetDirectories(directories);

    private void LoadDrives()
    {
        _mountedDriveService.MountedDrives.ForEach(AddDrive);
        _unmountedDriveService.UnmountedDrives.ForEach(AddDrive);
    }

    private void SubscribeToEvents()
    {
        SubscribeToMountedDriveServiceEvents();
        SubscribeToUnmountedDriveServiceEvents();
    }

    private void SubscribeToMountedDriveServiceEvents()
    {
        _mountedDriveService.DriveAdded += MountedDriveServiceOnDriveAdded;
        _mountedDriveService.DriveRemoved += MountedDriveServiceOnDriveRemoved;
        _mountedDriveService.DriveUpdated += MountedDriveServiceOnDriveUpdated;
    }

    private void SubscribeToUnmountedDriveServiceEvents()
    {
        _unmountedDriveService.DriveAdded += UnmountedDriveServiceOnDriveAdded;
        _unmountedDriveService.DriveRemoved += UnmountedDriveServiceOnDriveRemoved;
    }

    private void MountedDriveServiceOnDriveAdded(object sender, MountedDriveEventArgs e) =>
        _applicationDispatcher.Dispatch(() => AddDrive(e.DriveModel));

    private void MountedDriveServiceOnDriveRemoved(object sender, MountedDriveEventArgs e) =>
        _applicationDispatcher.Dispatch(() => RemoveDrive(e.DriveModel));

    private void MountedDriveServiceOnDriveUpdated(object sender, MountedDriveEventArgs e) =>
        _applicationDispatcher.Dispatch(() => UpdateDrive(e.DriveModel));

    private void UnmountedDriveServiceOnDriveAdded(object sender, UnmountedDriveEventArgs e) =>
        _applicationDispatcher.Dispatch(() => AddDrive(e.UnmountedDriveModel));

    private void UnmountedDriveServiceOnDriveRemoved(object sender, UnmountedDriveEventArgs e) =>
        _applicationDispatcher.Dispatch(() => RemoveDrive(e.UnmountedDriveModel));

    private void AddDrive(DriveModel driveModel)
    {
        var driveViewModel = CreateFrom(driveModel);
        _mountedDrivesDictionary[driveModel] = driveViewModel;

        UpdateDrivesList();
    }

    private void RemoveDrive(DriveModel driveModel)
    {
        _mountedDrivesDictionary.Remove(driveModel);

        UpdateDrivesList();
    }

    private void UpdateDrive(DriveModel driveModel)
    {
        if (_mountedDrivesDictionary[driveModel] is IMountedDriveViewModel viewModel)
        {
            viewModel.Name = driveModel.Name;
            viewModel.FreeSpaceBytes = driveModel.FreeSpaceBytes;
            viewModel.TotalSpaceBytes = driveModel.TotalSpaceBytes;
            viewModel.HasSpaceInformation = driveModel.HasSpaceInformation;
        }
    }

    private void AddDrive(UnmountedDriveModel unmountedDriveModel)
    {
        var driveViewModel = CreateFrom(unmountedDriveModel);
        _unmountedDrivesDictionary[unmountedDriveModel] = driveViewModel;

        UpdateDrivesList();
    }

    private void RemoveDrive(UnmountedDriveModel unmountedDriveModel)
    {
        _unmountedDrivesDictionary.Remove(unmountedDriveModel);

        UpdateDrivesList();
    }

    private IDriveViewModel CreateFrom(DriveModel driveModel) =>
        _driveViewModelFactory.Create(driveModel);

    private IDriveViewModel CreateFrom(UnmountedDriveModel unmountedDriveModel) =>
        _driveViewModelFactory.Create(unmountedDriveModel);

    private void UpdateDrivesList() =>
        _applicationDispatcher.Dispatch(() => this.RaisePropertyChanged(nameof(Drives)));
}