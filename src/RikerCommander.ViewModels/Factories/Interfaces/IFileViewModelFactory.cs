using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface IFileSystemNodeViewModelFactory
{
    IFileSystemNodeViewModel Create(string path);

    IFileSystemNodeViewModel Create(FileModel fileModel);

    IFileSystemNodeViewModel Create(DirectoryModel directoryModel, bool isParentDirectory = false);
}