using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Models;

public class ThemeSettingsModel
{
    public Theme SelectedTheme { get; }

    public ThemeSettingsModel(Theme selectedTheme)
    {
        SelectedTheme = selectedTheme;
    }
}