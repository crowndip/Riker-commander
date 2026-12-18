using System.Threading.Tasks;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Properties;
using RikerCommander.ViewModels.Interfaces.Behaviors;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Implementations.Behaviors;

public class DirectoryPropertiesBehavior : IFileSystemNodePropertiesBehavior
{
    private readonly IDialogService _dialogService;
    private readonly IShellPropertiesService _shellPropertiesService;

    public DirectoryPropertiesBehavior(IDialogService dialogService, IShellPropertiesService shellPropertiesService)
    {
        _dialogService = dialogService;
        _shellPropertiesService = shellPropertiesService;
    }

    public async Task ShowPropertiesAsync(string directoryPath)
    {
        if (_shellPropertiesService.TryShowProperties(directoryPath))
        {
            return;
        }

        var parameter = new FileSystemNodeNavigationParameter(directoryPath);
        await _dialogService.ShowDialogAsync(nameof(DirectoryInformationDialogViewModel), parameter);
    }
}