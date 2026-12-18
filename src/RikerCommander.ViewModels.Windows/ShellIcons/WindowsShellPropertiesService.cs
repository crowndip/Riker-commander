using System.Diagnostics;
using System.IO;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Windows.ShellIcons;

public sealed class WindowsShellPropertiesService : IShellPropertiesService
{
    public bool TryShowProperties(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return false;
        }

        var startInfo = new ProcessStartInfo(path)
        {
            Verb = "properties",
            UseShellExecute = true
        };
        Process.Start(startInfo)?.Dispose();
        return true;
    }
}
