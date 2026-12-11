using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Logging;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.Views;
using RikerCommander.Views.Main;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class MainWindowBindingFlow
{
    [Fact]
    public void ConstructingMainWindowDoesNotLogBindingErrors()
    {
        var dataContext = AvaloniaApp.GetMainWindow().DataContext;
        var previousSink = Logger.Sink;
        var sink = new CapturingSink();
        Logger.Sink = sink;
        MainWindow window = null;
        try
        {
            window = new MainWindow(dataContext);
            window.UpdateLayout();
        }
        finally
        {
            Logger.Sink = previousSink;
            if (window is not null)
            {
                // Release view subscriptions to the shared view models.
                window.DataContext = null;
            }
        }

        Assert.Empty(sink.Messages);
    }

    [Fact]
    public void ViewButtonUsesProviderAwareViewCommand()
    {
        var mainWindow = AvaloniaApp.GetMainWindow();
        var viewModel = (MainWindowViewModel) mainWindow.DataContext;
        var viewButton = mainWindow.GetVisualDescendants().OfType<OperationsView>().Single()
            .FindControl<Button>("ViewFileButton");

        Assert.NotNull(viewButton.Command);
        Assert.Same(viewModel.MenuViewModel.MenuCommand, viewButton.Command);
        Assert.Equal(MenuCommandIds.View, viewButton.CommandParameter);
    }

    private sealed class CapturingSink : ILogSink
    {
        public List<string> Messages { get; } = new();

        public bool IsEnabled(LogEventLevel level, string area) =>
            area == LogArea.Binding && level >= LogEventLevel.Warning;

        public void Log(LogEventLevel level, string area, object source, string messageTemplate) =>
            Log(level, area, source, messageTemplate, Array.Empty<object>());

        public void Log(LogEventLevel level, string area, object source, string messageTemplate,
            params object[] propertyValues)
        {
            if (IsEnabled(level, area))
            {
                Messages.Add($"{source}: {messageTemplate} [{string.Join(", ", propertyValues.Select(value => value?.ToString()))}]");
            }
        }
    }
}
