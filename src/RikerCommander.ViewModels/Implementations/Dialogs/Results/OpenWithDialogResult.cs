using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public class OpenWithDialogResult : DialogResultBase
{
    public string FileExtension { get; }

    public ApplicationModel Application { get; }

    public bool IsDefaultApplication { get; }

    public OpenWithDialogResult(string fileExtension, ApplicationModel application, bool defaultApplication)
    {
        FileExtension = fileExtension;
        Application = application;
        IsDefaultApplication = defaultApplication;
    }
}