using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class FileViewerNavigationParameter : NavigationParameterBase
{
    public FileViewerNavigationParameter(string filePath)
    {
        FilePath = filePath;
    }

    public string FilePath { get; }
}
