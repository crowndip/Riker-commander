using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class ChangeActiveFilePanelStep
{
    public static void ChangeActiveFilePanel(MainWindow window) =>
        Keyboard.PressKey(window, Key.Tab);
}