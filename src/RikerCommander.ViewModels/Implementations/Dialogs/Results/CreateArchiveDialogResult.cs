using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public class CreateArchiveDialogResult : DialogResultBase
{
    public string ArchivePath { get; }

    public ArchiveType ArchiveType { get; }

    public int CompressionLevel { get; }

    public CreateArchiveDialogResult(
        string archivePath,
        ArchiveType archiveType,
        int compressionLevel = 5)
    {
        if (compressionLevel is < 0 or > 9)
        {
            throw new System.ArgumentOutOfRangeException(nameof(compressionLevel));
        }

        ArchivePath = archivePath;
        ArchiveType = archiveType;
        CompressionLevel = compressionLevel;
    }
}