using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.Views.Main;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class ArchiveBrowsingFlow
{
    private const string SevenZipFixture = "N3q8ryccAATjJSEqgwAAAAAAAAAhAAAAAAAAABCl+xQBABZhcmNoaXZlIGJyb3dzZXIgZml4dHVyZQAAAIEzB64Pz7XvEA/r6py/Nj3+dICx5CP/OyrDakBNiVTWS/k3LjE0hWDmqTHvOkR+tPHdDlhWWFiqFJoThzlMzWdq12rB4zo7gSMKxb/EE0goQ04eFoP6OFyQNqBUNTTd+IwlBy12zhcGGwEJaAAHCwEAASMDAQEFXQAQAAAMgIYKAZbmQeYAAA==";

    [Theory]
    [InlineData(".zip", false, 0)]
    [InlineData(".ZIP", true, 1)]
    [InlineData(".7z", false, 1)]
    [InlineData(".7Z", true, 0)]
    public async Task ArchivesOpenInPaneAndNavigateLikeFolders(string extension, bool doubleClick, int panelIndex)
    {
        var window = AvaloniaApp.GetMainWindow();
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().ElementAt(panelIndex);
        var owner = (IFilesPanelViewModel) panel.DataContext;
        var previousDirectory = owner.CurrentDirectory;
        var directory = Directory.CreateTempSubdirectory("riker-archive-browse-");
        var archivePath = Path.Combine(directory.FullName, "sample" + extension);
        if (extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);
            using var writer = new StreamWriter(archive.CreateEntry("folder/child.txt").Open());
            writer.Write("archive browser fixture");
        }
        else
        {
            await File.WriteAllBytesAsync(archivePath, Convert.FromBase64String(SevenZipFixture));
        }

        try
        {
            owner.CurrentDirectory = directory.FullName;
            owner.Activate();
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading &&
                FindName(panel, archivePath) is not null));
            window.UpdateLayout();
            var localGrid = panel.FindControl<DataGrid>("FilesDataGrid");
            if (doubleClick)
            {
                Click(window, FindName(panel, archivePath), 2);
            }
            else
            {
                Click(window, FindName(panel, archivePath), 1);
                Assert.Equal(archivePath, ((IFileSystemNodeViewModel) localGrid.SelectedItem).FullPath);
                Assert.True(localGrid.IsKeyboardFocusWithin);
                Keyboard.PressKey(window, Key.Enter);
            }

            Assert.True(await WaitService.WaitForConditionAsync(() => owner.ArchivePanel is {IsLoading: false}),
                $"Archive panel: {owner.ArchivePanel?.StatusMessage ?? "closed"}; local directory: {owner.CurrentDirectory}; error: {owner.NavigationError}");
            var browser = owner.ArchivePanel;
            Assert.Equal(archivePath, browser.ArchivePath);
            Assert.True(browser.Entries.Count > 1, browser.StatusMessage);
            Assert.Equal(new[] {"[..]", "folder"}, browser.Entries.Select(entry => entry.Name));
            Assert.Equal(directory.FullName, owner.CurrentDirectory);
            Assert.False(Directory.Exists(Path.Combine(directory.FullName, "folder")));
            Assert.Empty(owner.SelectedFileSystemNodes);
            Assert.False(window.GetVisualDescendants().OfType<MenuView>().Single().IsEffectivelyEnabled);
            Assert.True(window.GetVisualDescendants()
                .OfType<RikerCommander.Views.Main.OperationsStates.OperationsStatesListView>()
                .Single().IsEffectivelyEnabled);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                panel.GetVisualDescendants().OfType<ArchivePanelView>().Any()));
            window.UpdateLayout();

            var archiveView = panel.GetVisualDescendants().OfType<ArchivePanelView>().Single();
            var archiveGrid = archiveView.FindControl<DataGrid>("ArchiveDataGrid");
            archiveGrid.SelectedItem = browser.Entries.Single(entry => entry.Name == "folder");
            archiveGrid.Focus();
            Keyboard.PressKey(window, Key.A, RawInputModifiers.Control);
            Keyboard.PressKey(window, Key.Delete, RawInputModifiers.Shift);
            Assert.Empty(owner.SelectedFileSystemNodes);
            Assert.Contains("read-only", browser.StatusMessage);
            Keyboard.PressKey(window, Key.Tab);
            Assert.False(owner.IsActive);
            Keyboard.PressKey(window, Key.Tab);
            Assert.True(owner.IsActive);
            Assert.Same(browser, owner.ArchivePanel);
            if (doubleClick)
            {
                window.UpdateLayout();
                Click(window, archiveView.GetVisualDescendants().OfType<TextBlock>()
                    .First(text => text.Text == "folder" && text.DataContext is ArchivePanelEntry), 2);
            }
            else
            {
                Keyboard.PressKey(window, Key.Enter);
            }
            Assert.Equal(archivePath + Path.DirectorySeparatorChar + "folder", browser.DisplayPath);
            Assert.Equal(new[] {"[..]", "child.txt"}, browser.Entries.Select(entry => entry.Name));
            Assert.False(browser.Entries[1].IsDirectory);
            Assert.Equal(23, browser.Entries[1].Size);

            Keyboard.PressKey(window, Key.Back);
            Assert.Equal(new[] {"[..]", "folder"}, browser.Entries.Select(entry => entry.Name));
            archiveGrid.SelectedItem = browser.Entries[0];
            Keyboard.PressKey(window, Key.Enter);
            Assert.Null(owner.ArchivePanel);
            Assert.Equal(directory.FullName, owner.CurrentDirectory);
            Assert.Equal(new[] {archivePath}, Directory.GetFiles(directory.FullName));
            Assert.True(window.GetVisualDescendants().OfType<MenuView>().Single().IsEffectivelyEnabled);
            Keyboard.PressKey(window, Key.A, RawInputModifiers.Control);
            Assert.Equal(archivePath, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            owner.UnselectAllCommand.Execute(null);
        }
        finally
        {
            owner.ArchivePanel = null;
            owner.CurrentDirectory = previousDirectory;
            File.Delete(archivePath);
            directory.Delete();
        }
    }

    private static TextBlock FindName(FilesPanelView panel, string path) => panel.GetVisualDescendants()
        .OfType<TextBlock>().FirstOrDefault(text => text.Name == "NameTextBlock" &&
            text.DataContext is IFileSystemNodeViewModel node && node.FullPath == path);

    private static void Click(TopLevel window, Control target, int count)
    {
        window.UpdateLayout();
        var point = target.TranslatePoint(new Point(4, target.Bounds.Height / 2), window);
        Assert.True(point.HasValue);
        for (var index = 0; index < count; index++)
        {
            window.MouseDown(point.Value, MouseButton.Left);
            window.MouseUp(point.Value, MouseButton.Left);
        }
    }
}
