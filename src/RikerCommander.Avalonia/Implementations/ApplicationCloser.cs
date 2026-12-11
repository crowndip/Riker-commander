using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using RikerCommander.Avalonia.Interfaces;

namespace RikerCommander.Avalonia.Implementations;

public class ApplicationCloser : IApplicationCloser
{
    public void CloseApp()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            lifetime.Shutdown();
        }
    }
}