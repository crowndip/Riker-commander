using System;
using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class FileViewerNavigationParameter : NavigationParameterBase
{
    public FileViewerNavigationParameter(string filePath)
        : this(filePath, new[] {filePath}, 0)
    {
    }

    public FileViewerNavigationParameter(string filePath, IReadOnlyList<string> filePaths, int initialIndex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(filePaths);
        if (filePaths.Count == 0 || initialIndex < 0 || initialIndex >= filePaths.Count ||
            !string.Equals(filePath, filePaths[initialIndex], StringComparison.Ordinal))
        {
            throw new ArgumentException("The initial file must match an entry in the viewer file list.", nameof(filePaths));
        }

        FilePath = filePath;
        FilePaths = filePaths;
        InitialIndex = initialIndex;
    }

    public string FilePath { get; }

    public IReadOnlyList<string> FilePaths { get; }

    public int InitialIndex { get; }
}
