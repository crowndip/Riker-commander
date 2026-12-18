using System;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Interfaces.Settings;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Settings;

public partial class AppearanceSettingsViewModel : ViewModelBase, ISettingsViewModel
{
    private readonly IAppearanceSettingsService _appearanceSettingService;
    private bool _initialShowKeyboardShortcuts;
    private int _initialMenuImplementationFilterIndex;

    private bool _isActivated;

    [Reactive] private bool _showKeyboardShortcuts;

    // Index of the menu implementation filter; matches the order of the options in the view.
    [Reactive] private int _menuImplementationFilterIndex;

    public bool IsChanged => _initialShowKeyboardShortcuts != ShowKeyboardShortcuts ||
                             _initialMenuImplementationFilterIndex != MenuImplementationFilterIndex;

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
        MenuImplementationFilterIndex = _initialMenuImplementationFilterIndex = (int) model.MenuImplementationFilter;
    }

    public void SaveChanges()
    {
        var filter = Enum.IsDefined(typeof(MenuImplementationFilter), MenuImplementationFilterIndex)
            ? (MenuImplementationFilter) MenuImplementationFilterIndex
            : MenuImplementationFilter.FullyImplemented;
        var model = new AppearanceSettingsModel(ShowKeyboardShortcuts, filter);

        _appearanceSettingService.SaveAppearanceSettings(model);
        _initialShowKeyboardShortcuts = ShowKeyboardShortcuts;
        _initialMenuImplementationFilterIndex = MenuImplementationFilterIndex;
    }
}