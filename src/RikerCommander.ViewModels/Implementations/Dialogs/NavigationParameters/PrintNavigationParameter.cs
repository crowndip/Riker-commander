using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public enum PrintSourceKind
{
    File,
    DirectoryListing
}

public sealed class PrintNavigationParameter : NavigationParameterBase
{
    public PrintSourceKind SourceKind { get; }
    public string SourcePath { get; }
    public bool Recursive { get; }

    public PrintNavigationParameter(PrintSourceKind sourceKind, string sourcePath, bool recursive = false)
    {
        SourceKind = sourceKind;
        SourcePath = sourcePath;
        Recursive = recursive;
    }
}
