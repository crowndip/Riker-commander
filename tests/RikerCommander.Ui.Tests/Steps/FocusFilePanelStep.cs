using System.Threading.Tasks;
using Avalonia.Input;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Views;

namespace RikerCommander.Ui.Tests.Steps;

public static class FocusFilePanelStep
{
    public static async Task FocusFilePanelAsync(MainWindow window)
    {
        await Task.Delay(100);

        Keyboard.PressKey(window, Key.Tab);
        Keyboard.PressKey(window, Key.Down);
    }
}