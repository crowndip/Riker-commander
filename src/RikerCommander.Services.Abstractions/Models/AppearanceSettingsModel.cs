namespace RikerCommander.Services.Abstractions.Models;

public class AppearanceSettingsModel
{
    public bool ShowKeyboardShortcuts { get; }

    public MenuImplementationFilter MenuImplementationFilter { get; }

    public AppearanceSettingsModel(
        bool showKeyboardShortcuts,
        MenuImplementationFilter menuImplementationFilter = MenuImplementationFilter.FullyImplemented)
    {
        ShowKeyboardShortcuts = showKeyboardShortcuts;
        MenuImplementationFilter = menuImplementationFilter;
    }
}