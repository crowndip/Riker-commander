using System.Collections.Generic;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Interfaces.Settings;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Settings;

public partial class IconsSettingsViewModel : ViewModelBase, ISettingsViewModel
{
    private readonly IIconsSettingsService _iconsSettingsService;
    private IconsType _initialIconsType;

    private bool _isActivated;

    [Reactive] private IconsType _currentIconsType;

    public IEnumerable<IconsType> IconsTypeOptions
    {
        get
        {
            return new []{ IconsType.Builtin, IconsType.Shell };
        }
    }

    public bool IsChanged => _initialIconsType != CurrentIconsType;
    
    public IconsSettingsViewModel(
        IIconsSettingsService iconsSettingsService)
    {
        _iconsSettingsService = iconsSettingsService;
    }

    public void Activate()
    {
        if (_isActivated)
        {
            return;
        }

        _isActivated = true;

        var model = _iconsSettingsService.GetIconsSettings();
        _initialIconsType = model.SelectedIconsType;
        CurrentIconsType = _initialIconsType;
    }

    public void SaveChanges()
    {
        var model = new IconsSettingsModel(CurrentIconsType);
        _iconsSettingsService.SaveIconsSettings(model);
    }
}