using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public class CreateArchiveDialogResult : DialogResultBase
{
    public string ArchivePath { get; }

    public ArchiveType ArchiveType { get; }

    public CreateArchiveDialogResult(
        string archivePath,
        ArchiveType archiveType)
    {
        ArchivePath = archivePath;
        ArchiveType = archiveType;
    }
}