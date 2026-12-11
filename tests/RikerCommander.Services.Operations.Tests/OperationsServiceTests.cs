using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Operations.Tests;

public class OperationsServiceTests
{
    private const string FileName = "FileName";
    private const string NewFileName = "NewFileName";
    private const string SelectedDirectoryName = "SelectedDirectoryName";
    private const string DirectoryName = "DirectoryName";
    private const string NewDirectoryName = "NewDirectoryName";

    private readonly AutoMocker _autoMocker;

    private static string CurrentDirectory => Directory.GetCurrentDirectory();

    public OperationsServiceTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void TestEditSelectedFiles()
    {
        _autoMocker
            .Setup<IResourceOpeningService>(m => m.Open(FileName))
            .Verifiable();

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        operationsService.OpenFiles(new[] {FileName});

        _autoMocker
            .Verify<IResourceOpeningService>(m => m.Open(FileName), Times.Once);
    }

    [Theory]
    [InlineData(OperationState.Finished, true)]
    [InlineData(OperationState.Failed, false)]
    public async Task TestFilesRemoving(OperationState state, bool expected)
    {
        var operationMock = new Mock<IOperation>();
        operationMock
            .Setup(m => m.RunAsync())
            .Verifiable();
        operationMock
            .Setup(o => o.State)
            .Returns(state);
        _autoMocker
            .Setup<IOperationsFactory, IOperation>(m => m.CreateDeleteOperation(It.IsAny<UnaryFileSystemOperationSettings>()))
            .Callback<UnaryFileSystemOperationSettings>(s =>
            {
                Assert.Equal(FileName, s.TopLevelFiles.Single());
            })
            .Returns(operationMock.Object);

        _autoMocker
            .Setup<IFileService, bool>(m => m.CheckIfExists(FileName))
            .Returns(true)
            .Verifiable();
        _autoMocker
            .Setup<IOperationsStateService>(m => m.AddOperation(operationMock.Object))
            .Verifiable();

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        var actual = await operationsService.RemoveAsync(new[] {FileName});
        Assert.Equal(expected, actual);

        operationMock.Verify(m => m.RunAsync(), Times.Once);
        _autoMocker
            .Verify<IFileService, bool>(m => m.CheckIfExists(FileName), Times.Once);
        _autoMocker
            .Verify<IOperationsStateService>(m => m.AddOperation(operationMock.Object), Times.Once);
    }

    [Theory]
    [InlineData(ArchiveType.Zip)]
    [InlineData(ArchiveType.Gz)]
    [InlineData(ArchiveType.Tar)]
    [InlineData(ArchiveType.SevenZip)]
    [InlineData(ArchiveType.TarGz)]
    [InlineData(ArchiveType.TarBz2)]
    [InlineData(ArchiveType.Bz2)]
    [InlineData(ArchiveType.TarXz)]
    [InlineData(ArchiveType.Xz)]
    [InlineData(ArchiveType.TarLz)]
    [InlineData(ArchiveType.Lz)]
    public async Task TestFilesPack(ArchiveType archiveType)
    {
        var operationMock = new Mock<IOperation>();
        operationMock
            .Setup(m => m.RunAsync())
            .Verifiable();
        _autoMocker
            .Setup<IOperationsFactory, IOperation>(m => m.CreatePackOperation(
                It.Is<PackOperationSettings>(s => s.ArchiveType == archiveType && s.InputTopLevelFiles.Single() == FileName)))
            .Returns(operationMock.Object);

        _autoMocker
            .Setup<IFileService, bool>(m => m.CheckIfExists(FileName))
            .Returns(true)
            .Verifiable();
        _autoMocker
            .Setup<IOperationsStateService>(m => m.AddOperation(operationMock.Object))
            .Verifiable();

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        await operationsService.PackAsync(new[] {FileName}, NewFileName, archiveType);

        operationMock.Verify(m => m.RunAsync(), Times.Once);
        _autoMocker
            .Verify<IFileService, bool>(m => m.CheckIfExists(FileName), Times.Once);
        _autoMocker
            .Verify<IOperationsStateService>(m => m.AddOperation(operationMock.Object), Times.Once);
    }

    [Theory]
    [InlineData(ArchiveType.Zip)]
    [InlineData(ArchiveType.Gz)]
    [InlineData(ArchiveType.Tar)]
    [InlineData(ArchiveType.SevenZip)]
    [InlineData(ArchiveType.TarGz)]
    [InlineData(ArchiveType.TarBz2)]
    [InlineData(ArchiveType.Bz2)]
    [InlineData(ArchiveType.TarXz)]
    [InlineData(ArchiveType.Xz)]
    [InlineData(ArchiveType.TarLz)]
    [InlineData(ArchiveType.Lz)]
    public async Task TestFilesExtract(ArchiveType archiveType)
    {
        var operationMock = new Mock<IOperation>();
        operationMock
            .Setup(m => m.RunAsync())
            .Verifiable();
        _autoMocker
            .Setup<IOperationsFactory, IOperation>(m => m.CreateExtractOperation(
                It.Is<ExtractArchiveOperationSettings>(s => s.ArchiveType == archiveType && s.InputTopLevelFile == FileName && s.TargetDirectory == DirectoryName)))
            .Returns(operationMock.Object);

        _autoMocker
            .Setup<IOperationsStateService>(m => m.AddOperation(operationMock.Object))
            .Verifiable();

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        await operationsService.ExtractAsync(FileName, DirectoryName, archiveType);

        operationMock.Verify(m => m.RunAsync(), Times.Once);
        _autoMocker
            .Verify<IOperationsStateService>(m => m.AddOperation(operationMock.Object), Times.Once);
    }

    [Theory]
    [InlineData(OperationState.Finished, true)]
    [InlineData(OperationState.Failed, false)]
    public async Task TestFilesMove(OperationState state, bool expected)
    {
        var fullPath = Path.Combine(DirectoryName, FileName);
        _autoMocker
            .Setup<ITransferQueueService, Task<bool>>(m => m.EnqueueAsync(
                OperationType.Move, It.IsAny<BinaryFileSystemOperationSettings>()))
            .Callback<OperationType, BinaryFileSystemOperationSettings>((_, s) =>
            {
                var (key, value) = s.FilesDictionary.Single();

                Assert.Equal(FileName, key);
                Assert.Equal(fullPath, value);
            })
            .ReturnsAsync(expected);

        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(CurrentDirectory);
        _autoMocker
            .Setup<IFileService, bool>(m => m.CheckIfExists(FileName))
            .Returns(true);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetCommonRootDirectory(It.IsAny<IReadOnlyList<string>>()))
            .Returns(string.Empty);
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(DirectoryName, FileName))
            .Returns(fullPath);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetRelativePath(string.Empty, FileName))
            .Returns(FileName);

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        var actual = await operationsService.MoveAsync(new[] {FileName}, DirectoryName);
        Assert.Equal(expected, actual);

        _autoMocker.Verify<ITransferQueueService>(m => m.EnqueueAsync(
            OperationType.Move, It.IsAny<BinaryFileSystemOperationSettings>()), Times.Once);
    }

    [Theory]
    [InlineData(OperationState.Finished, true)]
    [InlineData(OperationState.Failed, false)]
    public async Task TestFilesCopy(OperationState state, bool expected)
    {
        var fullPath = Path.Combine(DirectoryName, FileName);
        _autoMocker
            .Setup<ITransferQueueService, Task<bool>>(m => m.EnqueueAsync(
                OperationType.Copy, It.IsAny<BinaryFileSystemOperationSettings>()))
            .Callback<OperationType, BinaryFileSystemOperationSettings>((_, s) =>
            {
                var (key, value) = s.FilesDictionary.Single();

                Assert.Equal(FileName,key);
                Assert.Equal(fullPath, value);
            })
            .ReturnsAsync(expected);

        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(CurrentDirectory);
        _autoMocker
            .Setup<IFileService, bool>(m => m.CheckIfExists(FileName))
            .Returns(true);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetCommonRootDirectory(It.IsAny<IReadOnlyList<string>>()))
            .Returns(string.Empty);
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(DirectoryName, FileName))
            .Returns(fullPath);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetRelativePath(string.Empty, FileName))
            .Returns(FileName);

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        var actual = await operationsService.CopyAsync(new[] {FileName}, DirectoryName);
        Assert.Equal(expected, actual);

        _autoMocker.Verify<ITransferQueueService>(m => m.EnqueueAsync(
            OperationType.Copy, It.IsAny<BinaryFileSystemOperationSettings>()), Times.Once);
    }

    [Theory]
    [InlineData(OperationType.Copy, true)]
    [InlineData(OperationType.Copy, false)]
    [InlineData(OperationType.Move, true)]
    [InlineData(OperationType.Move, false)]
    public async Task TestTransferByDictionary(OperationType type, bool expected)
    {
        var fullPath = Path.Combine(DirectoryName, FileName);
        var newFullPath = Path.Combine(NewDirectoryName, NewFileName);
        _autoMocker
            .Setup<ITransferQueueService, Task<bool>>(m => m.EnqueueAsync(
                type, It.Is<BinaryFileSystemOperationSettings>(s =>
                    s.FilesDictionary.ContainsKey(fullPath) && s.FilesDictionary[fullPath] == newFullPath)))
            .ReturnsAsync(expected);

        _autoMocker
            .Setup<IDirectoryService, string>(m => m.SelectedDirectory)
            .Returns(CurrentDirectory);
        _autoMocker
            .Setup<IFileService, bool>(m => m.CheckIfExists(fullPath))
            .Returns(true);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetCommonRootDirectory(It.IsAny<IReadOnlyList<string>>()))
            .Returns(string.Empty);
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(DirectoryName, FileName))
            .Returns(fullPath);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetRelativePath(string.Empty, FileName))
            .Returns(FileName);

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        var mapping = new Dictionary<string, string> {[fullPath] = newFullPath};
        var actual = type == OperationType.Copy
            ? await operationsService.CopyAsync(mapping)
            : await operationsService.MoveAsync(mapping);
        Assert.Equal(expected, actual);

        _autoMocker.Verify<ITransferQueueService>(m => m.EnqueueAsync(
            type, It.IsAny<BinaryFileSystemOperationSettings>()), Times.Once);
    }

    [Theory]
    [InlineData(OperationType.Copy, true)]
    [InlineData(OperationType.Copy, false)]
    [InlineData(OperationType.Move, true)]
    [InlineData(OperationType.Move, false)]
    public async Task TestTransferEmptyDirectoryByDictionary(OperationType type, bool expected)
    {
        _autoMocker
            .Setup<ITransferQueueService, Task<bool>>(m => m.EnqueueAsync(
                type, It.Is<BinaryFileSystemOperationSettings>(s =>
                    s.EmptyDirectories.Single() == NewDirectoryName)))
            .ReturnsAsync(expected);
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(DirectoryName))
            .Returns(true);
        _autoMocker
            .Setup<IDirectoryService, IReadOnlyList<string>>(m => m.GetEmptyDirectoriesRecursively(DirectoryName))
            .Returns(new[] {DirectoryName});
        _autoMocker
            .Setup<IPathService, string>(m => m.GetCommonRootDirectory(It.IsAny<IReadOnlyList<string>>()))
            .Returns(string.Empty);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetRelativePath(string.Empty, DirectoryName))
            .Returns(DirectoryName);
        _autoMocker
            .Setup<IPathService, string>(m => m.GetRelativePath(DirectoryName, DirectoryName))
            .Returns(string.Empty);
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(NewDirectoryName, string.Empty))
            .Returns(NewDirectoryName);
        _autoMocker
            .Setup<IDirectoryService, IEnumerable<string>>(m => m.GetFilesRecursively(It.IsAny<string>()))
            .Returns(new List<string>());

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        var mapping = new Dictionary<string, string> {[DirectoryName] = NewDirectoryName};
        var actual = type == OperationType.Copy
            ? await operationsService.CopyAsync(mapping)
            : await operationsService.MoveAsync(mapping);
        Assert.Equal(expected, actual);

        _autoMocker.Verify<ITransferQueueService>(m => m.EnqueueAsync(
            type, It.IsAny<BinaryFileSystemOperationSettings>()), Times.Once);
    }

    [Theory]
    [InlineData(OperationType.Copy)]
    [InlineData(OperationType.Move)]
    public async Task ExplicitFolderNameRemapsAllChildrenAndEmptyDirectories(OperationType type)
    {
        var file = Path.Combine(DirectoryName, "nested", FileName);
        var empty = Path.Combine(DirectoryName, "nested", "empty");
        var targetFile = Path.Combine(NewDirectoryName, "nested", FileName);
        var targetEmpty = Path.Combine(NewDirectoryName, "nested", "empty");
        _autoMocker.Setup<IDirectoryService, bool>(m => m.CheckIfExists(DirectoryName)).Returns(true);
        _autoMocker.Setup<IDirectoryService, IEnumerable<string>>(m => m.GetFilesRecursively(DirectoryName)).Returns(new[] {file});
        _autoMocker.Setup<IDirectoryService, IReadOnlyList<string>>(m => m.GetEmptyDirectoriesRecursively(DirectoryName)).Returns(new[] {empty});
        _autoMocker.Setup<IPathService, string>(m => m.GetRelativePath(DirectoryName, file)).Returns(Path.Combine("nested", FileName));
        _autoMocker.Setup<IPathService, string>(m => m.GetRelativePath(DirectoryName, empty)).Returns(Path.Combine("nested", "empty"));
        _autoMocker.Setup<IPathService, string>(m => m.Combine(NewDirectoryName, Path.Combine("nested", FileName))).Returns(targetFile);
        _autoMocker.Setup<IPathService, string>(m => m.Combine(NewDirectoryName, Path.Combine("nested", "empty"))).Returns(targetEmpty);
        BinaryFileSystemOperationSettings captured = null;
        _autoMocker.Setup<ITransferQueueService, Task<bool>>(m => m.EnqueueAsync(type, It.IsAny<BinaryFileSystemOperationSettings>()))
            .Callback<OperationType, BinaryFileSystemOperationSettings>((_, settings) => captured = settings)
            .ReturnsAsync(true);
        var service = _autoMocker.CreateInstance<OperationsService>();
        var mapping = new Dictionary<string, string> {[DirectoryName] = NewDirectoryName};

        var result = type == OperationType.Copy ? await service.CopyAsync(mapping) : await service.MoveAsync(mapping);

        Assert.True(result);
        Assert.Equal(targetFile, Assert.Single(captured.FilesDictionary).Value);
        Assert.Equal(file, Assert.Single(captured.FilesDictionary).Key);
        Assert.Equal(targetEmpty, Assert.Single(captured.EmptyDirectories));
        _autoMocker.Verify<ITransferQueueService>(m => m.EnqueueAsync(type, It.IsAny<BinaryFileSystemOperationSettings>()), Times.Once);
    }

    [Fact]
    public void TestDirectoryCreation()
    {
        var fullDirectoryPath = Path.Combine(SelectedDirectoryName, DirectoryName);
        _autoMocker
            .Setup<IDirectoryService>(m => m.Create(fullDirectoryPath))
            .Verifiable();
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(SelectedDirectoryName, DirectoryName))
            .Returns(fullDirectoryPath);

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        operationsService.CreateDirectory(SelectedDirectoryName, DirectoryName);

        _autoMocker
            .Verify<IDirectoryService, bool>(m => m.Create(fullDirectoryPath), Times.Once);
    }

    [Fact]
    public void TestFileCreation()
    {
        var fullDirectoryPath = Path.Combine(SelectedDirectoryName, DirectoryName);
        _autoMocker
            .Setup<IFileService>(m => m.CreateFile(fullDirectoryPath))
            .Verifiable();
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(SelectedDirectoryName, FileName))
            .Returns(fullDirectoryPath);

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        operationsService.CreateFile(SelectedDirectoryName, FileName);

        _autoMocker
            .Verify<IFileService>(m => m.CreateFile(fullDirectoryPath), Times.Once);
    }

    [Fact]
    public void TestFileRenaming()
    {
        _autoMocker
            .Setup<IFileService>(m => m.Rename(FileName, NewFileName))
            .Verifiable();
        _autoMocker
            .Setup<IFileService, bool>(m => m.CheckIfExists(FileName))
            .Returns(true);

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        operationsService.Rename(FileName, NewFileName);

        _autoMocker
            .Verify<IFileService, bool>(m => m.Rename(FileName, NewFileName), Times.Once);
    }

    [Fact]
    public void TestDirectoryRenaming()
    {
        _autoMocker
            .Setup<IDirectoryService>(m => m.Rename(DirectoryName, NewDirectoryName))
            .Verifiable();
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(DirectoryName))
            .Returns(true);

        var operationsService = _autoMocker.CreateInstance<OperationsService>();

        operationsService.Rename(DirectoryName, NewDirectoryName);

        _autoMocker
            .Verify<IDirectoryService, bool>(m => m.Rename(DirectoryName, NewDirectoryName), Times.Once);
    }
}