using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class OpenRemoveDialogStep
{
    public static void OpenRemoveDialog(MainWindow window) => Keyboard.PressKey(window, Key.F8);

    public static void OpenPermanentRemoveDialog(MainWindow window) =>
        Keyboard.PressKey(window, Key.Back, RawInputModifiers.Control);
}