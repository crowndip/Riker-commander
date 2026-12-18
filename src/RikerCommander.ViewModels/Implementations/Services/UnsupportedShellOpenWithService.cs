using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Implementations.Services;

public sealed class UnsupportedShellOpenWithService : IShellOpenWithService
{
    public bool TryShowOpenWith(string path) => false;
}
