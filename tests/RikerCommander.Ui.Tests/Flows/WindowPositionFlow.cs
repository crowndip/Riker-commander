using System;
using Avalonia.Controls;
using RikerCommander.Avalonia.Implementations;
using RikerCommander.Avalonia.Models;
using RikerCommander.Ui.Tests.Common;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class WindowPositionFlow
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RestoreAndCapturePreserveNormalBoundsAndWindowState(bool maximized)
    {
        var mainWindow = AvaloniaApp.GetMainWindow();
        var window = new Window {Width = 700, Height = 500, ShowInTaskbar = false};
        try
        {
            window.Show();
            var service = new WindowPositionService();
            service.Attach(window);
            var saved = new WindowGeometry(50, 60, 500, 350, maximized);

            service.Restore(saved);

            Assert.Equal(maximized ? WindowState.Maximized : WindowState.Normal, window.WindowState);
            Assert.Equal(saved, service.Capture());
            window.WindowState = WindowState.Minimized;
            Assert.Equal(saved, service.Capture());
        }
        finally
        {
            window.Close();
            mainWindow.Activate();
            mainWindow.UpdateLayout();
        }
    }
}
