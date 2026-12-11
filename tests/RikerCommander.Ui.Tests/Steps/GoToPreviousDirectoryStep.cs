using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class GoToPreviousDirectoryStep
{
    public static void GoToPreviousDirectory(MainWindow window) =>
        Keyboard.PressKey(window, Key.Left);
}