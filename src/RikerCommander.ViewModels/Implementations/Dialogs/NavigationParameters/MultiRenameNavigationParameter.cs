using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.MultiRename;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class MultiRenameNavigationParameter : NavigationParameterBase
{
    public MultiRenameNavigationParameter(IReadOnlyList<MultiRenameItem> items)
    {
        Items = items;
    }

    public IReadOnlyList<MultiRenameItem> Items { get; }
}
