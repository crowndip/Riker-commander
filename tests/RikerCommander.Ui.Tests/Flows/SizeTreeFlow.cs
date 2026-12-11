using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.MainWindow.SizeTree;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.Views.Main;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class SizeTreeFlow
{
    [Fact]
    public async Task SizeTreeReplacesInactivePaneAndDrivesActivePane()
    {
        var window = AvaloniaApp.GetMainWindow();
        var main = (MainWindowViewModel) window.DataContext;
        var sizeTree = main.SizeTreeViewModel;
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().First();
        var owner = (IFilesPanelViewModel) panel.DataContext;
        var previous = owner.CurrentDirectory;
        var root = Directory.CreateTempSubdirectory("riker-size-tree-");
        Directory.CreateDirectory(Path.Combine(root.FullName, "big", "sub"));
        Directory.CreateDirectory(Path.Combine(root.FullName, "small"));
        await File.WriteAllBytesAsync(Path.Combine(root.FullName, "big", "a.bin"), new byte[2000]);
        await File.WriteAllBytesAsync(Path.Combine(root.FullName, "big", "sub", "b.bin"), new byte[3000]);
        await File.WriteAllBytesAsync(Path.Combine(root.FullName, "small", "c.bin"), new byte[100]);
        var subPath = Path.Combine(root.FullName, "big", "sub");
        var bigPath = Path.Combine(root.FullName, "big");
        try
        {
            var showItems = window.GetVisualDescendants().OfType<Menu>().SelectMany(menu => menu.Items.OfType<MenuItem>())
                .Single(item => item.Header?.ToString() == "Show").Items.OfType<MenuItem>();
            Assert.Contains(showItems, item => Equals(item.CommandParameter, MenuCommandIds.SizeTree));

            owner.Activate();
            owner.CurrentDirectory = root.FullName;
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == root.FullName));

            // Pre-scan the temp folder so opening the panel does not scan the whole drive.
            await sizeTree.ScanAsync(root.FullName);
            Assert.Equal(5100, sizeTree.Root.Size);

            window.Activate();
            Keyboard.PressKey(window, Key.F8, RawInputModifiers.Alt | RawInputModifiers.Shift);
            Assert.True(await WaitService.WaitForConditionAsync(() => main.ShowRightSizeTree));
            Assert.False(main.ShowRightFilesPanel);
            Assert.True(main.ShowLeftFilesPanel);
            Assert.False(sizeTree.IsScanning);

            window.UpdateLayout();
            var view = window.GetVisualDescendants().OfType<SizeTreePanelView>().Single(v => v.IsEffectivelyVisible);
            var tree = view.FindControl<TreeView>("SizeTree");
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                tree.GetVisualDescendants().OfType<TreeViewItem>().Count() >= 3));
            Assert.Contains(tree.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "big");

            var rootItem = tree.GetVisualDescendants().OfType<TreeViewItem>().First();
            var focused = rootItem.Focus();
            Assert.True(focused && rootItem.IsKeyboardFocusWithin,
                $"focused={focused} focus={TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement()} treeFocusable={tree.Focusable}");
            Keyboard.PressKey(window, Key.L);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                sizeTree.SelectedNode?.FullPath == subPath && owner.CurrentDirectory == subPath),
                $"selected={sizeTree.SelectedNode?.FullPath} dir={owner.CurrentDirectory} active={owner.IsActive} " +
                $"focus={TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement()}");
            Assert.Equal(subPath, ((SizeTreeNodeViewModel) tree.SelectedItem).FullPath);

            tree.Focus();
            Keyboard.PressKey(window, Key.Back);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                sizeTree.SelectedNode?.FullPath == bigPath && owner.CurrentDirectory == bigPath));

            File.Delete(Path.Combine(subPath, "b.bin"));
            Assert.True(await WaitService.WaitForConditionAsync(() => tree.IsKeyboardFocusWithin),
                $"before F5 focus={TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement()}");
            Keyboard.PressKey(window, Key.F5);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                !sizeTree.IsScanning && sizeTree.Root.Size == 2100),
                $"size={sizeTree.Root.Size} scanning={sizeTree.IsScanning} status={sizeTree.StatusText} " +
                $"selected={sizeTree.SelectedNode?.FullPath} owned={window.OwnedWindows.Count} " +
                $"focus={TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement()}");
            Assert.Equal(2000, sizeTree.SelectedNode.Size);

            Keyboard.PressKey(window, Key.F8, RawInputModifiers.Alt | RawInputModifiers.Shift);
            Assert.True(await WaitService.WaitForConditionAsync(() => !main.ShowRightSizeTree && main.ShowRightFilesPanel));
        }
        finally
        {
            if (sizeTree.IsVisible) sizeTree.CloseCommand.Execute(null);
            owner.CurrentDirectory = previous;
            await WaitService.WaitForConditionAsync(() => !owner.IsLoading && owner.CurrentDirectory == previous);
            root.Delete(recursive: true);
        }
    }
}
