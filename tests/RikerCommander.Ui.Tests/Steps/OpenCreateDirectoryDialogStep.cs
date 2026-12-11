using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class OpenCreateDirectoryDialogStep
{
    public static void OpenCreateDirectoryDialog(MainWindow window) => Keyboard.PressKey(window, Key.F7);
}