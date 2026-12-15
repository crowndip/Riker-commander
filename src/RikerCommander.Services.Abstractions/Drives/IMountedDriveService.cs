using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services.Abstractions.Drives;

public interface IMountedDriveService
{
    IReadOnlyList<DriveModel> MountedDrives { get; }

    event EventHandler<MountedDriveEventArgs> DriveAdded;

    event EventHandler<MountedDriveEventArgs> DriveRemoved;

    event EventHandler<MountedDriveEventArgs> DriveUpdated;

    DriveModel GetFileDrive(string filePath);

    void ReloadMountedDrives();

    void ReloadMountedDrives(IReadOnlyCollection<string> directories);

    void Unmount(string driveRootDirectory);

    Task EjectAsync(string driveRootDirectory);
}