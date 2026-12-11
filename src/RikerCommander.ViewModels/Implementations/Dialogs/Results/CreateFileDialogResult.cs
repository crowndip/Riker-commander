using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public class CreateFileDialogResult : DialogResultBase
{
    public string FileName { get; }

    public CreateFileDialogResult(string fileName)
    {
        FileName = fileName;
    }
}