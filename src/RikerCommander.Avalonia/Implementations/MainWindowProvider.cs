using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using RikerCommander.Avalonia.Interfaces;

namespace RikerCommander.Avalonia.Implementations;

public class MainWindowProvider : IMainWindowProvider
{
    public Window GetMainWindow()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            return lifetime.MainWindow;
        }

        throw new InvalidOperationException("A desktop application lifetime is required to access the main window.");
    }
}