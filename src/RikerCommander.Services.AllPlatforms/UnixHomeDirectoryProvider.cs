using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Environment.Interfaces;

namespace RikerCommander.Services.AllPlatforms;

public class UnixHomeDirectoryProvider : IHomeDirectoryProvider
{
    public string HomeDirectoryPath { get; }

    public UnixHomeDirectoryProvider(IEnvironmentService environmentService)
    {
        HomeDirectoryPath = environmentService.GetEnvironmentVariable("HOME");
    }
}