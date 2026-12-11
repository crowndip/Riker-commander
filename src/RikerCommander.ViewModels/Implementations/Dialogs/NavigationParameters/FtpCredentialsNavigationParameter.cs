using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

/// <summary>
/// Requests credentials for one FTP/FTPS session. Passwords are never persisted.
/// </summary>
public sealed class FtpCredentialsNavigationParameter : NavigationParameterBase
{
    public string Server { get; }
    public string InitialUserName { get; }

    public FtpCredentialsNavigationParameter(string server, string initialUserName)
    {
        Server = server;
        InitialUserName = initialUserName ?? string.Empty;
    }
}