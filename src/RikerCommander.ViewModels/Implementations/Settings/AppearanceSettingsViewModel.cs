using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Interfaces.Settings;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Settings;

public partial class AppearanceSettingsViewModel : ViewModelBase, ISettingsViewModel
{
    private readonly IAppearanceSettingsService _appearanceSettingService;
    private bool _initialShowKeyboardShortcuts;

    private bool _isActivated;

    [Reactive] private bool _showKeyboardShortcuts;


    public bool IsChanged => _initialShowKeyboardShortcuts != ShowKeyboardShortcuts;

    public AppearanceSettingsViewModel(
        IAppearanceSettingsService appearanceSettingService)
    {
        _appearanceSettingService = appearanceSettingService;
    }

    public void Activate()
    {
        if (_isActivated)
        {
            return;
        }

        _isActivated = true;

        var model = _appearanceSettingService.GetAppearanceSettings();
        ShowKeyboardShortcuts = _initialShowKeyboardShortcuts = model.ShowKeyboardShortcuts;
    }

    public void SaveChanges()
    {
        var model = new AppearanceSettingsModel(ShowKeyboardShortcuts);

        _appearanceSettingService.SaveAppearanceSettings(model);
    }
}