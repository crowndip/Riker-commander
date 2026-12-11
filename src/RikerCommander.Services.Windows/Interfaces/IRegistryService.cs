using RikerCommander.Services.Windows.Enums;

namespace RikerCommander.Services.Windows.Interfaces;

public interface IRegistryService
{
    IRegistryKey GetRegistryKey(RootRegistryKey rootRegistryKey);
}