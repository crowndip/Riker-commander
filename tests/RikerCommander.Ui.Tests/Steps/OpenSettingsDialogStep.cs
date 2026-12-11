using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class OpenSettingsDialogStep
{
    public static void OpenSettingsDialog(MainWindow window) => Keyboard.PressKey(window, Key.F2);
}