using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class DirectoryHotlistNavigationParameter : NavigationParameterBase
{
    public string CurrentDirectory { get; }

    public DirectoryHotlistNavigationParameter(string currentDirectory)
    {
        CurrentDirectory = currentDirectory;
    }
}
