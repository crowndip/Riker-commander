using System.Collections.Generic;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Comparers;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;

namespace RikerCommander.ViewModels.Factories.Implementations;

public class FileSystemNodeViewModelComparerFactory : IFileSystemNodeViewModelComparerFactory
{
    public IComparer<IFileSystemNodeViewModel> Create(IFileSystemNodesSortingViewModel viewModel) =>
        new FileSystemNodesComparer(viewModel.IsSortingByAscendingEnabled, viewModel.SortingColumn);
}