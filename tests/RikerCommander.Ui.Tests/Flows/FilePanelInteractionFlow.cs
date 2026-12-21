using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.Views;
using RikerCommander.Views.Main;
using Xunit;
using Xunit.Abstractions;

namespace RikerCommander.Ui.Tests.Flows;

public class FilePanelInteractionFlow
{
    private readonly ITestOutputHelper _output;

    public FilePanelInteractionFlow(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ClickingFileNameSelectsAndHighlightsRow(int panelIndex)
    {
        var window = AvaloniaApp.GetMainWindow();
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().ElementAt(panelIndex);
        var viewModel = (IFilesPanelViewModel) panel.DataContext;
        var previousDirectory = viewModel.CurrentDirectory;
        var directory = Directory.CreateTempSubdirectory("riker-selection-");
        var firstPath = Path.Combine(directory.FullName, "first.txt");
        var secondPath = Path.Combine(directory.FullName, "second.txt");
        await File.WriteAllTextAsync(firstPath, "first");
        await File.WriteAllTextAsync(secondPath, "second");

        try
        {
            viewModel.CurrentDirectory = directory.FullName;
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewModel.IsLoading &&
                FindFileName(panel, firstPath) is not null && FindFileName(panel, secondPath) is not null));
            window.UpdateLayout();

            var grid = panel.FindControl<DataGrid>("FilesDataGrid");
            Click(window, FindFileName(panel, firstPath));

            Assert.True(viewModel.IsActive);
            var firstNode = Assert.IsAssignableFrom<IFileSystemNodeViewModel>(grid.SelectedItem);
            Assert.Equal(firstPath, firstNode.FullPath);
            Assert.Contains(firstNode, viewModel.SelectedFileSystemNodes);
            var first = FindFileName(panel, firstPath);
            Assert.False(firstNode.IsEditing);
            var row = first.GetVisualAncestors().OfType<DataGridRow>().First();
            Assert.True(row.IsSelected);
            foreach (var cell in row.GetVisualDescendants().OfType<DataGridCell>())
            {
                Assert.Equal(window.FindResource("HighlightBrush"), cell.Background);
            }
            Assert.Equal(window.FindResource("HighlightForegroundBrush"), first.Foreground);

            var second = FindFileName(panel, secondPath);
            var secondNode = (IFileSystemNodeViewModel) second.DataContext;
            Click(window, second, RawInputModifiers.Control);
            Assert.Equal(2, grid.SelectedItems.Count);
            Assert.Contains(firstNode, viewModel.SelectedFileSystemNodes);
            Assert.Contains(secondNode, viewModel.SelectedFileSystemNodes);
            Assert.False(secondNode.IsEditing);

            Click(window, first, RawInputModifiers.Control);
            Assert.Single(grid.SelectedItems);
            Assert.DoesNotContain(firstNode, viewModel.SelectedFileSystemNodes);
            Assert.Contains(secondNode, viewModel.SelectedFileSystemNodes);

            Click(window, first);
            Assert.Single(grid.SelectedItems);
            Assert.Same(firstNode, grid.SelectedItem);
            Click(window, second, RawInputModifiers.Shift);
            Assert.Equal(2, grid.SelectedItems.Count);
            Assert.Contains(firstNode, viewModel.SelectedFileSystemNodes);
            Assert.Contains(secondNode, viewModel.SelectedFileSystemNodes);
            Assert.False(firstNode.IsEditing);
            Assert.False(secondNode.IsEditing);
        }
        finally
        {
            viewModel.CurrentDirectory = previousDirectory;
            File.Delete(firstPath);
            File.Delete(secondPath);
            directory.Delete();
        }
    }

    [Fact]
    public async Task BriefViewUsesMultipleColumnsAndPreservesExtendedMarks()
    {
        var window = AvaloniaApp.GetMainWindow();
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().First();
        var viewModel = (IFilesPanelViewModel)panel.DataContext;
        var previousDirectory = viewModel.CurrentDirectory;
        var previousMode = viewModel.ViewMode;
        var directory = Directory.CreateTempSubdirectory("riker-brief-view-");
        var paths = Enumerable.Range(0, 60)
            .Select(index => Path.Combine(directory.FullName, $"entry-{index:D2}.txt"))
            .ToArray();
        try
        {
            foreach (var path in paths) await File.WriteAllTextAsync(path, Path.GetFileName(path));
            viewModel.CurrentDirectory = directory.FullName;
            viewModel.SetViewMode(PanelViewMode.Brief);
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewModel.IsLoading &&
                viewModel.FileSystemNodes.OfType<IFileViewModel>().Count() == paths.Length));
            window.UpdateLayout();

            var brief = panel.FindControl<ScrollViewer>("BriefScrollViewer");
            var grid = panel.FindControl<DataGrid>("FilesDataGrid");
            Assert.True(brief.IsVisible);
            Assert.False(grid.IsVisible);
            var itemPositions = brief.GetVisualDescendants().OfType<TextBlock>()
                .Where(text => text.Name == "BriefNameTextBlock")
                .Select(text => text.TranslatePoint(new Point(0, 0), brief))
                .Where(point => point.HasValue)
                .Select(point => point.Value.X)
                .ToArray();
            Assert.Contains(itemPositions, x => x >= 250);

            var first = FindBriefFileName(panel, paths[0]);
            var second = FindBriefFileName(panel, paths[1]);
            Click(window, first);
            Click(window, second, RawInputModifiers.Control);

            Assert.Equal(2, viewModel.SelectedFileSystemNodes.Count);
            Assert.All(viewModel.SelectedFileSystemNodes, node => Assert.True(node.IsMarked));

            viewModel.SetViewMode(PanelViewMode.Full);
            window.UpdateLayout();
            Assert.False(brief.IsVisible);
            Assert.True(grid.IsVisible);
            Assert.Equal(2, grid.SelectedItems.Count);
        }
        finally
        {
            viewModel.UnselectAllCommand.Execute(null);
            viewModel.SetViewMode(previousMode);
            viewModel.CurrentDirectory = previousDirectory;
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewModel.IsLoading &&
                viewModel.CurrentDirectory == previousDirectory));
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(1300, 780, 0.75)]
    [InlineData(900, 600, 0.65)]
    public async Task CompactChromeLeavesMostOfWindowForFiles(int width, int height, double minimumRatio)
    {
        var window = AvaloniaApp.GetMainWindow();
        var previousWidth = window.Width;
        var previousHeight = window.Height;
        try
        {
            window.Width = width;
            window.Height = height;
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                window.ClientSize.Width == width && window.ClientSize.Height == height));
            window.UpdateLayout();

            var panels = window.GetVisualDescendants().OfType<FilesPanelView>().ToArray();
            Assert.Equal(2, panels.Length);
            foreach (var panel in panels)
            {
                var grid = panel.FindControl<DataGrid>("FilesDataGrid");
                Assert.True(grid.Bounds.Height >= window.ClientSize.Height * minimumRatio,
                    $"File grid height {grid.Bounds.Height} of {window.ClientSize.Height} must reach {minimumRatio:P0}.");
                var tabs = panel.GetVisualDescendants().OfType<Button>().Where(button => button.Name == "TabButton");
                Assert.NotEmpty(tabs);
                Assert.All(tabs, tab => Assert.InRange(tab.Bounds.Height, 24, 28));
            }

            var actions = window.GetVisualDescendants().OfType<OperationsView>().Single();
            Assert.InRange(actions.Bounds.Height, 28, 36);
            var topActions = window.GetVisualDescendants().OfType<TopOperationsView>().Single();
            _output.WriteLine($"Client {window.ClientSize}; file grids {string.Join(", ", panels.Select(panel => panel.FindControl<DataGrid>("FilesDataGrid").Bounds.Height))}");
            Assert.True(topActions.Bounds.Right <= topActions.GetVisualParent().Bounds.Width + 1,
                $"Quick actions {topActions.Bounds} exceed toolbar width {topActions.GetVisualParent().Bounds.Width}.");
        }
        finally
        {
            window.Width = previousWidth;
            window.Height = previousHeight;
        }
    }

    private static TextBlock FindFileName(FilesPanelView panel, string path) => panel
        .GetVisualDescendants()
        .OfType<TextBlock>()
        .FirstOrDefault(text => text.Name == "NameTextBlock" &&
            text.DataContext is IFileSystemNodeViewModel node && node.FullPath == path);

    private static TextBlock FindBriefFileName(FilesPanelView panel, string path) => panel
        .GetVisualDescendants()
        .OfType<TextBlock>()
        .FirstOrDefault(text => text.Name == "BriefNameTextBlock" &&
            text.DataContext is IFileSystemNodeViewModel node && node.FullPath == path);

    private static void Click(MainWindow window, TextBlock target, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.UpdateLayout();
        var point = target.TranslatePoint(new Point(4, target.Bounds.Height / 2), window);
        Assert.True(point.HasValue);
        window.MouseDown(point.Value, MouseButton.Left, modifiers);
        window.MouseUp(point.Value, MouseButton.Left, modifiers);
        window.UpdateLayout();
    }
}
