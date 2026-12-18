using System.Collections.Generic;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class ChangeAttributesNavigationParameter : NavigationParameterBase
{
    public IReadOnlyList<string> Paths { get; }

    public ChangeAttributesNavigationParameter(IReadOnlyList<string> paths)
    {
        Paths = paths;
    }
}
