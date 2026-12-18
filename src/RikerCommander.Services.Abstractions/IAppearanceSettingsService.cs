using System;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Abstractions;

public interface IAppearanceSettingsService
{
    /// <summary>Raised after new appearance settings have been saved.</summary>
    event EventHandler AppearanceSettingsChanged;

    AppearanceSettingsModel GetAppearanceSettings();

    void SaveAppearanceSettings(AppearanceSettingsModel appearanceSettingsModel);
}