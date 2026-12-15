using System;
using System.Threading.Tasks;
using RikerCommander.Services.AllPlatforms;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services.Windows;

public class WindowsMountedDriveService : MountedDriveServiceBase
{
    private const string UnmountDriveCommand = "mountvol";
    private const string UnmountDriveArguments = "{0} /p";

    private readonly IProcessService _processService;

    public WindowsMountedDriveService(
        IEnvironmentDriveService environmentDriveService,
        IProcessService processService)
        : base(environmentDriveService, initialize: false)
    {
        _processService = processService;
    }

    public override void Unmount(string driveRootDirectory)
    {
        var arguments = string.Format(UnmountDriveArguments, driveRootDirectory);

        _processService.Run(UnmountDriveCommand, arguments);
    }

    public override Task EjectAsync(string driveRootDirectory) => 
        throw new NotSupportedException("Eject on Windows is not supported");
}