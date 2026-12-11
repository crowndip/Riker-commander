using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Ui.Tests.Steps;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;
using RikerCommander.Views;
using RikerCommander.Views.Main;
using RikerCommander.Views.Dialogs;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows.Dialogs;

/// <summary>
/// Drives the real main window (Alt+F7 / toolbar command), real DialogService and DI against a temp tree.
/// All waits are bounded (about 10 s).
/// </summary>
public class FindFilesEndToEndFlow : IDisposable
{
    private const string Needle = "NEEDLEX";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "riker-find-ui-" + Guid.NewGuid().ToString("N"));
    private readonly MainWindow _window = AvaloniaApp.GetMainWindow();
    private FilesPanelViewModel _source;
    private bool _tabCreated;

    private string OneTxt => Path.Combine(_root, "a", "one.txt");

    private string TwoTxt => Path.Combine(_root, "b", "two.txt");

    private string Zip => Path.Combine(_root, "pack.zip");

    private async Task<FilesPanelViewModel> PrepareAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OneTxt)!);
        Directory.CreateDirectory(Path.GetDirectoryName(TwoTxt)!);
        File.WriteAllText(OneTxt, "alpha " + Needle + " beta");
        File.WriteAllText(TwoTxt, "line\n" + Needle);
        File.WriteAllText(Path.Combine(_root, "c.txt"), "nothing here");
        using (var zip = ZipFile.Open(Zip, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(zip.CreateEntry("docs/in.txt").Open()))
        {
            writer.Write("zip " + Needle);
        }

        await FocusFilePanelStep.FocusFilePanelAsync(_window);
        CreateNewTabStep.CreateNewTab(_window);
        _tabCreated = true;
        _source = ActiveFilePanelProvider.GetActiveFilePanelViewModel(_window);
        _source.CurrentDirectory = _root;
        Assert.True(await WaitService.WaitForConditionAsync(
            () => string.Equals(_source.CurrentDirectory, _root, StringComparison.OrdinalIgnoreCase) &&
                  !_source.IsLoading && _source.FileSystemNodes.Any(n => n.FullPath == Zip), 100, 100));
        return _source;
    }

    private static T GetDialog<T>() where T : Window =>
        AvaloniaApp.GetApp().Windows.OfType<T>().SingleOrDefault();

    private async Task<T> WaitForDialogAsync<T>() where T : Window
    {
        Assert.True(await WaitService.WaitForConditionAsync(() => GetDialog<T>()?.DataContext != null, 100, 100),
            $"{typeof(T).Name} did not open.");
        return GetDialog<T>();
    }

    private async Task<FindFilesDialogViewModel> SearchAsync()
    {
        var dialog = await WaitForDialogAsync<FindFilesDialog>();
        var viewModel = (FindFilesDialogViewModel) dialog.DataContext;
        Assert.Equal(_root, viewModel.RootDirectory);
        viewModel.NameMasks = "*.txt";
        viewModel.ContentText = Needle.ToLowerInvariant();
        viewModel.SearchArchives = true;
        viewModel.SearchCommand.Execute(null);
        Assert.True(await WaitService.WaitForConditionAsync(
            () => viewModel.Results.Count == 3 && !viewModel.IsSearching, 100, 100), viewModel.StatusMessage);
        return viewModel;
    }

    private static FindFilesResultItem Pick(FindFilesDialogViewModel viewModel, Func<FindFilesResultItem, bool> predicate)
    {
        var item = viewModel.Results.Single(predicate);
        viewModel.SelectedResult = item;
        return item;
    }

    private static async Task CloseViewerAsync(FileViewerDialogViewModel viewer)
    {
        viewer.CloseCommand.Execute(null);
        Assert.True(await WaitService.WaitForConditionAsync(() => GetDialog<FileViewerDialog>() == null, 100, 100));
    }

    [Fact(DisplayName = "Alt+F7 advanced search shows results in the captured source pane")]
    public async Task AltF7ShowInPaneUsesCapturedSourcePane()
    {
        var source = await PrepareAsync();
        var other = AllPanels().Single(p => !ReferenceEquals(p, source));
        var otherDirectory = other.CurrentDirectory;

        Keyboard.PressKey(_window, Key.F7, RawInputModifiers.Alt);
        var viewModel = await SearchAsync();
        var item = Pick(viewModel, r => r.Result.IsArchiveEntry);
        Assert.Equal(Zip + "!/docs/in.txt", item.FullPath);
        Assert.Equal(Zip, item.Container);
        Assert.Equal("n/a", item.AttributesText);

        // The active pane switches while the modal dialog is open; the workflow must still target the source.
        other.Activate();
        Assert.False(source.IsActive);
        viewModel.ShowInPaneCommand.Execute(null);

        var expected = new[] {OneTxt, TwoTxt, Zip}.OrderBy(p => p).ToArray();
        Assert.True(await WaitService.WaitForConditionAsync(
            () => GetDialog<FindFilesDialog>() == null &&
                  source.FileSystemNodes.Select(n => n.FullPath).Where(p => p.StartsWith(_root))
                      .OrderBy(p => p).SequenceEqual(expected), 100, 100),
            string.Join("; ", source.FileSystemNodes.Select(n => n.FullPath)));
        Assert.DoesNotContain(source.FileSystemNodes, n => n.FullPath.EndsWith("c.txt"));
        Assert.Equal(otherDirectory, other.CurrentDirectory);
        Assert.True(source.IsSelectedFilesView);
    }

    [Fact(DisplayName = "Toolbar search command opens the same advanced dialog")]
    public async Task ToolbarCommandOpensAdvancedDialog()
    {
        await PrepareAsync();
        var mainViewModel = (RikerCommander.ViewModels.Implementations.MainWindowViewModel) _window.DataContext;

        mainViewModel.TopOperationsViewModel.SearchCommand.Execute(null);

        var viewModel = await SearchAsync();
        Assert.Equal(3, viewModel.Results.Count);
    }

    [Fact(DisplayName = "View local and archive results read-only, return to the dialog, then go to a file")]
    public async Task ViewLocalThenArchiveThenGoTo()
    {
        var source = await PrepareAsync();
        Keyboard.PressKey(_window, Key.F7, RawInputModifiers.Alt);
        var viewModel = await SearchAsync();

        Pick(viewModel, r => r.FullPath == OneTxt);
        viewModel.ViewCommand.Execute(null);
        var viewer = (FileViewerDialogViewModel) (await WaitForDialogAsync<FileViewerDialog>()).DataContext;
        Assert.Equal(OneTxt, viewer.FilePath);
        Assert.True(await WaitService.WaitForConditionAsync(() => viewer.Content.Contains(Needle), 100, 100));
        await CloseViewerAsync(viewer);

        var reopened = await ReopenedAsync(viewModel);
        Assert.Equal(3, reopened.Results.Count);
        Assert.Equal(Needle.ToLowerInvariant(), reopened.ContentText);

        Pick(reopened, r => r.Result.IsArchiveEntry);
        reopened.ViewCommand.Execute(null);
        viewer = (FileViewerDialogViewModel) (await WaitForDialogAsync<FileViewerDialog>()).DataContext;
        var preview = viewer.FilePath;
        Assert.NotEqual(Zip, preview);
        Assert.True(new FileInfo(preview).IsReadOnly);
        Assert.False(Directory.Exists(Path.Combine(_root, "docs")));
        Assert.True(await WaitService.WaitForConditionAsync(() => viewer.Content.Contains("zip " + Needle), 100, 100));
        await CloseViewerAsync(viewer);
        Assert.True(await WaitService.WaitForConditionAsync(() => !File.Exists(preview), 100, 100));

        var again = await ReopenedAsync(reopened);
        Pick(again, r => r.FullPath == TwoTxt);
        again.GoToCommand.Execute(null);
        Assert.True(await WaitService.WaitForConditionAsync(
            () => GetDialog<FindFilesDialog>() == null &&
                  string.Equals(source.CurrentDirectory, Path.GetDirectoryName(TwoTxt), StringComparison.OrdinalIgnoreCase) &&
                  source.SelectedFileSystemNodes.Any(n => n.FullPath == TwoTxt), 100, 100));
    }

    private async Task<FindFilesDialogViewModel> ReopenedAsync(FindFilesDialogViewModel previous)
    {
        Assert.True(await WaitService.WaitForConditionAsync(
            () => GetDialog<FindFilesDialog>()?.DataContext is FindFilesDialogViewModel current &&
                  !ReferenceEquals(current, previous), 100, 100), "The search dialog did not reopen.");
        return (FindFilesDialogViewModel) GetDialog<FindFilesDialog>().DataContext;
    }

    private IEnumerable<FilesPanelViewModel> AllPanels() =>
        _window.GetVisualDescendants().OfType<FilesPanelView>()
            .Select(v => v.GetVisualDescendants().OfType<DataGrid>().Single().DataContext)
            .OfType<FilesPanelViewModel>();

    public void Dispose()
    {
        foreach (var window in AvaloniaApp.GetApp().Windows.OfType<Window>()
                     .Where(w => w is FindFilesDialog or FileViewerDialog).ToArray())
        {
            window.Close();
        }

        if (_source != null)
        {
            _source.Activate();
            if (_source.IsSelectedFilesView)
            {
                _source.ShowAllFilesCommand.Execute(null);
            }
        }

        if (_tabCreated)
        {
            CloseCurrentTabStep.CloseCurrentTab(_window);
        }

        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }
        catch (IOException)
        {
        }
    }
}
