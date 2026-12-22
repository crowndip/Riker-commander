using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class DuplicateFinderNavigationParameter : NavigationParameterBase
{
    public DuplicateFinderNavigationParameter(IReadOnlyList<string> searchPaths)
    {
        SearchPaths = searchPaths ?? System.Array.Empty<string>();
    }

    public IReadOnlyList<string> SearchPaths { get; }
}
