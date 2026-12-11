using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class ReopenClosedTabStep
{
    public static void ReopenClosedTab(MainWindow window) =>
        Keyboard.PressKey(window, Key.T, RawInputModifiers.Control | RawInputModifiers.Shift);
}