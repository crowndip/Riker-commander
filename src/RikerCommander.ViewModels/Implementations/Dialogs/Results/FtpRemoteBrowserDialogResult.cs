using System;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class FtpRemoteBrowserDialogResult : DialogResultBase
{
    public Uri CurrentUri { get; }
    public bool ShowHiddenFiles { get; }

    public FtpRemoteBrowserDialogResult(Uri currentUri, bool showHiddenFiles)
    {
        CurrentUri = currentUri;
        ShowHiddenFiles = showHiddenFiles;
    }
}
