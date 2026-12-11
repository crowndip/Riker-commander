using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public class CreateDirectoryDialogResult : DialogResultBase
{
    public string DirectoryName { get; }

    public CreateDirectoryDialogResult(string directoryName)
    {
        DirectoryName = directoryName;
    }
}