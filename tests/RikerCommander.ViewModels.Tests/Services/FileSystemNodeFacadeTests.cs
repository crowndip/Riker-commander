using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Behaviors;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Enums;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Services;

public class FileSystemNodeFacadeTests
{
    private const string FullPath = "FullPath";
    private const string Extension = "Extension";
    private const string FullName = "FullName";
    private const string DestinationDirectory = "DestDir";

    private readonly AutoMocker _autoMocker;

    public FileSystemNodeFacadeTests()
    {
        _autoMocker = new AutoMocker();
        _autoMocker.Use(false);
    }


    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void TestIsArchive(bool isArchive, bool expected)
    {
        _autoMocker
            .Setup<IArchiveService, bool>(m => m.CheckIfNodeIsArchive(FullPath))
            .Returns(isArchive);

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        Assert.Equal(expected, facade.CheckIfNodeIsArchive(FullPath));
    }

    [Fact]
    public async Task TestCopyToClipboard()
    {
        _autoMocker
            .Setup<IClipboardOperationsService>(m => m.CopyFilesAsync(
                It.Is<IReadOnlyList<string>>(f => f.Single() == FullPath)))
            .Verifiable();

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        await facade.CopyToClipboardAsync(FullPath);

        _autoMocker
            .Verify<IClipboardOperationsService>(m => m.CopyFilesAsync(
                    It.Is<IReadOnlyList<string>>(f => f.Single() == FullPath)),
                Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ContextTransferUsesDestinationDialog(bool move)
    {
        var result = new FileTransferDialogResult(new Dictionary<string, string> {[FullPath] = "ChosenName"});
        _autoMocker.Setup<IFilesOperationsMediator, string>(m => m.OutputDirectory).Returns(DestinationDirectory);
        _autoMocker.Setup<IDialogService, Task<FileTransferDialogResult>>(m =>
                m.ShowDialogAsync<FileTransferDialogResult, FileTransferNavigationParameter>(
                    nameof(FileTransferDialogViewModel), It.Is<FileTransferNavigationParameter>(p =>
                        p.IsMove == move && p.Sources.Single() == FullPath && p.DestinationDirectory == DestinationDirectory)))
            .ReturnsAsync(result);
        _autoMocker.Setup<IOperationsService, Task<bool>>(m => m.CopyAsync(result.Destinations, TransferConflictPolicy.Ask)).ReturnsAsync(true);
        _autoMocker.Setup<IOperationsService, Task<bool>>(m => m.MoveAsync(result.Destinations, TransferConflictPolicy.Ask)).ReturnsAsync(true);
        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        await (move ? facade.MoveAsync(FullPath) : facade.CopyAsync(FullPath));

        _autoMocker.Verify<IOperationsService>(m => m.CopyAsync(result.Destinations, TransferConflictPolicy.Ask), move ? Times.Never() : Times.Once());
        _autoMocker.Verify<IOperationsService>(m => m.MoveAsync(result.Destinations, TransferConflictPolicy.Ask), move ? Times.Once() : Times.Never());
        _autoMocker.Verify<IOperationsService>(m => m.CopyAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never());
        _autoMocker.Verify<IOperationsService>(m => m.MoveAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<string>()), Times.Never());
    }

    [Theory]
    [InlineData("", false, false, 0)]
    [InlineData(null, false, false, 0)]
    [InlineData("new", false, false, 1)]
    [InlineData("new", true, true, 1)]
    public void TestRename(string newName, bool expected, bool isRenameSuccessful, int renameTimesCalled)
    {
        _autoMocker
            .Setup<IOperationsService, bool>(m => m.Rename(FullPath, newName))
            .Returns(isRenameSuccessful);

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        var result = facade.Rename(newName, FullPath);
        Assert.Equal(expected, result);

        _autoMocker
            .Verify<IOperationsService, bool>(m => m.Rename(FullPath, newName),
                Times.Exactly(renameTimesCalled));
    }


    [Theory]
    [InlineData(null, 0)]
    [InlineData("new", 1)]
    public async Task TestRenameInDialog(string newName, int renameTimesCalled)
    {
        var result = newName is null ? null : new RenameNodeDialogResult(newName);
        _autoMocker
            .Setup<IDialogService, Task<RenameNodeDialogResult>>(m =>
                m.ShowDialogAsync<RenameNodeDialogResult, RenameNodeNavigationParameter>(
                    nameof(RenameNodeDialogViewModel), It.Is<RenameNodeNavigationParameter>(
                        p => p.NodePath == FullPath)))
            .Returns(Task.FromResult(result));
        _autoMocker
            .Setup<IOperationsService, bool>(m => m.Rename(FullPath, newName))
            .Verifiable();

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        await facade.RenameInDialogAsync(FullPath);

        _autoMocker
            .Verify<IOperationsService, bool>(m => m.Rename(FullPath, newName),
                Times.Exactly(renameTimesCalled));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(null, 0)]
    public async Task TestDeleteCommand(bool? shouldRemove, int removingCallsCount)
    {
        var result = shouldRemove.HasValue ? new RemoveNodesConfirmationDialogResult(shouldRemove.Value) : null;
        _autoMocker
            .Setup<IDialogService, Task<RemoveNodesConfirmationDialogResult>>(m =>
                m.ShowDialogAsync<RemoveNodesConfirmationDialogResult, NodesRemovingNavigationParameter>(
                    nameof(RemoveNodesConfirmationDialogViewModel), It.Is<NodesRemovingNavigationParameter>(
                        p => p.IsRemovingToTrash && p.Files.Single() == FullPath)))
            .Returns(Task.FromResult(result));
        _autoMocker
            .Setup<ITrashCanService>(m => m.MoveToTrashAsync(It.Is<IReadOnlyList<string>>(
                f => f.Single() == FullPath), It.IsAny<CancellationToken>()))
            .Verifiable();

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        await facade.DeleteAsync(FullPath);

        _autoMocker
            .Verify<ITrashCanService>(m => m.MoveToTrashAsync(It.Is<IReadOnlyList<string>>(
                    f => f.Single() == FullPath), It.IsAny<CancellationToken>()),
                Times.Exactly(removingCallsCount));
    }

    [Theory]
    [InlineData(false, ExtractCommandType.CurrentDirectory, 0, 0, 0, "dir")]
    [InlineData(false, ExtractCommandType.NewDirectory, 0, 0, 0, "dir")]
    [InlineData(false, ExtractCommandType.SelectDirectory, 0, 0, 0, "dir")]
    [InlineData(true, ExtractCommandType.CurrentDirectory, 1, 0, 0, "dir")]
    [InlineData(true, ExtractCommandType.NewDirectory, 0, 1, 0, "dir")]
    [InlineData(true, ExtractCommandType.SelectDirectory, 0, 0, 1, "dir")]
    [InlineData(true, ExtractCommandType.SelectDirectory, 0, 0, 0, null)]
    [InlineData(true, ExtractCommandType.SelectDirectory, 0, 0, 0, "")]
    [InlineData(true, ExtractCommandType.SelectDirectory, 0, 0, 0, "   \t")]
    public async Task TestExtractCommand(bool isArchive, ExtractCommandType command,
        int extractCallsCount, int extractToNewDirCount, int extractWithDirCallsCount, string directory)
    {
        _autoMocker
            .Setup<IArchiveService, bool>(m => m.CheckIfNodeIsArchive(FullPath))
            .Returns(isArchive);
        _autoMocker
            .Setup<IArchiveService>(m => m.ExtractAsync(FullPath, null, null))
            .Verifiable();
        _autoMocker
            .Setup<IArchiveService>(m => m.ExtractAsync(FullPath, directory, null))
            .Verifiable();
        _autoMocker
            .Setup<IArchiveService>(m => m.ExtractToNewDirectoryAsync(FullPath))
            .Verifiable();
        _autoMocker
            .Setup<ISystemDialogService, Task<string>>(m => m.GetDirectoryAsync(null))
            .Returns(Task.FromResult(directory));

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        await facade.ExtractAsync(command, FullPath);

        _autoMocker
            .Verify<IArchiveService>(m => m.ExtractAsync(FullPath, null, null),
                Times.Exactly(extractCallsCount));
        _autoMocker
            .Verify<IArchiveService>(m => m.ExtractAsync(FullPath, directory, null),
                Times.Exactly(extractWithDirCallsCount));
        _autoMocker
            .Verify<IArchiveService>(m => m.ExtractToNewDirectoryAsync(FullPath),
                Times.Exactly(extractToNewDirCount));
    }

    [Fact]
    public async Task TestExtractCommandThrows()
    {
        _autoMocker
            .Setup<IArchiveService, bool>(m => m.CheckIfNodeIsArchive(FullPath))
            .Returns(true);

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        const ExtractCommandType command = (ExtractCommandType) 42;

        Task ExtractAsync() => facade.ExtractAsync(command, FullPath);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(ExtractAsync);
    }

    [Fact]
    public async Task ExtractAsync_WhenPasswordRequired_PromptsAndRetriesWithTheSuppliedPassword()
    {
        _autoMocker
            .Setup<IArchiveService, bool>(m => m.CheckIfNodeIsArchive(FullPath))
            .Returns(true);
        _autoMocker
            .Setup<IArchiveService, Task>(m => m.ExtractAsync(FullPath, null, null))
            .ThrowsAsync(new System.Security.Cryptography.CryptographicException(
                "No password supplied for encrypted zip."));
        _autoMocker
            .Setup<IArchiveService>(m => m.ExtractAsync(FullPath, null, "secret"))
            .Verifiable();
        _autoMocker
            .Setup<IDialogService, Task<TextInputDialogResult>>(m => m.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
                nameof(TextInputDialogViewModel), It.IsAny<TextInputNavigationParameter>()))
            .ReturnsAsync(new TextInputDialogResult("secret"));

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        await facade.ExtractAsync(ExtractCommandType.CurrentDirectory, FullPath);

        _autoMocker
            .Verify<IArchiveService>(m => m.ExtractAsync(FullPath, null, "secret"), Times.Once);
    }

    [Fact]
    public async Task ExtractAsync_WhenPasswordRequired_AndPromptCancelled_RethrowsTheOriginalException()
    {
        _autoMocker
            .Setup<IArchiveService, bool>(m => m.CheckIfNodeIsArchive(FullPath))
            .Returns(true);
        _autoMocker
            .Setup<IArchiveService, Task>(m => m.ExtractAsync(FullPath, null, null))
            .ThrowsAsync(new System.Security.Cryptography.CryptographicException(
                "No password supplied for encrypted zip."));
        _autoMocker
            .Setup<IDialogService, Task<TextInputDialogResult>>(m => m.ShowDialogAsync<TextInputDialogResult, TextInputNavigationParameter>(
                nameof(TextInputDialogViewModel), It.IsAny<TextInputNavigationParameter>()))
            .ReturnsAsync((TextInputDialogResult) null);

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        Task ExtractAsync() => facade.ExtractAsync(ExtractCommandType.CurrentDirectory, FullPath);

        await Assert.ThrowsAsync<System.Security.Cryptography.CryptographicException>(ExtractAsync);
    }

    [Theory]
    [InlineData(true, "path", ArchiveType.Bz2, 1)]
    [InlineData(true, "path2", ArchiveType.Zip, 1)]
    [InlineData(false, "path3", ArchiveType.TarGz, 0)]
    [InlineData(true, "path4", ArchiveType.Tar, 1)]
    public async Task TestPack(bool returnResult, string archivePath, ArchiveType archiveType,
        int timesCalled)
    {
        _autoMocker
            .Setup<IArchiveService>(m => m.PackAsync(
                It.Is<IReadOnlyList<string>>(f => f.Single() == FullPath),
                archivePath, archiveType, 5))
            .Verifiable();
        var result = returnResult ? new CreateArchiveDialogResult(archivePath, archiveType) : null;
        _autoMocker
            .Setup<IDialogService, Task<CreateArchiveDialogResult>>(m =>
                m.ShowDialogAsync<CreateArchiveDialogResult, CreateArchiveNavigationParameter>(
                    nameof(CreateArchiveDialogViewModel), It.Is<CreateArchiveNavigationParameter>(
                        p => p.IsPackingSingleFile && p.DefaultArchivePath == FullPath)))
            .Returns(Task.FromResult(result));

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        await facade.PackAsync(FullPath);

        _autoMocker
            .Verify<IArchiveService>(m => m.PackAsync(
                    It.Is<IReadOnlyList<string>>(f => f.Single() == FullPath),
                    archivePath, archiveType, 5),
                Times.Exactly(timesCalled));
    }

    [Theory]
    [InlineData(false, true, 0, 0)]
    [InlineData(true, true, 1, 1)]
    [InlineData(true, false, 1, 0)]
    public async Task TestOpenWith(bool returnResult, bool isDefaultApplication,
        int openWithTimesCalled, int saveSelectedAppCalled)
    {
        var app = new ApplicationModel
        {
            ExecutePath = "path",
            Arguments = "args"
        };
        var result = returnResult ? new OpenWithDialogResult(Extension, app, isDefaultApplication) : null;
        _autoMocker
            .Setup<IDialogService, Task<OpenWithDialogResult>>(m =>
                m.ShowDialogAsync<OpenWithDialogResult, OpenWithNavigationParameter>(
                    nameof(OpenWithDialogViewModel), It.Is<OpenWithNavigationParameter>(
                        p => p.FileExtension == Extension && p.Application == app)))
            .ReturnsAsync(result);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetExtension(FullPath))
            .Returns(Extension);
        _autoMocker
            .Setup<IOpenWithApplicationService, ApplicationModel>(m => m.GetSelectedApplication(Extension))
            .Returns(app);
        var behavior = new Mock<IFileSystemNodeOpeningBehavior>();
        behavior
            .Setup(m => m.OpenWith(
                app.ExecutePath, app.Arguments, FullPath))
            .Verifiable();
        _autoMocker
            .Setup<IOpenWithApplicationService>(m => m.SaveSelectedApplication(
                Extension, app))
            .Verifiable();

        var facade = _autoMocker.CreateInstance<FileSystemNodeFacade>();

        await facade.OpenWithAsync(behavior.Object, FullPath);

        behavior
            .Verify(m => m.OpenWith(
                    app.ExecutePath, app.Arguments, FullPath),
                Times.Exactly(openWithTimesCalled));
        _autoMocker
            .Verify<IOpenWithApplicationService>(m => m.SaveSelectedApplication(
                    Extension, app),
                Times.Exactly(saveSelectedAppCalled));
    }
}