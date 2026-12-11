using System.Threading.Tasks;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Properties;
using RikerCommander.ViewModels.Interfaces.Behaviors;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Implementations.Behaviors;

public class DirectoryPropertiesBehavior : IFileSystemNodePropertiesBehavior
{
    private readonly IDialogService _dialogService;

    public DirectoryPropertiesBehavior(IDialogService dialogService)
    {
        _dialogService = dialogService;
    }

    public async Task ShowPropertiesAsync(string directoryPath)
    {
        var parameter = new FileSystemNodeNavigationParameter(directoryPath);

        await _dialogService.ShowDialogAsync(nameof(DirectoryInformationDialogViewModel), parameter);
    }
}