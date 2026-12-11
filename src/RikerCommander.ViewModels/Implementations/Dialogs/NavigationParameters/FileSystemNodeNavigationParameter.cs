using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public class FileSystemNodeNavigationParameter : NavigationParameterBase
{
    public string NodePath { get; }

    public FileSystemNodeNavigationParameter(string nodePath)
    {
        NodePath = nodePath;
    }
}