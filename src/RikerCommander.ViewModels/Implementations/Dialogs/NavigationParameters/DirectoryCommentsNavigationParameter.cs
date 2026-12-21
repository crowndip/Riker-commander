using System.Collections.Generic;
using RikerCommander.ViewModels.Implementations.Dialogs.Models;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class DirectoryCommentsNavigationParameter : NavigationParameterBase
{
    public IReadOnlyList<DirectoryCommentEntry> Entries { get; }

    public DirectoryCommentsNavigationParameter(IReadOnlyList<DirectoryCommentEntry> entries)
    {
        Entries = entries;
    }
}
