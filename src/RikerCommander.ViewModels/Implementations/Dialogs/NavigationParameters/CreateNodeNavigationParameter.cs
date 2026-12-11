using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public class CreateNodeNavigationParameter : NavigationParameterBase
{
    public string DirectoryPath { get; }

    public CreateNodeNavigationParameter(string directoryPath)
    {
        DirectoryPath = directoryPath;
    }
}