using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public class CreateArchiveNavigationParameter : NavigationParameterBase
{
    public string DefaultArchivePath { get; }

    public bool IsPackingSingleFile { get; }

    public CreateArchiveNavigationParameter(string defaultArchivePath, bool isPackingSingleFile)
    {
        DefaultArchivePath = defaultArchivePath;
        IsPackingSingleFile = isPackingSingleFile;
    }
}