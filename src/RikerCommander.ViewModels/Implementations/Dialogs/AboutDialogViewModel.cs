using System.Windows.Input;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Configuration;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public class AboutDialogViewModel : DialogViewModelBase
{
    private readonly IResourceOpeningService _resourceOpeningService;
    private readonly AboutDialogConfiguration _aboutDialogConfiguration;

    public string ApplicationVersion { get; }

    public string Maintainers => string.Join(", ", _aboutDialogConfiguration.Maintainers);

    public ICommand OpenRepositoryCommand { get; }

    public AboutDialogViewModel(
        IApplicationVersionProvider applicationVersionProvider,
        IResourceOpeningService resourceOpeningService,
        AboutDialogConfiguration aboutDialogConfiguration)
    {
        _resourceOpeningService = resourceOpeningService;
        _aboutDialogConfiguration = aboutDialogConfiguration;

        ApplicationVersion = applicationVersionProvider.Version;
        OpenRepositoryCommand = ReactiveCommand.Create(OpenRepository);
    }

    private void OpenRepository() => _resourceOpeningService.Open(_aboutDialogConfiguration.RepositoryUrl);
}