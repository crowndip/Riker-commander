using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.State;
using RikerCommander.ViewModels.Configuration;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Factories.Implementations;

public class TabViewModelFactory : ITabViewModelFactory
{
    private readonly IPathService _pathService;
    private readonly IDirectoryService _directoryService;
    private readonly TabConfiguration _tabConfiguration;

    public TabViewModelFactory(
        IPathService pathService,
        IDirectoryService directoryService,
        TabConfiguration tabConfiguration)
    {
        _pathService = pathService;
        _directoryService = directoryService;
        _tabConfiguration = tabConfiguration;
    }

    public ITabViewModel Create(IFilePanelDirectoryObserver observer, TabStateModel tabModel)
    {
        var fileSystemNodeViewModel = Create(tabModel.SortingSettings);

        return new TabViewModel(_pathService, _directoryService, observer, fileSystemNodeViewModel, 
            _tabConfiguration, tabModel);
    }

    private static IFileSystemNodesSortingViewModel Create(SortingSettingsStateModel sortingSettings) =>
        new FileSystemNodesSortingViewModel(sortingSettings.SortingMode, sortingSettings.IsAscending);
}