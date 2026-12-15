using System.Collections.Generic;
using RikerCommander.Services.Environment.Models;

namespace RikerCommander.Services.Environment.Interfaces;

public interface IEnvironmentDriveService
{
    IReadOnlyList<DriveInfo> GetMountedDrives();

    IReadOnlyList<DriveInfo> GetMountedDrives(IReadOnlyCollection<string> directories);
}