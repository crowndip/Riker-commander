using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class ChecksumNavigationParameter : NavigationParameterBase
{
    public ChecksumNavigationParameter(
        string currentDirectory,
        IReadOnlyList<string> selectedFiles,
        bool verificationMode = false)
    {
        CurrentDirectory = currentDirectory;
        SelectedFiles = selectedFiles;
        VerificationMode = verificationMode;
    }

    public string CurrentDirectory { get; }

    public IReadOnlyList<string> SelectedFiles { get; }

    public bool VerificationMode { get; }
}
