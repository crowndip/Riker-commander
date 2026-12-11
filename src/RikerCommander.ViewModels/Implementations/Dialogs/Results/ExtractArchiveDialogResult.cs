using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class ExtractArchiveDialogResult : DialogResultBase
{
    public IReadOnlyCollection<string> SelectedEntries { get; }

    public ExtractArchiveDialogResult(IReadOnlyCollection<string> selectedEntries)
    {
        SelectedEntries = selectedEntries;
    }
}