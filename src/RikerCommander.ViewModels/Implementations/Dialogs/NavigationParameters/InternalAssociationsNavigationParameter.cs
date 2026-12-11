using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class InternalAssociationsNavigationParameter : NavigationParameterBase
{
    public string ConfigurationPath { get; }

    public InternalAssociationsNavigationParameter(string configurationPath)
    {
        ConfigurationPath = configurationPath;
    }
}
