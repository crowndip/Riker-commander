using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using RikerCommander.Services.Abstractions.Drives;
using RikerCommander.Services.Configuration;
using Microsoft.Extensions.Logging;

namespace RikerCommander.Services.Drives;

public class DrivesUpdateService : IDrivesUpdateService
{
    private readonly IMountedDriveService _mountedDriveService;
    private readonly IUnmountedDriveService _unmountedDriveService;
    private readonly ILogger _logger;

    private readonly System.Timers.Timer _timer;
    private string[] _directories = Array.Empty<string>();
    private int _isRefreshing;

    public DrivesUpdateService(
        IMountedDriveService mountedDriveService,
        IUnmountedDriveService unmountedDriveService,
        ILogger logger,
        DriveServiceConfiguration configuration)
    {
        _mountedDriveService = mountedDriveService;
        _unmountedDriveService = unmountedDriveService;
        _logger = logger;
        _timer = CreateTimer(configuration);
    }

    public void SetDirectories(IReadOnlyCollection<string> directories) =>
        Volatile.Write(ref _directories, directories.ToArray());

    public void Start() => _timer.Start();

    private System.Timers.Timer CreateTimer(DriveServiceConfiguration configuration)
    {
        var timer = new System.Timers.Timer(configuration.DrivesListRefreshIntervalMs);
        timer.Elapsed += TimerOnElapsed;

        return timer;
    }

    private async void TimerOnElapsed(object sender, ElapsedEventArgs e) => await ReloadDrivesAsync();

    private async Task ReloadDrivesAsync()
    {
        if (Interlocked.Exchange(ref _isRefreshing, 1) != 0)
        {
            return;
        }

        try
        {
            ReloadMountedDrives();
            await ReloadUnmountedDrivesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError($"Failed to update drives: {ex}");
        }
        finally
        {
            Volatile.Write(ref _isRefreshing, 0);
        }
    }

    private void ReloadMountedDrives() => _mountedDriveService.ReloadMountedDrives(Volatile.Read(ref _directories));

    private Task ReloadUnmountedDrivesAsync() => _unmountedDriveService.ReloadUnmountedDrivesAsync();
}