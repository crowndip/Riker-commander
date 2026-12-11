using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class FtpConnectionsNavigationParameter : NavigationParameterBase
{
    public string ConfigurationPath { get; }
    public bool ConnectMode { get; }

    public FtpConnectionsNavigationParameter(string configurationPath, bool connectMode)
    {
        ConfigurationPath = configurationPath;
        ConnectMode = connectMode;
    }
}
