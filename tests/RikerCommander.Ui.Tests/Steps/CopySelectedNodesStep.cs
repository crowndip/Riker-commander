using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class CopySelectedNodesStep
{
    public static void CopySelectedNodes(MainWindow window) =>
        Keyboard.PressKey(window, Key.F5);
}