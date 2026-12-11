using System.Collections.Generic;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface IFileSystemNodeViewModelComparerFactory
{
    IComparer<IFileSystemNodeViewModel> Create(IFileSystemNodesSortingViewModel viewModel);
}