using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Implementations.Services;

public sealed class UnsupportedShellPropertiesService : IShellPropertiesService
{
    public bool TryShowProperties(string path) => false;
}
