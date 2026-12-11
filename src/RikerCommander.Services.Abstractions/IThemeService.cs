using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions;

public interface IThemeService
{
    ThemeSettingsModel GetThemeSettings();

    void SaveThemeSettings(ThemeSettingsModel themeSettingsModel);

    Theme GetCurrentTheme();
}