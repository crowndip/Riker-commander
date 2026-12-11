using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class PortConnectionNavigationParameter : NavigationParameterBase
{
    public string InitialDirectory { get; }

    public PortConnectionNavigationParameter(string initialDirectory)
    {
        InitialDirectory = initialDirectory;
    }
}
