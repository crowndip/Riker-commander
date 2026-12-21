using System.Collections.Generic;
using RikerCommander.ViewModels.Implementations.Dialogs.Models;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class DirectoryCommentsDialogResult : DialogResultBase
{
    public IReadOnlyList<DirectoryCommentEntry> Entries { get; }

    public DirectoryCommentsDialogResult(IReadOnlyList<DirectoryCommentEntry> entries)
    {
        Entries = entries;
    }
}
