using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public class OverwriteOptionsNavigationParameter : NavigationParameterBase
{
    public string SourceFilePath { get; }

    public string DestinationFilePath { get; }

    public bool AreMultipleFilesAvailable { get; }

    public OverwriteOptionsNavigationParameter(
        string sourceFilePath,
        string destinationFilePath,
        bool areMultipleFilesAvailable)
    {
        SourceFilePath = sourceFilePath;
        DestinationFilePath = destinationFilePath;
        AreMultipleFilesAvailable = areMultipleFilesAvailable;
    }
}