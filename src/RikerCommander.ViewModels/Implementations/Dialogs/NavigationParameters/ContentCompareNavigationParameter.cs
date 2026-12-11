using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class ContentCompareNavigationParameter : NavigationParameterBase
{
    public string LeftPath { get; }

    public string RightPath { get; }

    public ContentCompareNavigationParameter(string leftPath, string rightPath)
    {
        LeftPath = leftPath;
        RightPath = rightPath;
    }
}
