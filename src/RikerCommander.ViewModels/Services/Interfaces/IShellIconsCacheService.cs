using RikerCommander.ViewModels.Services.Interfaces.Models;

namespace RikerCommander.ViewModels.Services.Interfaces;

public interface IShellIconsCacheService
{
    ImageModel GetIcon(string filename);
}