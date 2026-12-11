using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Abstractions;

public interface IAppearanceSettingsService
{
    AppearanceSettingsModel GetAppearanceSettings();

    void SaveAppearanceSettings(AppearanceSettingsModel appearanceSettingsModel);
}