using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class OpenAboutDialogStep
{
    public static void OpenAboutDialog(MainWindow window) => Keyboard.PressKey(window, Key.F1);
}