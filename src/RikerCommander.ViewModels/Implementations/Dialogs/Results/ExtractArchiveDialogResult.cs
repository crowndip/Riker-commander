using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class ExtractArchiveDialogResult : DialogResultBase
{
    public IReadOnlyCollection<string> SelectedEntries { get; }

    public string Password { get; }

    public ExtractArchiveDialogResult(IReadOnlyCollection<string> selectedEntries, string password = null)
    {
        SelectedEntries = selectedEntries;
        Password = password;
    }
}