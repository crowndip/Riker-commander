using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Models;

public class IconsSettingsModel
{
    public IconsType SelectedIconsType { get; }

    public IconsSettingsModel(IconsType selectedIconsType)
    {
        SelectedIconsType = selectedIconsType;
    }
}