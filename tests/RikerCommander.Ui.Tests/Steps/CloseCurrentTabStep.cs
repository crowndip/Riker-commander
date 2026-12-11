using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class CloseCurrentTabStep
{
    public static void CloseCurrentTab(MainWindow window) =>
        Keyboard.PressKey(window, Key.W, RawInputModifiers.Control);
}