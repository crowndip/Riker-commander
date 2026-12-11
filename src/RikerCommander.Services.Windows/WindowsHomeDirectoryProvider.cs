using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services.Windows;

public class WindowsHomeDirectoryProvider : IHomeDirectoryProvider
{
    public string HomeDirectoryPath { get; }

    public WindowsHomeDirectoryProvider(IEnvironmentService environmentService)
    {
        HomeDirectoryPath = environmentService.GetEnvironmentVariable("USERPROFILE");
    }
}