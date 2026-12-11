using System.Collections.Generic;
using RikerCommander.ViewModels.Implementations.Dialogs.Archives;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface IArchiveTypeViewModelFactory
{
    IReadOnlyList<ArchiveTypeViewModel> CreateForSingleFile();

    IReadOnlyList<ArchiveTypeViewModel> CreateForMultipleFiles();
}