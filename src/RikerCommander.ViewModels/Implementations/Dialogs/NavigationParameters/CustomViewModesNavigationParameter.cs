using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class CustomViewModesNavigationParameter : NavigationParameterBase
{
    public string ConfigurationPath { get; }
    public string CurrentDirectory { get; }

    public CustomViewModesNavigationParameter(string configurationPath, string currentDirectory)
    {
        ConfigurationPath = configurationPath;
        CurrentDirectory = currentDirectory;
    }
}
