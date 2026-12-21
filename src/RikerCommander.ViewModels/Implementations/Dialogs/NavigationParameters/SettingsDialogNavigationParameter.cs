using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class SettingsDialogNavigationParameter : NavigationParameterBase
{
    public const int ArchivePackerTabIndex = 5;

    public int SelectedIndex { get; }

    public SettingsDialogNavigationParameter(int selectedIndex)
    {
        SelectedIndex = selectedIndex;
    }
}
