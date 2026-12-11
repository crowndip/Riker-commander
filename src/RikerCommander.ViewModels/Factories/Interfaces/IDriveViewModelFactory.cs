using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface IDriveViewModelFactory
{
    IDriveViewModel Create(DriveModel driveModel);

    IDriveViewModel Create(UnmountedDriveModel unmountedDriveModel);
}