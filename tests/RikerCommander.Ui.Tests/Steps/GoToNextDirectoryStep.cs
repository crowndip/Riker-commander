using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class GoToNextDirectoryStep
{
    public static void GoToNextDirectory(MainWindow window) =>
        Keyboard.PressKey(window, Key.Right);
}