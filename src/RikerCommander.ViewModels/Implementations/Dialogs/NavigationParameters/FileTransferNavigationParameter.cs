using System.Collections.Generic;
using System.Linq;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class FileTransferNavigationParameter : NavigationParameterBase
{
    public IReadOnlyList<string> Sources { get; }
    public string SourceDirectory { get; }
    public string DestinationDirectory { get; }
    public bool IsMove { get; }
    public bool IsSamePanel { get; }
    public TransferConflictPolicy InitialConflictPolicy { get; }

    public FileTransferNavigationParameter(IEnumerable<string> sources, string sourceDirectory,
        string destinationDirectory, bool isMove, bool isSamePanel = false,
        TransferConflictPolicy initialConflictPolicy = TransferConflictPolicy.Ask)
    {
        Sources = sources.ToArray();
        SourceDirectory = sourceDirectory;
        DestinationDirectory = destinationDirectory;
        IsMove = isMove;
        IsSamePanel = isSamePanel;
        InitialConflictPolicy = initialConflictPolicy;
    }
}
