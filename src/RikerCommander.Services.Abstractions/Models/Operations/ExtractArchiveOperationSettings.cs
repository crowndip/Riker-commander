using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Models.Operations;

public class ExtractArchiveOperationSettings
{
    public string InputTopLevelFile { get; }

    public string TargetDirectory { get; }

    public ArchiveType ArchiveType { get; }

    public IReadOnlyCollection<string> SelectedEntries { get; }

    public ExtractArchiveOperationSettings(
        string inputTopLevelFile,
        string targetDirectory,
        ArchiveType archiveType,
        IReadOnlyCollection<string> selectedEntries = null)
    {
        InputTopLevelFile = inputTopLevelFile;
        TargetDirectory = targetDirectory;
        ArchiveType = archiveType;
        SelectedEntries = selectedEntries;
    }
}