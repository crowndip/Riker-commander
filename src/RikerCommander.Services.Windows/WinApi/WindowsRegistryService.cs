using System;
using System.Runtime.Versioning;
using RikerCommander.Services.Windows.Enums;
using RikerCommander.Services.Windows.Interfaces;
using Microsoft.Win32;

namespace RikerCommander.Services.Windows.WinApi;

[SupportedOSPlatform("windows")]
public class WindowsRegistryService : IRegistryService
{
    public IRegistryKey GetRegistryKey(RootRegistryKey rootRegistryKey)
    {
        var winRegistryKey = rootRegistryKey switch
        {
            RootRegistryKey.CurrentUser => Registry.CurrentUser,
            RootRegistryKey.ClassesRoot => Registry.ClassesRoot,
            RootRegistryKey.LocalMachine => Registry.LocalMachine,
            _ => throw new ArgumentOutOfRangeException(nameof(rootRegistryKey), rootRegistryKey, null)
        };
            
        return new RegistryKey(winRegistryKey);
    }
}