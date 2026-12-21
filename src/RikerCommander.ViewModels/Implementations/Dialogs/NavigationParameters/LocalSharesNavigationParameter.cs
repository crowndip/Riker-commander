using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class LocalSharesNavigationParameter : NavigationParameterBase
{
    public string CurrentDirectory { get; }

    public LocalSharesNavigationParameter(string currentDirectory)
    {
        CurrentDirectory = currentDirectory;
    }
}
