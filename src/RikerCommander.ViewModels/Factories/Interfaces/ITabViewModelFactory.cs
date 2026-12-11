using RikerCommander.Services.Abstractions.Models.State;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface ITabViewModelFactory
{
    ITabViewModel Create(IFilePanelDirectoryObserver observer, TabStateModel tabModel);
}