using System.Windows.Input;
using RikerCommander.Services.Abstractions.Drives;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.Drives;

public class UnmountedDriveViewModel : ViewModelBase, IDriveViewModel
{
    private readonly IUnmountedDriveService _unmountedDriveService;
    private readonly UnmountedDriveModel _unmountedDriveModel;

    public string DriveName => _unmountedDriveModel.Name;

    public ICommand MountCommand { get; }

    public UnmountedDriveViewModel(
        IUnmountedDriveService unmountedDriveService,
        UnmountedDriveModel unmountedDriveModel)
    {
        _unmountedDriveService = unmountedDriveService;
        _unmountedDriveModel = unmountedDriveModel;

        MountCommand = ReactiveCommand.Create(Mount);
    }

    private void Mount() => _unmountedDriveService.Mount(_unmountedDriveModel.FullName);
}