using System;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class FtpConnectionsDialogResult : DialogResultBase
{
    public string Name { get; }
    public Uri Uri { get; }
    public string UserName { get; }
    public string HostKeyFingerprint { get; }

    public FtpConnectionsDialogResult(string name, Uri uri, string userName, string hostKeyFingerprint)
    {
        Name = name;
        Uri = uri;
        UserName = userName;
        HostKeyFingerprint = hostKeyFingerprint;
    }
}
