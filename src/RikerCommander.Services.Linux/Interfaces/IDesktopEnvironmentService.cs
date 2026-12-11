using RikerCommander.Services.Linux.Enums;

namespace RikerCommander.Services.Linux.Interfaces;

public interface IDesktopEnvironmentService
{
    DesktopEnvironment GetDesktopEnvironment();
}