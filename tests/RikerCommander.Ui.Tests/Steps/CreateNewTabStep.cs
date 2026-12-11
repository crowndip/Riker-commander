using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class CreateNewTabStep
{
    public static void CreateNewTab(MainWindow window) =>
        Keyboard.PressKey(window, Key.T, RawInputModifiers.Control);
}