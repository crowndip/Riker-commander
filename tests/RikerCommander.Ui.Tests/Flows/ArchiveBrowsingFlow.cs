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
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.Views.Dialogs;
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
                Assert.Equal(archivePath, owner.FocusedNode.FullPath);
                Assert.True(localGrid.IsKeyboardFocusWithin);
                Keyboard.PressKey(window, Key.Enter);
            }

            Assert.True(await WaitService.WaitForConditionAsync(() => owner.VirtualPanel is {IsLoading: false}),
                $"Archive panel: {owner.VirtualPanel?.StatusMessage ?? "closed"}; local directory: {owner.CurrentDirectory}; error: {owner.NavigationError}");
            var browser = (ArchivePanelViewModel)owner.VirtualPanel;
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
            Assert.Same(browser, owner.VirtualPanel);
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
            Assert.Null(owner.VirtualPanel);
            Assert.Equal(directory.FullName, owner.CurrentDirectory);
            Assert.Equal(new[] {archivePath}, Directory.GetFiles(directory.FullName));
            Assert.True(window.GetVisualDescendants().OfType<MenuView>().Single().IsEffectivelyEnabled);
            Keyboard.PressKey(window, Key.A, RawInputModifiers.Control);
            Assert.Equal(archivePath, Assert.Single(owner.SelectedFileSystemNodes).FullPath);
            owner.UnselectAllCommand.Execute(null);
        }
        finally
        {
            owner.VirtualPanel = null;
            owner.CurrentDirectory = previousDirectory;
            File.Delete(archivePath);
            directory.Delete();
        }
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task MultipleArchiveFilesAndFoldersCopyRecursivelyToOppositePane(bool copyAll, int panelIndex)
    {
        var window = AvaloniaApp.GetMainWindow();
        foreach (var owned in window.OwnedWindows.ToArray())
        {
            owned.Close();
        }
        window.Activate();
        Assert.True(await WaitService.WaitForConditionAsync(() => window.IsEnabled && !window.OwnedWindows.Any()));
        var panels = window.GetVisualDescendants().OfType<FilesPanelView>().ToArray();
        var panel = panels[panelIndex];
        var owner = (IFilesPanelViewModel) panel.DataContext;
        var opposite = (IFilesPanelViewModel) panels[1 - panelIndex].DataContext;
        var previousDirectory = owner.CurrentDirectory;
        var previousOppositeDirectory = opposite.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("riker-archive-batch-ui-");
        var source = Directory.CreateDirectory(Path.Combine(root.FullName, "source"));
        var destination = Directory.CreateDirectory(Path.Combine(root.FullName, "destination"));
        var archivePath = Path.Combine(source.FullName, "sample.zip");
        using (var zip = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            foreach (var (key, content) in new[]
                     {
                         ("container/first.txt", "first"), ("container/second.txt", "second"),
                         ("container/folder/nested/child.txt", "child"),
                         ("container/folder/empty/", (string) null), ("container/empty/", null),
                         ("container/folder-other/skip.txt", "not selected"), ("container/skip.txt", "skip")
                     })
            {
                var entry = zip.CreateEntry(key);
                if (content is not null)
                {
                    using var writer = new StreamWriter(entry.Open());
                    writer.Write(content);
                }
            }
        }
        var archiveBytes = File.ReadAllBytes(archivePath);
        try
        {
            owner.CurrentDirectory = source.FullName;
            opposite.CurrentDirectory = destination.FullName;
            owner.Activate();
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading && !opposite.IsLoading &&
                FindName(panel, archivePath) is not null));
            Click(window, FindName(panel, archivePath), 1);
            Keyboard.PressKey(window, Key.Enter);
            Assert.True(await WaitService.WaitForConditionAsync(() => owner.VirtualPanel is {IsLoading: false}));
            var browser = Assert.IsType<ArchivePanelViewModel>(owner.VirtualPanel);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                panel.GetVisualDescendants().OfType<ArchivePanelView>().Any()));
            var archiveView = panel.GetVisualDescendants().OfType<ArchivePanelView>().Single();
            var grid = archiveView.FindControl<DataGrid>("ArchiveDataGrid");
            ClickArchiveEntry(window, archiveView, "container");
            Keyboard.PressKey(window, Key.Enter);
            Assert.Equal(new[] {"[..]", "empty", "folder", "folder-other", "first.txt", "second.txt", "skip.txt"},
                browser.Entries.Select(e => e.Name));

            // The new first row occupies the clicked container row; do not generate a double-click on it.
            await Task.Delay(600);
            ClickArchiveEntry(window, archiveView, "empty");
            Assert.Equal("empty", Assert.Single(browser.SelectedEntries).Name);
            ClickArchiveEntry(window, archiveView, "folder", RawInputModifiers.Shift);
            Assert.Equal(new[] {"empty", "folder"}, browser.SelectedEntries.Select(e => e.Name).OrderBy(n => n));
            ClickArchiveEntry(window, archiveView, "first.txt", RawInputModifiers.Control);
            Assert.Equal(3, browser.SelectedEntries.Count);
            ClickArchiveEntry(window, archiveView, "folder", RawInputModifiers.Control);
            Assert.Equal(2, browser.SelectedEntries.Count);
            Assert.DoesNotContain(browser.SelectedEntries, e => e.Name == "folder");
            ClickArchiveEntry(window, archiveView, "folder", RawInputModifiers.Control);
            Assert.Equal(3, grid.SelectedItems.Count);
            if (copyAll)
            {
                grid.Focus();
                Keyboard.PressKey(window, Key.A, RawInputModifiers.Control);
                Assert.Equal(6, browser.SelectedEntries.Count);
            }
            Assert.DoesNotContain(browser.SelectedEntries, e => e.IsParent);
            Assert.Empty(owner.SelectedFileSystemNodes);
            if (copyAll)
            {
                var button = panel.GetVisualDescendants().OfType<VirtualPanelHost>().Single()
                    .FindControl<ItemsControl>("ActionButtons").GetVisualDescendants().OfType<Button>()
                    .Single(candidate => Equals(candidate.Content, "Extract selected [F5]"));
                Click(window, button, 1);
            }
            else
            {
                grid.Focus();
                Keyboard.PressKey(window, Key.F5);
            }
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                window.OwnedWindows.OfType<TextInputDialog>().Any()));
            var dialog = window.OwnedWindows.OfType<TextInputDialog>().Single();
            var prompt = Assert.IsType<TextInputDialogViewModel>(dialog.DataContext);
            Assert.Equal(destination.FullName, prompt.Text);
            Assert.Equal($"Copy {(copyAll ? 6 : 3)} selected items to:", prompt.Prompt);
            prompt.ConfirmCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(() => !browser.IsLoading &&
                browser.StatusMessage.StartsWith("Copied "), 100, 100), browser.StatusMessage);

            var expected = copyAll
                ? new[] {"empty", "first.txt", "folder", "folder-other", "second.txt", "skip.txt"}
                : new[] {"empty", "first.txt", "folder"};
            Assert.Equal(expected, Directory.GetFileSystemEntries(destination.FullName).Select(Path.GetFileName).OrderBy(n => n));
            Assert.Equal("first", File.ReadAllText(Path.Combine(destination.FullName, "first.txt")));
            Assert.Equal("child", File.ReadAllText(Path.Combine(destination.FullName, "folder", "nested", "child.txt")));
            Assert.True(Directory.Exists(Path.Combine(destination.FullName, "empty")));
            Assert.True(Directory.Exists(Path.Combine(destination.FullName, "folder", "empty")));
            Assert.False(Directory.Exists(Path.Combine(destination.FullName, "container")));
            Assert.Equal(archiveBytes, File.ReadAllBytes(archivePath));
            Assert.Same(browser, owner.VirtualPanel);
        }
        finally
        {
            foreach (var owned in window.OwnedWindows.OfType<TextInputDialog>().ToArray())
            {
                owned.Close();
            }
            owner.VirtualPanel = null;
            owner.CurrentDirectory = previousDirectory;
            opposite.CurrentDirectory = previousOppositeDirectory;
            root.Delete(true);
        }
    }

    private static void ClickArchiveEntry(TopLevel window, ArchivePanelView view, string name,
        RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.UpdateLayout();
        var target = view.GetVisualDescendants().OfType<TextBlock>()
            .First(text => text.Text == name && text.DataContext is ArchivePanelEntry);
        var point = target.TranslatePoint(new Point(4, target.Bounds.Height / 2), window);
        Assert.True(point.HasValue);
        window.MouseDown(point.Value, MouseButton.Left, modifiers);
        window.MouseUp(point.Value, MouseButton.Left, modifiers);
        window.UpdateLayout();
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
