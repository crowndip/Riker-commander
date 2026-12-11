using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class MoveSelectedNodesStep
{
    public static void MoveSelectedNodes(MainWindow window) =>
        Keyboard.PressKey(window, Key.F6);
}