using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class FocusDirectorySelectorStep
{
    public static void FocusDirectorySelector(MainWindow window) =>
        Keyboard.PressKey(window, Key.L, RawInputModifiers.Control);
}