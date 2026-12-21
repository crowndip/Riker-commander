using System.Collections.Generic;
using System.Linq;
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
    public IReadOnlyList<string> SourcePaths { get; }
    public bool Recursive { get; }

    public PrintNavigationParameter(PrintSourceKind sourceKind, string sourcePath, bool recursive = false)
        : this(sourceKind, new[] {sourcePath}, recursive)
    {
    }

    public PrintNavigationParameter(PrintSourceKind sourceKind, IEnumerable<string> sourcePaths, bool recursive = false)
    {
        SourcePaths = (sourcePaths ?? Enumerable.Empty<string>()).Where(path => !string.IsNullOrWhiteSpace(path)).ToArray();
        SourcePath = SourcePaths.FirstOrDefault();
        SourceKind = sourceKind;
        Recursive = recursive;
    }
}
