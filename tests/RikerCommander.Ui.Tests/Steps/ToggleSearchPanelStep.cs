using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class ToggleSearchPanelStep
{
    public static void ToggleSearchPanelVisibility(MainWindow window) =>
        Keyboard.PressKey(window, Key.F, RawInputModifiers.Control);
}