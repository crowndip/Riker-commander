using System;
using System.Collections.Generic;
using System.IO;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Moq;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class FileTransferDialogTests
{
    private readonly string _source = Path.Combine(Path.GetTempPath(), "riker-dialog-source");
    private readonly string _target = Path.Combine(Path.GetTempPath(), "riker-dialog-target");
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Mock<ISystemDialogService> _browser = new();
    private readonly FileTransferDialogViewModel _dialog;
    private FileTransferDialogResult _result;
    private bool _closed;

    public FileTransferDialogTests()
    {
        _directories.UnionWith(new[] {_source, _target});
        var directories = new Mock<IDirectoryService>();
        directories.Setup(service => service.CheckIfExists(It.IsAny<string>()))
            .Returns((string path) => _directories.Contains(path));
        var nodes = new Mock<INodeService>();
        nodes.Setup(service => service.CheckIfExists(It.IsAny<string>()))
            .Returns((string path) => _files.Contains(path) || _directories.Contains(path));
        _dialog = new FileTransferDialogViewModel(directories.Object, nodes.Object, _browser.Object);
        _dialog.CloseRequested += (_, args) => { _closed = true; _result = args.Result; };
    }

    [Theory]
    [InlineData(false, "Copy")]
    [InlineData(true, "Move / Rename")]
    public void SingleItemDefaultsAndConfirmedNewName(bool move, string title)
    {
        var source = AddFile("original.txt");
        Activate(new[] {source}, move);
        Assert.Equal(title, _dialog.Title);
        Assert.Equal(_target, _dialog.DestinationDirectory);
        Assert.Equal("original.txt", _dialog.DestinationName);
        Assert.True(_dialog.IsSingleItem);
        _dialog.DestinationName = "renamed.txt";

        _dialog.ConfirmCommand.Execute(null);

        Assert.True(_closed);
        Assert.Equal(Path.Combine(_target, "renamed.txt"), Assert.Single(_result.Destinations).Value);
        Assert.Equal(source, Assert.Single(_result.Destinations).Key);
        Assert.Empty(_dialog.ValidationError);
    }

    [Fact]
    public void MultipleItemsPreserveNamesAndNavigationCopiesInput()
    {
        var sources = new[] {AddFile("first.txt"), AddFile("second.bin")};
        Activate(sources);
        sources[0] = "changed-after-opening";
        Assert.False(_dialog.IsSingleItem);
        _dialog.DestinationName = "*.*";

        _dialog.ConfirmCommand.Execute(null);

        Assert.True(_closed);
        Assert.Equal(2, _result.Destinations.Count);
        Assert.Equal(Path.Combine(_target, "first.txt"), _result.Destinations[Path.Combine(_source, "first.txt")]);
        Assert.Equal(Path.Combine(_target, "second.bin"), _result.Destinations[sources[1]]);
    }

    [Fact]
    public void RelativeDestinationUsesCapturedSourceDirectory()
    {
        var source = AddFile("file.txt");
        Activate(new[] {source});
        _dialog.DestinationDirectory = Path.Combine("..", Path.GetFileName(_target));

        _dialog.ConfirmCommand.Execute(null);

        Assert.True(_closed);
        Assert.Equal(Path.Combine(_target, "file.txt"), _result.Destinations[source]);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("child/file.txt")]
    public void InvalidNamesKeepDialogOpenWithError(string name) => AssertInvalidName(name);

    // These names are legal filenames on Linux and macOS.
    [Theory]
    [InlineData("child\\file.txt")]
    [InlineData("na:me*")]
    [InlineData("name.")]
    [InlineData("name ")]
    public void WindowsInvalidNamesKeepDialogOpenWithError(string name)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        AssertInvalidName(name);
    }

    private void AssertInvalidName(string name)
    {
        Activate(new[] {AddFile("file.txt")});
        _dialog.DestinationName = name;

        _dialog.ConfirmCommand.Execute(null);

        Assert.False(_closed);
        Assert.Contains("valid new name", _dialog.ValidationError);
    }

    [Theory]
    [InlineData("")]
    [InlineData("missing")]
    public void InvalidDirectoryKeepsDialogOpen(string directory)
    {
        Activate(new[] {AddFile("file.txt")});
        _dialog.DestinationDirectory = directory;

        _dialog.ConfirmCommand.Execute(null);

        Assert.False(_closed);
        Assert.Contains("directory", _dialog.ValidationError);
    }

    [Fact]
    public void DisappearedSourceIsReportedBeforeClosing()
    {
        var source = AddFile("file.txt");
        Activate(new[] {source});
        _files.Remove(source);

        _dialog.ConfirmCommand.Execute(null);

        Assert.False(_closed);
        Assert.Contains("source no longer exists", _dialog.ValidationError);
    }

    [Fact]
    public void CopyToSelfIsRejectedButInPlaceRenameIsAllowed()
    {
        var source = AddFile("file.txt");
        Activate(new[] {source}, true);
        _dialog.DestinationDirectory = _source;
        _dialog.ConfirmCommand.Execute(null);
        Assert.False(_closed);
        Assert.Contains("selected source", _dialog.ValidationError);

        _dialog.DestinationName = "new.txt";
        _dialog.ConfirmCommand.Execute(null);

        Assert.True(_closed);
        Assert.Equal(Path.Combine(_source, "new.txt"), _result.Destinations[source]);
        Assert.Empty(_dialog.ValidationError);
    }

    [Fact]
    public void DirectoryCannotBeTransferredInsideItself()
    {
        var directory = Path.Combine(_source, "folder");
        var child = Path.Combine(directory, "child");
        _directories.UnionWith(new[] {directory, child});
        Activate(new[] {directory});
        _dialog.DestinationDirectory = child;

        _dialog.ConfirmCommand.Execute(null);

        Assert.False(_closed);
        Assert.Contains("inside a selected directory", _dialog.ValidationError);
    }

    [Fact]
    public void NestedMarkedSourcesTransferOnlyOnce()
    {
        var directory = Path.Combine(_source, "folder");
        var child = Path.Combine(directory, "file.txt");
        _directories.Add(directory);
        _files.Add(child);
        Activate(new[] {directory, child});

        _dialog.ConfirmCommand.Execute(null);

        Assert.True(_closed);
        Assert.Equal(directory, Assert.Single(_result.Destinations).Key);
        Assert.Equal(Path.Combine(_target, "folder"), _result.Destinations[directory]);
    }

    [Fact]
    public void DuplicateTargetNamesInBranchSelectionAreRejected()
    {
        var first = AddFile("same.txt");
        var second = Path.Combine(_source, "branch", "same.txt");
        _files.Add(second);
        Activate(new[] {first, second});

        _dialog.ConfirmCommand.Execute(null);

        Assert.False(_closed);
        Assert.Contains("same destination", _dialog.ValidationError);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SameKindExistingTargetIsDeferredToQueueConflicts(bool directory)
    {
        var source = Path.Combine(_source, "existing");
        var target = Path.Combine(_target, "existing");
        (directory ? _directories : _files).UnionWith(new[] {source, target});
        Activate(new[] {source});

        _dialog.ConfirmCommand.Execute(null);

        Assert.True(_closed);
        Assert.Equal(target, _result.Destinations[source]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FileDirectoryTypeCollisionIsRejected(bool sourceDirectory)
    {
        var source = Path.Combine(_source, "existing");
        var target = Path.Combine(_target, "existing");
        (sourceDirectory ? _directories : _files).Add(source);
        (sourceDirectory ? _files : _directories).Add(target);
        Activate(new[] {source});

        _dialog.ConfirmCommand.Execute(null);

        Assert.False(_closed);
        Assert.Contains("cannot replace each other", _dialog.ValidationError);
    }

    [Fact]
    public void FilesystemRootIsRejected()
    {
        var root = Path.GetPathRoot(_source);
        _directories.Add(root);
        Activate(new[] {root, AddFile("file.txt")});

        _dialog.ConfirmCommand.Execute(null);

        Assert.False(_closed);
        Assert.Contains("filesystem root", _dialog.ValidationError);
    }

    [Fact]
    public async Task BrowseUpdatesDestinationAndCancelReturnsNoPlan()
    {
        Activate(new[] {AddFile("file.txt")});
        _browser.Setup(service => service.GetDirectoryAsync(_target)).ReturnsAsync(_source);

        await ((ReactiveCommand<Unit, Unit>) _dialog.BrowseCommand).Execute();
        Assert.Equal(_source, _dialog.DestinationDirectory);
        _dialog.CloseCommand.Execute(null);

        Assert.True(_closed);
        Assert.Null(_result);
        _browser.Verify(service => service.GetDirectoryAsync(_target), Times.Once);
    }

    private string AddFile(string name)
    {
        var path = Path.Combine(_source, name);
        _files.Add(path);
        return path;
    }

    private void Activate(IEnumerable<string> sources, bool move = false) =>
        _dialog.Activate(new FileTransferNavigationParameter(sources, _source, _target, move));
}
