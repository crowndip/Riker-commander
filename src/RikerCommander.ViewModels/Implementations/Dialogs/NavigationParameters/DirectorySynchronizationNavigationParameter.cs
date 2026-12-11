using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class DirectorySynchronizationNavigationParameter : NavigationParameterBase
{
    public string LeftDirectory { get; }

    public string RightDirectory { get; }

    public DirectorySynchronizationNavigationParameter(string leftDirectory, string rightDirectory)
    {
        LeftDirectory = leftDirectory;
        RightDirectory = rightDirectory;
    }
}
