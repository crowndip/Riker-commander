using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class ChecksumNavigationParameter : NavigationParameterBase
{
    public ChecksumNavigationParameter(
        string currentDirectory,
        IReadOnlyList<string> selectedFiles)
    {
        CurrentDirectory = currentDirectory;
        SelectedFiles = selectedFiles;
    }

    public string CurrentDirectory { get; }

    public IReadOnlyList<string> SelectedFiles { get; }
}
