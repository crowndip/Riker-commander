using System;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using ReactiveUI.Reactive;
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

public class CursorAndHelpFlow
{
    [Fact]
    public void ShowMenuKeepsTreeAndHidesSeparateTree()
    {
        var window = AvaloniaApp.GetMainWindow();
        var showMenu = window.GetVisualDescendants().OfType<Menu>()
            .SelectMany(menu => menu.Items.OfType<MenuItem>())
            .Single(item => item.Header?.ToString() == "Show");
        var showItems = showMenu.Items.OfType<MenuItem>().ToArray();

        var tree = Assert.Single(showItems, item => Equals(item.CommandParameter, MenuCommandIds.TreeView));
        Assert.Equal("Tree (Ctrl+F8)", tree.Header?.ToString());
        Assert.DoesNotContain(showItems, item => Equals(item.CommandParameter, MenuCommandIds.SeparateTree));
    }

    [Fact]
    public async Task ViewMenuAndCtrlWheelZoomWholeWindow()
    {
        var window = AvaloniaApp.GetMainWindow();
        var main = (MainWindowViewModel) window.DataContext;
        var command = (ReactiveCommand<string, Unit>) main.MenuViewModel.MenuCommand;
        var host = window.FindControl<LayoutTransformControl>("ZoomHost");
        var zoomFile = Path.Combine(MenuViewModel.GetRikerCommanderConfigurationDirectory(), "zoom.txt");
        var savedZoomFile = File.Exists(zoomFile) ? await File.ReadAllTextAsync(zoomFile) : null;
        var viewItems = window.GetVisualDescendants().OfType<Menu>().SelectMany(menu => menu.Items.OfType<MenuItem>())
            .Single(item => item.Header?.ToString() == "View").Items.OfType<MenuItem>().ToArray();
        Assert.Contains(viewItems, item => Equals(item.CommandParameter, MenuCommandIds.ZoomIn));
        Assert.Contains(viewItems, item => Equals(item.CommandParameter, MenuCommandIds.ZoomOut));
        Assert.Contains(viewItems, item => Equals(item.CommandParameter, MenuCommandIds.ResetZoom));
        try
        {
            await command.Execute(MenuCommandIds.ResetZoom).ToTask();
            Assert.Equal(1.0, main.ZoomLevel);

            await command.Execute(MenuCommandIds.ZoomIn).ToTask();
            Assert.Equal(1.1, main.ZoomLevel);
            window.UpdateLayout();
            var transform = Assert.IsType<global::Avalonia.Media.ScaleTransform>(host.LayoutTransform);
            Assert.Equal(1.1, transform.ScaleX);
            Assert.Equal(1.1, transform.ScaleY);
            Assert.Equal("1.1", (await File.ReadAllTextAsync(zoomFile)).Trim());

            var center = new global::Avalonia.Point(window.Bounds.Width / 2, window.Bounds.Height / 2);
            foreach (var owned in window.OwnedWindows.ToArray()) owned.Close();
            window.Activate();
            global::Avalonia.Headless.HeadlessWindowExtensions.MouseMove(window, center, RawInputModifiers.None);
            global::Avalonia.Headless.HeadlessWindowExtensions.MouseWheel(window, center, new global::Avalonia.Vector(0, -1), RawInputModifiers.Control);
            global::Avalonia.Headless.HeadlessWindowExtensions.MouseWheel(window, center, new global::Avalonia.Vector(0, -1), RawInputModifiers.Control);
            Assert.True(await WaitService.WaitForConditionAsync(() => main.ZoomLevel.Equals(0.9)),
                $"zoom={main.ZoomLevel} enabled={window.IsEnabled} owned={window.OwnedWindows.Count}");
            global::Avalonia.Headless.HeadlessWindowExtensions.MouseWheel(window, center, new global::Avalonia.Vector(0, 1), RawInputModifiers.Control);
            Assert.True(await WaitService.WaitForConditionAsync(() => main.ZoomLevel.Equals(1.0)));

            global::Avalonia.Headless.HeadlessWindowExtensions.MouseWheel(window, center, new global::Avalonia.Vector(0, -1), RawInputModifiers.None);
            await Task.Delay(100);
            Assert.Equal(1.0, main.ZoomLevel);
        }
        finally
        {
            await command.Execute(MenuCommandIds.ResetZoom).ToTask();
            if (savedZoomFile is null) File.Delete(zoomFile);
            else await File.WriteAllTextAsync(zoomFile, savedZoomFile);
        }
    }
    [Fact]
    public async Task ViewMenuShowsAndHidesToolbarsAndStatusBars()
    {
        var window = AvaloniaApp.GetMainWindow();
        await window.InitializationTask;
        var main = (MainWindowViewModel) window.DataContext;
        var barsFile = Path.Combine(MenuViewModel.GetRikerCommanderConfigurationDirectory(), "view-bars.txt");
        var savedBarsFile = File.Exists(barsFile) ? await File.ReadAllTextAsync(barsFile) : null;
        var items = window.GetVisualDescendants().OfType<Menu>().SelectMany(menu => menu.Items.OfType<MenuItem>())
            .Single(item => item.Header?.ToString() == "View").Items.OfType<MenuItem>().ToArray();
        MenuItem Item(string header) => items.Single(item => item.Header?.ToString() == header);
        var names = new[]
        {
            "Button Bar", "Toolbar", "Drive Bar", "Favourites Bar", "Tab Bar", "Selection Status Bar", "Function Key Bar", "Command Line"
        };
        var originalVisibility = names.ToDictionary(name => name, name => Item(name).IsChecked);
        try
        {
            foreach (var name in names) Item(name).IsChecked = true;
            Assert.All(names, name => Assert.True(Item(name).IsChecked));
            var tabs = window.GetVisualDescendants().OfType<global::RikerCommander.Views.Main.Controls.Tabs.TabsListView>().ToArray();
            var functionKeys = window.GetVisualDescendants().OfType<OperationsView>().Single();
            Assert.All(tabs, view => Assert.True(view.IsEffectivelyVisible));
            Assert.True(functionKeys.IsEffectivelyVisible);

            Item("Tab Bar").IsChecked = false;
            Item("Function Key Bar").IsChecked = false;
            Assert.False(main.IsTabBarVisible);
            Assert.False(main.IsFunctionKeyBarVisible);
            Assert.All(tabs, view => Assert.False(view.IsEffectivelyVisible));
            Assert.False(functionKeys.IsEffectivelyVisible);
            Assert.Contains("TabBar=false", await File.ReadAllTextAsync(barsFile));
            Assert.True(main.IsPlacesRowVisible);

            foreach (var name in new[] {"Toolbar", "Drive Bar", "Favourites Bar"})
            {
                Item(name).IsChecked = false;
            }
            Assert.False(main.IsPlacesRowVisible);
            Assert.False(Item("Toolbar").IsChecked);
        }
        finally
        {
            foreach (var name in names)
            {
                Item(name).IsChecked = originalVisibility[name];
            }
            if (savedBarsFile is null) File.Delete(barsFile);
            else await File.WriteAllTextAsync(barsFile, savedBarsFile);
        }
        Assert.All(names, name => Assert.Equal(originalVisibility[name], Item(name).IsChecked));
    }

    [Fact]
    public async Task HelpShowsHighLevelBacklogInsteadOfExternalWebsite()
    {
        var window = AvaloniaApp.GetMainWindow();
        var main = (MainWindowViewModel) window.DataContext;
        var items = window.GetVisualDescendants().OfType<Menu>().SelectMany(menu => menu.Items.OfType<MenuItem>())
            .SelectMany(item => item.Items.OfType<MenuItem>()).ToArray();
        Assert.DoesNotContain(items, item => item.Header?.ToString()?.Contains("Total Commander", StringComparison.OrdinalIgnoreCase) == true);
        var backlog = Assert.Single(items, item => item.Header?.ToString() == "Not yet implemented");
        Assert.Equal(MenuCommandIds.NotYetImplemented, backlog.CommandParameter);
        var pending = ((ReactiveCommand<string, Unit>) main.MenuViewModel.MenuCommand).Execute(MenuCommandIds.NotYetImplemented).ToTask();
        Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<MissingFeaturesDialog>().Any()));
        var dialog = window.OwnedWindows.OfType<MissingFeaturesDialog>().Single();
        try
        {
            var model = Assert.IsType<MissingFeaturesDialogViewModel>(dialog.DataContext);
            Assert.Contains("read-only", model.Scope);
            Assert.Contains("deferred", model.Scope);
            Assert.Contains(model.Features, item => item.Contains("Windows integration"));
            Assert.Contains(model.Features, item => item.Contains("synchronization"));
            Assert.All(model.Features, item => Assert.DoesNotContain("https://", item));
            model.CloseCommand.Execute(null);
            await pending;
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
            window.Activate();
        }
    }

    [Fact]
    public async Task KeyboardCursorPreservesMarksAndSupportsToggleAndRanges()
    {
        var window = AvaloniaApp.GetMainWindow();
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().First();
        var owner = (IFilesPanelViewModel) panel.DataContext;
        var grid = panel.FindControl<DataGrid>("FilesDataGrid");
        var previous = owner.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("riker-cursor-");
        try
        {
            foreach (var name in new[] {"a.txt", "b.txt", "c.log", "temp.txt"})
                await File.WriteAllTextAsync(Path.Combine(root.FullName, name), name);
            owner.CurrentDirectory = root.FullName;
            Assert.True(await WaitService.WaitForConditionAsync(() => owner.CurrentDirectory == root.FullName &&
                !owner.IsLoading && owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 4));
            owner.Activate();
            grid.Focus();
            window.UpdateLayout();
            var nodes = owner.FileSystemNodes.Where(node => node is IFileViewModel).ToArray();
            owner.SetSelectedPaths(new[] {nodes[0].FullPath});
            owner.FocusedNode = nodes[0];
            Assert.Equal(nodes[0].FullPath, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            Assert.Equal(nodes[0].FullPath, Assert.IsAssignableFrom<IFileViewModel>(Assert.Single(grid.SelectedItems.Cast<object>())).FullPath);
            Assert.True(grid.IsKeyboardFocusWithin);
            Keyboard.PressKey(window, Key.Down);
            Assert.Equal(nodes[1].FullPath, owner.FocusedNode?.FullPath);
            Assert.Equal(nodes[0].FullPath, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            Assert.True(owner.FocusedNode.IsCursor);
            Assert.All(owner.FileSystemNodes.Where(node => node.FullPath != nodes[1].FullPath), node => Assert.False(node.IsCursor));
            window.UpdateLayout();
            var cursorBorder = Assert.Single(panel.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "CursorBorder" && border.IsVisible);
            Assert.Equal(nodes[1].FullPath, Assert.IsAssignableFrom<IFileSystemNodeViewModel>(cursorBorder.DataContext).FullPath);
            Keyboard.PressKey(window, Key.Insert);
            Assert.Equal(nodes[2].FullPath, owner.FocusedNode?.FullPath);
            Assert.Equal(nodes.Take(2).Select(node => node.FullPath).OrderBy(path => path),
                owner.SelectedFileSystemNodes.Select(node => node.FullPath).OrderBy(path => path));
            Keyboard.PressKey(window, Key.Space);
            Assert.Equal(3, owner.SelectedFileSystemNodes.Count);
            Keyboard.PressKey(window, Key.Space);
            Assert.Equal(2, owner.SelectedFileSystemNodes.Count);
            owner.SetSelectedPaths(Array.Empty<string>());
            Keyboard.PressKey(window, Key.Home);
            Assert.True(owner.FocusedNode is IDirectoryViewModel {IsParentDirectory: true});
            Keyboard.PressKey(window, Key.Insert);
            Assert.Empty(owner.SelectedFileSystemNodes);
            Assert.Equal(nodes[0].FullPath, owner.FocusedNode?.FullPath);
            Assert.True(owner.CanViewFile);
            Assert.True(owner.CanChecksum);
            Assert.True(owner.CanMultiRename);
            Keyboard.PressKey(window, Key.Down, RawInputModifiers.Shift);
            Keyboard.PressKey(window, Key.Down, RawInputModifiers.Shift);
            Assert.Equal(3, owner.SelectedFileSystemNodes.Count);
            Keyboard.PressKey(window, Key.Up, RawInputModifiers.Shift);
            Assert.Equal(nodes.Take(2).Select(node => node.FullPath).OrderBy(path => path),
                owner.SelectedFileSystemNodes.Select(node => node.FullPath).OrderBy(path => path));
            Keyboard.PressKey(window, Key.LeftShift);
            Keyboard.PressKey(window, Key.End);
            Assert.Equal(nodes[^1].FullPath, owner.FocusedNode?.FullPath);
            Assert.Equal(2, owner.SelectedFileSystemNodes.Count);
            Assert.Equal(2, grid.SelectedItems.Count);
            await ((ReactiveCommand<Unit, Unit>) owner.RefreshCommand).Execute().ToTask();
            Assert.Equal(nodes[^1].FullPath, owner.FocusedNode?.FullPath);
            Assert.Equal(nodes.Take(2).Select(node => node.FullPath).OrderBy(path => path),
                owner.SelectedFileSystemNodes.Select(node => node.FullPath).OrderBy(path => path));
            Assert.Equal(2, grid.SelectedItems.Count);
        }
        finally
        {
            owner.CurrentDirectory = previous;
            await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == previous);
            root.Delete(true);
        }
    }

    [Fact]
    public async Task InversionFlipsFilesAndDirectories()
    {
        var window = AvaloniaApp.GetMainWindow();
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().First();
        var owner = (IFilesPanelViewModel) panel.DataContext;
        var grid = panel.FindControl<DataGrid>("FilesDataGrid");
        var previous = owner.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("riker-invert-");
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(root.FullName, "folder"));
            var file = Path.Combine(root.FullName, "a.txt");
            await File.WriteAllTextAsync(file, "a");
            owner.CurrentDirectory = root.FullName;
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading &&
                owner.FileSystemNodes.Any(node => node.FullPath == file) &&
                owner.FileSystemNodes.Any(node => node.FullPath == folder.FullName)));
            owner.Activate();
            grid.Focus();
            owner.SetSelectedPaths(new[] {folder.FullName});
            owner.InvertSelectionCommand.Execute(null);
            Assert.Equal(file, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            owner.InvertSelectionCommand.Execute(null);
            Assert.Equal(folder.FullName, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            Keyboard.PressKey(window, Key.Multiply, RawInputModifiers.Shift);
            Assert.Equal(file, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            Assert.Equal(file, Assert.IsAssignableFrom<IFileViewModel>(Assert.Single(grid.SelectedItems.Cast<object>())).FullPath);
            Keyboard.PressKey(window, Key.Multiply, RawInputModifiers.None);
            Assert.Equal(folder.FullName, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            var rows = grid.GetVisualDescendants().OfType<DataGridRow>()
                .Where(row => row.DataContext is IFileSystemNodeViewModel node &&
                              (node.FullPath == file || node.FullPath == folder.FullName))
                .ToArray();
            Assert.Equal(2, rows.Length);
            Assert.All(rows, row => Assert.Equal(
                ((IFileSystemNodeViewModel) row.DataContext).FullPath == folder.FullName,
                row.Classes.Contains(":selected")));
        }
        finally
        {
            owner.CurrentDirectory = previous;
            await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == previous);
            root.Delete(true);
        }
    }

    [Fact]
    public async Task ProgramsFilterRemainsLiveForFilesystemChanges()
    {
        var window = AvaloniaApp.GetMainWindow();
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().First();
        var owner = (IFilesPanelViewModel) panel.DataContext;
        var previous = owner.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("riker-programs-");
        var programName = OperatingSystem.IsWindows() ? "run.exe" : "run.sh";
        var newProgramName = OperatingSystem.IsWindows() ? "new-tool.cmd" : "new-tool.sh";
        try
        {
            var programPath = Path.Combine(root.FullName, programName);
            await File.WriteAllTextAsync(programPath, "program");
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(programPath, UnixFileMode.UserExecute | UnixFileMode.UserRead | UnixFileMode.UserWrite);
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "notes.txt"), "document");
            owner.CurrentDirectory = root.FullName;
            Assert.True(await WaitService.WaitForConditionAsync(() => owner.CurrentDirectory == root.FullName &&
                !owner.IsLoading && owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 2));
            owner.Activate();

            owner.ShowProgramsOnlyCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading &&
                owner.FileSystemNodes.OfType<IFileViewModel>().Select(file => file.FullName)
                    .SequenceEqual(new[] {programName})));

            var newProgramPath = Path.Combine(root.FullName, newProgramName);
            await File.WriteAllTextAsync(newProgramPath, "program");
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(newProgramPath, UnixFileMode.UserExecute | UnixFileMode.UserRead | UnixFileMode.UserWrite);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                owner.FileSystemNodes.OfType<IFileViewModel>().Any(file => file.FullName == newProgramName)));
            Assert.DoesNotContain(owner.FileSystemNodes.OfType<IFileViewModel>(), file => file.FullName == "notes.txt");

            owner.ShowAllFilesCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading &&
                owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 3));
        }
        finally
        {
            owner.ShowAllFilesCommand.Execute(null);
            owner.CurrentDirectory = previous;
            await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == previous);
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CustomFilterAndGroupSelectionShareIncludeExcludeMasks()
    {
        var window = AvaloniaApp.GetMainWindow();
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().First();
        var owner = (IFilesPanelViewModel) panel.DataContext;
        var previous = owner.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("riker-masks-");
        try
        {
            foreach (var name in new[] {"a.txt", "b.log", "temp.txt", "c.bin"})
                await File.WriteAllTextAsync(Path.Combine(root.FullName, name), name);
            owner.CurrentDirectory = root.FullName;
            Assert.True(await WaitService.WaitForConditionAsync(() => owner.CurrentDirectory == root.FullName &&
                !owner.IsLoading && owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 4));
            owner.Activate();
            var menu = ((MainWindowViewModel) window.DataContext).MenuViewModel;
            foreach (var action in new[] {MenuCommandIds.SelectGroup, MenuCommandIds.CustomFilter})
            {
                var pending = ((ReactiveCommand<string, Unit>) menu.MenuCommand).Execute(action).ToTask();
                Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<TextInputDialog>().Any()));
                var dialog = window.OwnedWindows.OfType<TextInputDialog>().Single();
                var options = (TextInputDialogViewModel) dialog.DataContext;
                options.Text = "*.txt;*.log|temp*";
                options.ConfirmCommand.Execute(null);
                await pending;
                if (action == MenuCommandIds.SelectGroup)
                    Assert.Equal(new[] {"a.txt", "b.log"}, owner.SelectedFileSystemNodes.Select(node => node.FullName).OrderBy(name => name));
            }
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 2));
            Assert.Equal(new[] {"a.txt", "b.log"}, owner.FileSystemNodes.OfType<IFileViewModel>().Select(node => node.FullName).OrderBy(name => name));
            owner.ShowAllFilesCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 4));
        }
        finally
        {
            owner.ShowAllFilesCommand.Execute(null);
            owner.CurrentDirectory = previous;
            await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == previous);
            root.Delete(true);
        }
    }
}
