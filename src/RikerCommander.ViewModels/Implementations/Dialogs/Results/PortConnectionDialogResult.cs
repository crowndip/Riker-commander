using System;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class PortConnectionDialogResult : DialogResultBase
{
    public Uri Uri { get; }
    public string AccessCode { get; }

    public PortConnectionDialogResult(Uri uri, string accessCode)
    {
        Uri = uri;
        AccessCode = accessCode;
    }
}
