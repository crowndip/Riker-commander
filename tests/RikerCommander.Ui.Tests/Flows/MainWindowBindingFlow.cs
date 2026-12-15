using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Logging;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using Moq;
using RikerCommander.Views;
using RikerCommander.Views.Main;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class MainWindowBindingFlow
{
    [Fact]
    public async Task WindowIsDisplayedBeforeEitherPaneLoadsAndDrivesRefreshAfterwards()
    {
        var existing = (MainWindowViewModel) AvaloniaApp.GetMainWindow().DataContext;
        var left = new Mock<IFilesPanelViewModel> { DefaultValue = DefaultValue.Mock };
        var right = new Mock<IFilesPanelViewModel> { DefaultValue = DefaultValue.Mock };
        var drives = new Mock<IDrivesListViewModel>();
        var leftStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var rightStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePanes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drivesStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var mediator = new FilesOperationsMediator(Mock.Of<IDirectoryService>());
        foreach (var panel in new[] { left, right })
        {
            panel.SetupGet(model => model.SelectedFileSystemNodes).Returns(new List<IFileSystemNodeViewModel>());
            panel.SetupGet(model => model.FileSystemNodes).Returns(Array.Empty<IFileSystemNodeViewModel>());
        }
        var menu = new MenuViewModel(Mock.Of<IApplicationCloser>(), Mock.Of<IDialogService>());
        var main = new MainWindowViewModel(mediator, existing.OperationsViewModel, left.Object, right.Object,
            menu, existing.OperationsStateViewModel, existing.TopOperationsViewModel, drives.Object,
            existing.FavouriteDirectoriesListViewModel, Mock.Of<IFileViewerService>());
        var window = new MainWindow(main);
        left.Setup(panel => panel.InitializeAsync()).Callback(() =>
        {
            Assert.True(window.IsVisible);
            Assert.True(window.Bounds.Width > 0);
            leftStarted.SetResult();
        }).Returns(releasePanes.Task);
        right.Setup(panel => panel.InitializeAsync()).Callback(() =>
        {
            Assert.True(window.IsVisible);
            rightStarted.SetResult();
        }).Returns(releasePanes.Task);
        drives.Setup(model => model.InitializeAsync(It.IsAny<IReadOnlyCollection<string>>()))
            .Callback(() => drivesStarted.SetResult()).Returns(Task.CompletedTask);
        var openedBeforeLoading = false;
        window.Opened += (_, _) =>
        {
            openedBeforeLoading = !leftStarted.Task.IsCompleted && !rightStarted.Task.IsCompleted;
        };

        try
        {
            left.Verify(panel => panel.InitializeAsync(), Times.Never);
            right.Verify(panel => panel.InitializeAsync(), Times.Never);
            window.Show();
            Assert.True(openedBeforeLoading);
            await Task.WhenAll(leftStarted.Task, rightStarted.Task).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(window.IsVisible);
            Assert.False(drivesStarted.Task.IsCompleted);
            releasePanes.SetResult();
            await drivesStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await window.InitializationTask;
            left.Verify(panel => panel.InitializeAsync(), Times.Once);
            right.Verify(panel => panel.InitializeAsync(), Times.Once);
            Assert.Empty(main.DirectoryTreeRoots);
        }
        finally
        {
            releasePanes.TrySetResult();
            window.Close();
        }
    }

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
