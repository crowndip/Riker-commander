using System.Collections.Generic;
using System.Collections.ObjectModel;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class FileTransferDialogResult : DialogResultBase
{
    public IReadOnlyDictionary<string, string> Destinations { get; }

    public TransferConflictPolicy ConflictPolicy { get; }

    /// <summary>Missing destination directory the user explicitly confirmed to create; null when none.</summary>
    public string DirectoryToCreate { get; }

    public FileTransferDialogResult(IDictionary<string, string> destinations,
        TransferConflictPolicy conflictPolicy = TransferConflictPolicy.Ask, string directoryToCreate = null)
    {
        Destinations = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(destinations));
        ConflictPolicy = conflictPolicy;
        DirectoryToCreate = directoryToCreate;
    }
}
