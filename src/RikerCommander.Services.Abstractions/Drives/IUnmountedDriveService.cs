using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services.Abstractions.Drives;

public interface IUnmountedDriveService
{
    IReadOnlyList<UnmountedDriveModel> UnmountedDrives { get; }

    event EventHandler<UnmountedDriveEventArgs> DriveAdded;

    event EventHandler<UnmountedDriveEventArgs> DriveRemoved;

    Task ReloadUnmountedDrivesAsync();

    void Mount(string drive);
}