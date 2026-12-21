using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class NetworkConnectionsNavigationParameter : NavigationParameterBase
{
    public bool DisconnectOnly { get; }

    public NetworkConnectionsNavigationParameter(bool disconnectOnly)
    {
        DisconnectOnly = disconnectOnly;
    }
}
