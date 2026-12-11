using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.ViewModels.Configuration;

public class ThemesNamesConfiguration
{
    public Dictionary<Theme, string> ThemeToResourceMapping { get; set; }
}