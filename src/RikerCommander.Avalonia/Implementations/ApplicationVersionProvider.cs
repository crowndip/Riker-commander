using RikerCommander.Avalonia.Interfaces;
using Microsoft.Extensions.PlatformAbstractions;

namespace RikerCommander.Avalonia.Implementations;

public class ApplicationVersionProvider : IApplicationVersionProvider
{
    public string Version => PlatformServices.Default.Application.ApplicationVersion;
}