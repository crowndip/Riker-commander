using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions.Drives;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Environment.Interfaces;
using DriveInfo = RikerCommander.Services.Environment.Models.DriveInfo;

namespace RikerCommander.Services.AllPlatforms;

public abstract class MountedDriveServiceBase : IMountedDriveService
{
    private readonly IEnvironmentDriveService _environmentDriveService;

    private readonly List<DriveModel> _mountedDrives;

    public IReadOnlyList<DriveModel> MountedDrives
    {
        get
        {
            lock (_mountedDrives)
            {
                return _mountedDrives.ToArray();
            }
        }
    }

    public event EventHandler<MountedDriveEventArgs> DriveAdded;

    public event EventHandler<MountedDriveEventArgs> DriveRemoved;

    public event EventHandler<MountedDriveEventArgs> DriveUpdated;

    protected MountedDriveServiceBase(
        IEnvironmentDriveService environmentDriveService,
        bool initialize = true)
    {
        _environmentDriveService = environmentDriveService;

        _mountedDrives = new List<DriveModel>();

        if (initialize)
        {
            ReloadMountedDrives();
        }
    }

    public DriveModel GetFileDrive(string filePath)
    {
        var drive = FindFileDrive(filePath);
        if (drive is null)
        {
            ReloadMountedDrives(new[] { filePath });
            drive = FindFileDrive(filePath);
        }

        return drive ?? throw new DriveNotFoundException($"No mounted drive contains '{filePath}'.");
    }

    private DriveModel FindFileDrive(string filePath) => MountedDrives
        .OrderByDescending(d => d.RootDirectory.Length)
        .FirstOrDefault(d => filePath.StartsWith(d.RootDirectory));

    public void ReloadMountedDrives() => ApplyDrives(GetMountedDrives());

    public void ReloadMountedDrives(IReadOnlyCollection<string> directories) =>
        ApplyDrives(_environmentDriveService.GetMountedDrives(directories)
            .Where(Filter).Select(CreateFrom).ToArray());

    private void ApplyDrives(IReadOnlyList<DriveModel> drives)
    {
        lock (_mountedDrives)
        {
            ApplyDrivesCore(drives);
        }
    }

    private void ApplyDrivesCore(IReadOnlyList<DriveModel> drives)
    {
        var oldRoots = _mountedDrives.Select(d => d.RootDirectory).ToHashSet();
        var newRoots = drives.Select(d => d.RootDirectory).ToHashSet();

        var addedDrives = drives
            .Where(dm => !oldRoots.Contains(dm.RootDirectory))
            .ToArray();
        var removedDrives = MountedDrives
            .Where(dm => !newRoots.Contains(dm.RootDirectory))
            .ToArray();
        var updatedDrives = _mountedDrives.Except(removedDrives).ToArray();

        foreach (var driveModel in updatedDrives)
        {
            var newDriveModel = drives.Single(d => d.RootDirectory == driveModel.RootDirectory);
            if (!CheckIfDiffer(driveModel, newDriveModel))
            {
                continue;
            }

            Update(driveModel, newDriveModel);

            DriveUpdated.Raise(this, CreateFrom(driveModel));
        }

        foreach (var driveModel in addedDrives)
        {
            _mountedDrives.Add(driveModel);

            DriveAdded.Raise(this, CreateFrom(driveModel));
        }

        foreach (var driveModel in removedDrives)
        {
            _mountedDrives.Remove(driveModel);

            DriveRemoved.Raise(this, CreateFrom(driveModel));
        }
    }

    public abstract void Unmount(string driveRootDirectory);

    public abstract Task EjectAsync(string driveRootDirectory);

    private IReadOnlyList<DriveModel> GetMountedDrives() =>
        _environmentDriveService
            .GetMountedDrives()
            .Where(Filter)
            .Select(CreateFrom)
            .ToArray();

    private static DriveModel CreateFrom(DriveInfo driveInfo) => new DriveModel
    {
        Name = driveInfo.Name,
        RootDirectory = driveInfo.RootDirectory,
        FreeSpaceBytes = driveInfo.FreeSpaceBytes,
        TotalSpaceBytes = driveInfo.TotalSpaceBytes,
        HasSpaceInformation = driveInfo.HasSpaceInformation
    };

    private static bool Filter(DriveInfo driveInfo)
    {
        try
        {
            return !driveInfo.RootDirectory.StartsWith("/snap/") &&
                   (!driveInfo.HasSpaceInformation ||
                    driveInfo.DriveType != DriveType.Ram &&
                    driveInfo.DriveType != DriveType.Unknown &&
                    driveInfo.TotalSpaceBytes > 0);
        }
        catch
        {
            return false;
        }
    }

    private static MountedDriveEventArgs CreateFrom(DriveModel driveModel) =>
        new(driveModel);

    private static bool CheckIfDiffer(DriveModel oldDriveModel, DriveModel newDriveModel) =>
        oldDriveModel.Name != newDriveModel.Name
        || oldDriveModel.FreeSpaceBytes != newDriveModel.FreeSpaceBytes
        || oldDriveModel.TotalSpaceBytes != newDriveModel.TotalSpaceBytes
        || oldDriveModel.HasSpaceInformation != newDriveModel.HasSpaceInformation;

    private static void Update(DriveModel driveModel, DriveModel newDriveModel)
    {
        driveModel.Name = newDriveModel.Name;
        driveModel.FreeSpaceBytes = newDriveModel.FreeSpaceBytes;
        driveModel.TotalSpaceBytes = newDriveModel.TotalSpaceBytes;
        driveModel.HasSpaceInformation = newDriveModel.HasSpaceInformation;
    }
}