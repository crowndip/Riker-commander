using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RikerCommander.Extensions;
using RikerCommander.Services.Environment.Interfaces;
using DriveInfo = RikerCommander.Services.Environment.Models.DriveInfo;
using IoDriveInfo = System.IO.DriveInfo;

namespace RikerCommander.Services.Environment.Implementations;

public class EnvironmentDriveService : IEnvironmentDriveService
{
    public IReadOnlyList<DriveInfo> GetMountedDrives() =>
        IoDriveInfo
            .GetDrives()
            .Select(CreateFrom)
            .WhereNotNull()
            .ToArray();

    public IReadOnlyList<DriveInfo> GetMountedDrives(IReadOnlyCollection<string> directories)
    {
        var drives = IoDriveInfo.GetDrives();
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var displayedRoots = directories
            .Where(directory => !string.IsNullOrWhiteSpace(directory))
            .Select(directory => drives
                .Where(drive => string.Equals(
                                    directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                                    drive.Name.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), comparison) ||
                                directory.StartsWith(Path.EndsInDirectorySeparator(drive.Name)
                                    ? drive.Name
                                    : drive.Name + Path.DirectorySeparatorChar, comparison))
                .OrderByDescending(drive => drive.Name.Length)
                .FirstOrDefault()?.Name)
            .Where(root => root is not null)
            .ToHashSet(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        // Enumerating root names does not access disconnected drives or read their metadata.
        return drives.Select(drive => displayedRoots.Contains(drive.Name)
                ? CreateFrom(drive)
                : new DriveInfo
                {
                    RootDirectory = drive.Name,
                    Name = drive.Name,
                    HasSpaceInformation = false
                })
            .WhereNotNull()
            .ToArray();
    }

    private static DriveInfo CreateFrom(IoDriveInfo ioDriveInfo)
    {
        try
        {
            return new DriveInfo
            {
                RootDirectory = ioDriveInfo.RootDirectory.FullName,
                Name = ioDriveInfo.Name,
                TotalSpaceBytes = ioDriveInfo.TotalSize,
                FreeSpaceBytes = ioDriveInfo.AvailableFreeSpace,
                DriveType = ioDriveInfo.DriveType,
                DriveFormat = ioDriveInfo.DriveFormat
            };
        }
        catch
        {
            return null;
        }
    }
}