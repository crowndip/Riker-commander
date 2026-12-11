using System.Collections.Generic;
using RikerCommander.ViewModels.Implementations.Settings.General;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface IThemeViewModelFactory
{
    IReadOnlyList<ThemeViewModel> CreateAll();
}