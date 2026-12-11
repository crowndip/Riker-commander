using System;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Moq;
using ReactiveUI.Reactive;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.ViewModels.Services.Interfaces;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.Views.Dialogs;
using RikerCommander.Views.Main;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class MenuMarkingFlow
{
    [Theory]
    [InlineData("select")]
    [InlineData("unselect")]
    [InlineData("extension")]
    [InlineData("restore")]
    public async Task MenuMarksAreVisibleAndPreviousSelectionCanBeRestored(string operation)
    {
        var window = AvaloniaApp.GetMainWindow();
        var view = window.GetVisualDescendants().OfType<FilesPanelView>().First();
        var owner = (IFilesPanelViewModel) view.DataContext;
        var grid = view.FindControl<DataGrid>("FilesDataGrid");
        var previousDirectory = owner.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("riker-marking-ui-");
        TextInputDialog dialog = null;
        try
        {
            foreach (var name in new[] {"a.txt", "b.txt", "c.log"})
            {
                await File.WriteAllTextAsync(Path.Combine(root.FullName, name), name);
            }
            owner.CurrentDirectory = root.FullName;
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading &&
                owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 3));
            owner.Activate();
            var menu = (MenuViewModel) ((MainWindowViewModel) window.DataContext).MenuViewModel;
            var textFile = owner.FileSystemNodes.Single(node => node.FullName == "b.txt");
            grid.SelectedItem = textFile;
            Assert.Same(textFile, owner.FocusedNode);
            owner.SetSelectedPaths(operation == "unselect"
                ? owner.FileSystemNodes.OfType<IFileViewModel>().Select(node => node.FullPath)
                : new[] {Path.Combine(root.FullName, "c.log")});

            if (operation is "select" or "unselect")
            {
                var pending = ((ReactiveCommand<string, Unit>) menu.MenuCommand)
                    .Execute(operation == "select" ? MenuCommandIds.SelectGroup : MenuCommandIds.UnselectGroup).ToTask();
                Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<TextInputDialog>().Any()));
                dialog = window.OwnedWindows.OfType<TextInputDialog>().Single();
                var options = (TextInputDialogViewModel) dialog.DataContext;
                options.Text = "*.txt";
                options.ConfirmCommand.Execute(null);
                await pending;
                Assert.Empty(window.OwnedWindows.OfType<TextInputDialog>());
            }
            else if (operation == "extension")
            {
                Assert.Same(textFile, owner.FocusedNode);
                owner.SelectByExtensionCommand.Execute(null);
            }
            else
            {
                owner.SelectAllCommand.Execute(null);
                Assert.Equal(3, grid.SelectedItems.Count);
                owner.RestoreSelectionCommand.Execute(null);
            }

            var expected = operation is "unselect" or "restore" ? new[] {"c.log"} : new[] {"a.txt", "b.txt", "c.log"};
            Assert.Equal(expected, owner.SelectedFileSystemNodes.Select(node => node.FullName).OrderBy(name => name));
            Assert.Equal(expected, grid.SelectedItems.Cast<IFileSystemNodeViewModel>().Select(node => node.FullName).OrderBy(name => name));
            Assert.All(grid.GetVisualDescendants().OfType<DataGridRow>().Where(row =>
                row.DataContext is IFileSystemNodeViewModel node && expected.Contains(node.FullName)), row => Assert.True(row.IsSelected));
        }
        finally
        {
            if (dialog?.IsVisible == true)
            {
                ((TextInputDialogViewModel) dialog.DataContext).CloseCommand.Execute(null);
            }
            owner.UnselectAllCommand.Execute(null);
            owner.CurrentDirectory = previousDirectory;
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == previousDirectory));
            root.Delete(true);
        }
    }

    [Fact]
    public async Task LoadingSavedSelectionUpdatesTheVisibleGrid()
    {
        var window = AvaloniaApp.GetMainWindow();
        var view = window.GetVisualDescendants().OfType<FilesPanelView>().First();
        var owner = (IFilesPanelViewModel) view.DataContext;
        var previousDirectory = owner.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("riker-load-marks-ui-");
        try
        {
            var wanted = Path.Combine(root.FullName, "wanted.txt");
            var unwanted = Path.Combine(root.FullName, "unwanted.txt");
            var list = Path.Combine(root.FullName, "selection.txt");
            await File.WriteAllTextAsync(wanted, "wanted");
            await File.WriteAllTextAsync(unwanted, "unwanted");
            await File.WriteAllTextAsync(list, "\"wanted.txt\"\nmissing.txt\n");
            owner.CurrentDirectory = root.FullName;
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading &&
                owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 3));
            owner.Activate();
            owner.SetSelectedPaths(new[] {unwanted});
            var mediator = new Mock<IFilesOperationsMediator>();
            mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(owner);
            var picker = new Mock<ISystemDialogService>();
            picker.Setup(value => value.OpenFileAsync(It.IsAny<string>())).ReturnsAsync(list);
            var menu = new MenuViewModel(Mock.Of<IApplicationCloser>(), Mock.Of<IDialogService>(),
                mediator.Object, null, null, picker.Object, null, null, null, null);

            await ((ReactiveCommand<string, Unit>) menu.MenuCommand).Execute(MenuCommandIds.LoadSelectionFromFile);

            Assert.Equal(wanted, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            var grid = view.FindControl<DataGrid>("FilesDataGrid");
            Assert.Equal(wanted, Assert.Single(grid.SelectedItems.Cast<IFileSystemNodeViewModel>()).FullPath);
            Assert.All(grid.GetVisualDescendants().OfType<DataGridRow>().Where(row =>
                row.DataContext is IFileSystemNodeViewModel node && node.FullPath == wanted), row => Assert.True(row.IsSelected));
        }
        finally
        {
            owner.UnselectAllCommand.Execute(null);
            owner.CurrentDirectory = previousDirectory;
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == previousDirectory));
            root.Delete(true);
        }
    }

    [Theory]
    [InlineData("Shift+F6", MenuCommandIds.RenameInline)]
    [InlineData("Shift+Alt+F3", MenuCommandIds.View)]
    [InlineData("Alt+Shift+F9", MenuCommandIds.TestArchives)]
    [InlineData("Alt+F2", MenuCommandIds.EqualizePanels)]
    public void AdvertisedMenuShortcutIsWired(string gestureText, string route)
    {
        var window = AvaloniaApp.GetMainWindow();
        var gesture = KeyGesture.Parse(gestureText);
        var binding = Assert.Single(window.KeyBindings, item => item.Gesture.Key == gesture.Key &&
            item.Gesture.KeyModifiers == gesture.KeyModifiers);

        Assert.Same(((MenuViewModel) ((MainWindowViewModel) window.DataContext).MenuViewModel).MenuCommand, binding.Command);
        Assert.Equal(route, binding.CommandParameter);
    }
}
