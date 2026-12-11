using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Avalonia.Controls;
using ReactiveUI.Reactive;
using Avalonia.VisualTree;
using RikerCommander.Services.Abstractions;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.Views.Dialogs;
using RikerCommander.Views.Main;
using Splat;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class DirectoryComparisonFlow
{
    [Theory]
    [InlineData(true, false, false, 0)]
    [InlineData(false, false, false, 1)]
    [InlineData(true, true, false, 1)]
    [InlineData(true, false, true, 0)]
    public async Task CompareDialogMarksBothGridsAndKeepsOperationsScopedToActivePane(
        bool compareSizes, bool caseSensitive, bool cancel, int activeIndex)
    {
        var window = AvaloniaApp.GetMainWindow();
        var panels = window.GetVisualDescendants().OfType<FilesPanelView>().ToArray();
        var owners = panels.Select(panel => (IFilesPanelViewModel) panel.DataContext).ToArray();
        var previousDirectories = owners.Select(owner => owner.CurrentDirectory).ToArray();
        var root = Directory.CreateTempSubdirectory("riker-directory-compare-");
        var left = root.CreateSubdirectory("left");
        var right = root.CreateSubdirectory("right");
        var contents = new[]
        {
            new Dictionary<string, string>
            {
                ["same.txt"] = "same", ["size.txt"] = "1234", ["left-only.txt"] = "left", ["case.txt"] = "case"
            },
            new Dictionary<string, string>
            {
                ["same.txt"] = "same", ["size.txt"] = "12345", ["right-only.txt"] = "right", ["CASE.txt"] = "case"
            }
        };
        var directories = new[] {left.FullName, right.FullName};
        CompareDirectoriesDialog dialog = null;
        try
        {
            for (var index = 0; index < owners.Length; index++)
            {
                foreach (var file in contents[index])
                {
                    var path = Path.Combine(directories[index], file.Key);
                    await File.WriteAllTextAsync(path, file.Value);
                    File.SetLastWriteTimeUtc(path, DateTime.UnixEpoch.AddDays(index + 1));
                }
                Directory.CreateDirectory(Path.Combine(directories[index], "subfolder"));
                owners[index].CurrentDirectory = directories[index];
                var owner = owners[index];
                Assert.True(await WaitService.WaitForConditionAsync(() => owner.CurrentDirectory == directories[index] &&
                    !owner.IsLoading && owner.FileSystemNodes.OfType<IFileViewModel>().Count() == 4));
            }
            owners[activeIndex].Activate();
            for (var index = 0; index < owners.Length; index++)
            {
                owners[index].SetSelectedPaths(new[] {Path.Combine(directories[index], "same.txt")});
                Assert.Equal("same.txt", Assert.Single(owners[index].SelectedFileSystemNodes).FullName);
            }

            var mainViewModel = (MainWindowViewModel) window.DataContext;
            var menu = Assert.IsType<MenuViewModel>(mainViewModel.MenuViewModel);
            menu.MenuCommand.Execute(MenuCommandIds.CompareDirectories);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                window.OwnedWindows.OfType<CompareDirectoriesDialog>().Any()));
            dialog = window.OwnedWindows.OfType<CompareDirectoriesDialog>().Single();
            var options = Assert.IsType<CompareDirectoriesDialogViewModel>(dialog.DataContext);
            Assert.True(options.CompareFileSizes);
            Assert.False(options.CaseSensitiveNames);
            options.CompareFileSizes = compareSizes;
            options.CaseSensitiveNames = caseSensitive;
            if (cancel)
            {
                options.CloseCommand.Execute(null);
            }
            else
            {
                options.CompareCommand.Execute(null);
            }
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                !window.OwnedWindows.OfType<CompareDirectoriesDialog>().Any() &&
                owners.All(owner => cancel
                    ? owner.SelectedFileSystemNodes.Any(node => node.FullName == "same.txt")
                    : owner.SelectedFileSystemNodes.All(node => node.FullName != "same.txt"))));

            for (var index = 0; index < owners.Length; index++)
            {
                var expected = new List<string>();
                if (cancel)
                {
                    expected.Add("same.txt");
                }
                else
                {
                    expected.Add(index == 0 ? "left-only.txt" : "right-only.txt");
                    if (compareSizes)
                    {
                        expected.Add("size.txt");
                    }
                    if (caseSensitive)
                    {
                        expected.Add(index == 0 ? "case.txt" : "CASE.txt");
                    }
                }
                AssertMarks(panels[index], owners[index], expected);
            }

            var markedNames = owners.Select(owner =>
                owner.SelectedFileSystemNodes.Select(node => node.FullName).ToArray()).ToArray();
            var selection = Locator.Current.GetService<INodesSelectionService>();
            for (var index = 0; index < owners.Length; index++)
            {
                owners[index].Activate();
                Assert.Equal(owners[index].SelectedFileSystemNodes.Select(node => node.FullPath).OrderBy(path => path),
                    selection.SelectedNodes.OrderBy(path => path));
                for (var panelIndex = 0; panelIndex < panels.Length; panelIndex++)
                {
                    AssertMarks(panels[panelIndex], owners[panelIndex], markedNames[panelIndex]);
                }
            }

            await ((ReactiveCommand<Unit, Unit>) owners[0].RefreshCommand).Execute().ToTask();
            AssertMarks(panels[0], owners[0], markedNames[0]);
            AssertMarks(panels[1], owners[1], markedNames[1]);
            Assert.Equal(owners[1].SelectedFileSystemNodes.Select(node => node.FullPath).OrderBy(path => path),
                selection.SelectedNodes.OrderBy(path => path));
        }
        finally
        {
            if (dialog?.IsVisible == true)
            {
                ((CompareDirectoriesDialogViewModel) dialog.DataContext).CloseCommand.Execute(null);
            }
            for (var index = 0; index < owners.Length; index++)
            {
                owners[index].UnselectAllCommand.Execute(null);
                owners[index].CurrentDirectory = previousDirectories[index];
                var owner = owners[index];
                var previous = previousDirectories[index];
                Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == previous));
            }
            root.Delete(true);
        }
    }

    private static void AssertMarks(FilesPanelView panel, IFilesPanelViewModel owner, IEnumerable<string> expected)
    {
        var names = expected.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Assert.Equal(names, owner.SelectedFileSystemNodes.Select(node => node.FullName)
            .OrderBy(name => name, StringComparer.Ordinal));
        var grid = panel.FindControl<DataGrid>("FilesDataGrid");
        Assert.Equal(names, grid.SelectedItems.Cast<IFileSystemNodeViewModel>().Select(node => node.FullName)
            .OrderBy(name => name, StringComparer.Ordinal));
        Assert.All(grid.GetVisualDescendants().OfType<DataGridRow>().Where(row =>
                row.DataContext is IFileSystemNodeViewModel node && names.Contains(node.FullName)),
            row => Assert.True(row.IsSelected));
    }
}
