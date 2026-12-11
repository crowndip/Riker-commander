using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Ui.Tests.Extensions;
using RikerCommander.Views;
using RikerCommander.Views.Dialogs;

namespace RikerCommander.Ui.Tests.Steps;

public static class CreateDirectoryStep
{
    public static void CreateDirectory(IClassicDesktopStyleApplicationLifetime app,
        MainWindow window, string directoryName)
    {
        var createDirectoryDialog = app
            .Windows
            .OfType<CreateDirectoryDialog>()
            .Single();
        var directoryNameTextBox = createDirectoryDialog
            .GetVisualDescendants()
            .OfType<TextBox>()
            .Single();

        directoryNameTextBox.SendText(directoryName);
        Keyboard.PressKey(window, Key.Enter);
    }
}