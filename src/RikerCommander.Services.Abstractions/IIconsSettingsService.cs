using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.Services.Abstractions;

public interface IIconsSettingsService
{
    IconsSettingsModel GetIconsSettings();

    void SaveIconsSettings(IconsSettingsModel iconsSettingsModel);
}