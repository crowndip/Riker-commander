using System;
using System.Net;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class FtpRemoteBrowserNavigationParameter : NavigationParameterBase
{
    public Uri RootUri { get; }
    public NetworkCredential Credential { get; }
    public string DestinationDirectory { get; }
    public bool ShowHiddenFiles { get; }
    public string HostKeyFingerprint { get; }

    public FtpRemoteBrowserNavigationParameter(Uri rootUri, NetworkCredential credential,
        string destinationDirectory, bool showHiddenFiles, string hostKeyFingerprint = null)
    {
        RootUri = rootUri;
        Credential = credential;
        DestinationDirectory = destinationDirectory;
        ShowHiddenFiles = showHiddenFiles;
        HostKeyFingerprint = hostKeyFingerprint;
    }
}
