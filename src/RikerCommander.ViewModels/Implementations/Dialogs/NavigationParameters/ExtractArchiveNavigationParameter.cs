using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class ExtractArchiveNavigationParameter : NavigationParameterBase
{
    public string ArchivePath { get; }

    public IReadOnlyList<ArchiveEntryInfo> Entries { get; }

    public ExtractArchiveNavigationParameter(string archivePath, IReadOnlyList<ArchiveEntryInfo> entries)
    {
        ArchivePath = archivePath;
        Entries = entries;
    }
}