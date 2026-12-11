using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class ToggleFavouriteDirectoryStep
{
    public static void ToggleFavouriteDirectory(MainWindow window) =>
        Keyboard.PressKey(window, Key.D, RawInputModifiers.Control);
}