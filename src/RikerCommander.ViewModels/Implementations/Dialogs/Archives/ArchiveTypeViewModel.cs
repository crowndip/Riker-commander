using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Archives;

public class ArchiveTypeViewModel : ViewModelBase
{
    public ArchiveType ArchiveType { get; }

    public string Name { get; }

    public ArchiveTypeViewModel(ArchiveType archiveType, string name)
    {
        ArchiveType = archiveType;
        Name = name;
    }
}