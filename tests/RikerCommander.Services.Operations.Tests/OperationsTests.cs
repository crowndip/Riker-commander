using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Operations.Archive;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Operations.Tests;

public class OperationsTests
{
    private const string SourceName = "Source";
    private const string DestinationName = "Destination";
    private const string SourceDirName = "SourceDir";
    private const string DestinationDirName = "DestinationDir";

    private readonly AutoMocker _autoMocker;

    public OperationsTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Theory]
    [InlineData(true, OperationState.Failed, SourceName, DestinationName, 1, false)]
    [InlineData(false, OperationState.Finished, SourceName, DestinationName, 1, false)]
    [InlineData(false, OperationState.Finished, SourceName, SourceName, 0, true)]
    public async Task TestCopyOperation(bool throws, OperationState state, string sourceName,
        string destinationName, int copyCallsCount, bool destinationExists)
    {
        var copySetup = _autoMocker
            .Setup<IFileService, Task<bool>>(m => m.CopyAsync(sourceName, destinationName,
                It.IsAny<CancellationToken>(), false, It.IsAny<IProgress<double>>()))
            .ReturnsAsync(!throws);
        copySetup.Verifiable();
        _autoMocker
            .Setup<IFileService, bool>(m => m.CheckIfExists(destinationName))
            .Returns(destinationExists);

        var operationsFactory = _autoMocker.CreateInstance<OperationsFactory>();
        var settings = new BinaryFileSystemOperationSettings(
            new string[] { },
            new[] {SourceName},
            new string[] { },
            new[] {SourceName},
            new Dictionary<string, string> {[sourceName] = destinationName},
            new string[] { }
        );
        var copyOperation = operationsFactory.CreateCopyOperation(settings);

        Assert.Equal(OperationState.NotStarted, copyOperation.State);

        var isCallbackCalled = false;
        copyOperation.StateChanged += (sender, args) => isCallbackCalled = true;

        await copyOperation.RunAsync();

        Assert.Equal(state, copyOperation.State);

        Assert.True(isCallbackCalled);
        _autoMocker
            .Verify<IFileService>(m => m.CopyAsync(sourceName, destinationName,
                    It.IsAny<CancellationToken>(), false, It.IsAny<IProgress<double>>()),
                Times.Exactly(copyCallsCount));
    }

    [Theory]
    [InlineData(true, true, OperationState.Failed, 0)]
    [InlineData(true, false, OperationState.Failed, 0)]
    [InlineData(false, true, OperationState.Failed, 1)]
    [InlineData(false, false, OperationState.Finished, 1)]
    public async Task TestMoveOperation(bool copyThrows, bool deleteThrows, OperationState state,
        int removeCallsCount)
    {
        var copySetup = _autoMocker
            .Setup<IFileService, Task<bool>>(m => m.CopyAsync(SourceName, DestinationName,
                It.IsAny<CancellationToken>(), false, It.IsAny<IProgress<double>>()))
            .ReturnsAsync(!copyThrows);
        copySetup.Verifiable();

        var deleteSetup = _autoMocker
            .Setup<IFileService, bool>(m => m.Remove(SourceName))
            .Returns(!deleteThrows);
        deleteSetup.Verifiable();

        var operationsFactory = _autoMocker.CreateInstance<OperationsFactory>();
        var settings = new BinaryFileSystemOperationSettings(
            new string[] { },
            new[] {SourceName},
            new string[] { },
            new[] {SourceName},
            new Dictionary<string, string> {[SourceName] = DestinationName},
            new string[] { }
        );
        var moveOperation = operationsFactory.CreateMoveOperation(settings);

        Assert.Equal(OperationState.NotStarted, moveOperation.State);

        var callbackCalled = false;
        moveOperation.StateChanged += (sender, args) => callbackCalled = true;

        await moveOperation.RunAsync();

        Assert.Equal(state, moveOperation.State);

        Assert.True(callbackCalled);
        _autoMocker
            .Verify<IFileService>(m => m.CopyAsync(SourceName, DestinationName,
                    It.IsAny<CancellationToken>(), false, It.IsAny<IProgress<double>>()),
                Times.Once);
        _autoMocker
            .Verify<IFileService, bool>(m => m.Remove(SourceName),
                Times.Exactly(removeCallsCount));
    }

    [Fact]
    public async Task TestMoveDoesNotDeleteAnySourceWhenOneOfMultipleCopiesFails()
    {
        const string secondSource = "Source2";
        const string secondDestination = "Destination2";
        var firstCopyCompleted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _autoMocker
            .Setup<IFileService, Task<bool>>(m => m.CopyAsync(
                SourceName, DestinationName, It.IsAny<CancellationToken>(), false,
                It.IsAny<IProgress<double>>()))
            .Returns(() =>
            {
                firstCopyCompleted.TrySetResult(true);

                return Task.FromResult(false);
            });
        _autoMocker
            .Setup<IFileService, Task<bool>>(m => m.CopyAsync(
                secondSource, secondDestination, It.IsAny<CancellationToken>(), false,
                It.IsAny<IProgress<double>>()))
            .Returns(async () =>
            {
                await firstCopyCompleted.Task;
                await Task.Yield();

                return true;
            });

        var operationsFactory = _autoMocker.CreateInstance<OperationsFactory>();
        var settings = new BinaryFileSystemOperationSettings(
            new string[] { },
            new[] {SourceName, secondSource},
            new string[] { },
            new[] {DestinationName, secondDestination},
            new Dictionary<string, string>
            {
                [SourceName] = DestinationName,
                [secondSource] = secondDestination
            },
            new string[] { }
        );

        var moveOperation = operationsFactory.CreateMoveOperation(settings);
        await moveOperation.RunAsync();

        Assert.Equal(OperationState.Failed, moveOperation.State);
        _autoMocker.Verify<IFileService, bool>(m => m.Remove(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData(true, OperationState.Failed)]
    [InlineData(false, OperationState.Finished)]
    public async Task TestDeleteFileOperation(bool throws, OperationState state)
    {
        var removeSetup = _autoMocker
            .Setup<IFileService, bool>(m => m.Remove(SourceName))
            .Returns(!throws);
        removeSetup.Verifiable();

        var operationsFactory = _autoMocker.CreateInstance<OperationsFactory>();
        var deleteOperation = operationsFactory.CreateDeleteOperation(
            new UnaryFileSystemOperationSettings(new string[] {}, new[] {SourceName}, SourceName));

        Assert.Equal(OperationState.NotStarted, deleteOperation.State);
        var callbackCalled = false;
        deleteOperation.StateChanged += (sender, args) => callbackCalled = true;

        await deleteOperation.RunAsync();

        Assert.Equal(state, deleteOperation.State);

        Assert.True(callbackCalled);
        _autoMocker.Verify<IFileService, bool>(m => m.Remove(SourceName), Times.Once);
    }

    [Theory]
    [InlineData(true, OperationState.Failed)]
    [InlineData(false, OperationState.Finished)]
    public async Task TestDeleteDirectoryOperation(bool throws, OperationState state)
    {
        var removeSetup = _autoMocker
            .Setup<IDirectoryService, bool>(m => m.RemoveRecursively(SourceName))
            .Returns(!throws);
        removeSetup.Verifiable();

        var operationsFactory = _autoMocker.CreateInstance<OperationsFactory>();
        var deleteOperation = operationsFactory.CreateDeleteOperation(
            new UnaryFileSystemOperationSettings(new[] {SourceName}, new string[] {}, SourceName));
        Assert.Equal(OperationState.NotStarted, deleteOperation.State);

        var callbackCalled = false;
        deleteOperation.StateChanged += (sender, args) => callbackCalled = true;

        await deleteOperation.RunAsync();

        Assert.Equal(state, deleteOperation.State);

        Assert.True(callbackCalled);
        _autoMocker.Verify<IDirectoryService, bool>(m => m.RemoveRecursively(SourceName), Times.Once);
    }

    [Theory]
    [InlineData(false, OperationState.Failed)]
    [InlineData(true, OperationState.Finished)]
    public async Task TestCopyEmptyDirectoryOperation(bool success, OperationState state)
    {
        _autoMocker
            .Setup<IDirectoryService, IReadOnlyList<string>>(m => m.GetEmptyDirectoriesRecursively(SourceName))
            .Returns(new[] {SourceName});
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.Create(DestinationName))
            .Returns(success)
            .Verifiable();

        var operationsFactory = _autoMocker.CreateInstance<OperationsFactory>();
        var settings = new BinaryFileSystemOperationSettings(
            new[] { SourceName },
            new string[] { },
            new[] { DestinationName },
            new string[] { },
            new Dictionary<string, string>(),
            new[] {DestinationName }
        );
        var copyOperation = operationsFactory.CreateCopyOperation(settings);
        Assert.Equal(OperationState.NotStarted, copyOperation.State);

        var callbackCalled = false;
        copyOperation.StateChanged += (sender, args) => callbackCalled = true;

        await copyOperation.RunAsync();

        Assert.Equal(state, copyOperation.State);

        Assert.True(callbackCalled);
        _autoMocker.Verify<IDirectoryService, bool>(m => m.Create(DestinationName), Times.Once);
    }

    [Theory]
    [InlineData(ArchiveType.Tar)]
    [InlineData(ArchiveType.Zip)]
    [InlineData(ArchiveType.Gz)]
    [InlineData(ArchiveType.TarBz2)]
    [InlineData(ArchiveType.TarGz)]
    [InlineData(ArchiveType.Bz2)]
    [InlineData(ArchiveType.TarXz)]
    [InlineData(ArchiveType.Xz)]
    [InlineData(ArchiveType.TarLz)]
    [InlineData(ArchiveType.Lz)]
    [InlineData(ArchiveType.SevenZip)]
    public async Task TestPackOperation(ArchiveType archiveType)
    {
        var processorMock = new Mock<IArchiveWriter>();
        processorMock
            .Setup(m => m.PackAsync(
                It.Is<IReadOnlyList<string>>(l => l.Single() == SourceName),
                It.IsAny<IReadOnlyList<string>>(), SourceDirName, DestinationName,
                It.IsAny<CancellationToken>(), It.IsAny<IProgress<double>>()))
            .Verifiable();
        _autoMocker
            .Setup<IArchiveProcessorFactory, IArchiveWriter>(m => m.CreateWriter(archiveType, 5))
            .Returns(processorMock.Object);

        var operationsFactory = _autoMocker.CreateInstance<OperationsFactory>();
        var settings = new PackOperationSettings(
            new string[] {}, new[] {SourceName},
            DestinationName, SourceDirName, DestinationDirName, archiveType);
        var operation = operationsFactory.CreatePackOperation(settings);

        Assert.Equal(OperationState.NotStarted, operation.State);
        var callbackCalled = false;
        operation.StateChanged += (sender, args) => callbackCalled = true;

        await operation.RunAsync();

        Assert.Equal(OperationState.Finished, operation.State);
        Assert.True(callbackCalled);

        processorMock
            .Verify(m => m.PackAsync(
                    It.Is<IReadOnlyList<string>>(l => l.Single() == SourceName),
                    It.IsAny<IReadOnlyList<string>>(), SourceDirName, DestinationName,
                    It.IsAny<CancellationToken>(), It.IsAny<IProgress<double>>()),
                Times.Once);
    }

    [Theory]
    [InlineData(ArchiveType.Tar)]
    [InlineData(ArchiveType.Zip)]
    [InlineData(ArchiveType.Gz)]
    [InlineData(ArchiveType.TarBz2)]
    [InlineData(ArchiveType.TarGz)]
    [InlineData(ArchiveType.Bz2)]
    [InlineData(ArchiveType.TarXz)]
    [InlineData(ArchiveType.Xz)]
    [InlineData(ArchiveType.TarLz)]
    [InlineData(ArchiveType.Lz)]
    [InlineData(ArchiveType.SevenZip)]
    public async Task TestExtractOperation(ArchiveType archiveType)
    {
        var processorMock = new Mock<IArchiveReader>();
        processorMock
            .Setup(m => m.ExtractAsync(
                SourceName, DestinationDirName, It.IsAny<CancellationToken>(),
                It.IsAny<IProgress<double>>()))
            .Verifiable();
        _autoMocker
            .Setup<IArchiveProcessorFactory, IArchiveReader>(m => m.CreateReader(archiveType))
            .Returns(processorMock.Object);

        var operationsFactory = _autoMocker.CreateInstance<OperationsFactory>();
        var settings = new ExtractArchiveOperationSettings(
            SourceName, DestinationDirName, archiveType);
        var operation = operationsFactory.CreateExtractOperation(settings);

        Assert.Equal(OperationState.NotStarted, operation.State);
        var callbackCalled = false;
        operation.StateChanged += (sender, args) => callbackCalled = true;

        await operation.RunAsync();

        Assert.Equal(OperationState.Finished, operation.State);
        Assert.True(callbackCalled);

        processorMock
            .Verify(m => m.ExtractAsync(
                SourceName, DestinationDirName, It.IsAny<CancellationToken>(),
                It.IsAny<IProgress<double>>()), Times.Once);
    }

    [Fact]
    public async Task TestPackOperationCancellationSetsTerminalState()
    {
        var settings = new PackOperationSettings(
            Array.Empty<string>(),
            new[] {SourceName},
            DestinationName,
            SourceDirName,
            DestinationDirName,
            ArchiveType.Zip);
        var operation = new PackOperation(
            _autoMocker.GetMock<IArchiveWriter>().Object,
            _autoMocker.GetMock<IDirectoryService>().Object,
            _autoMocker.GetMock<IPathService>().Object,
            settings);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            operation.RunAsync(cancellation.Token));

        Assert.Equal(OperationState.Cancelled, operation.State);
        _autoMocker.Verify<IArchiveWriter>(m => m.PackAsync(
            It.IsAny<IReadOnlyList<string>>(),
            It.IsAny<IReadOnlyList<string>>(),
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>(),
            It.IsAny<IProgress<double>>()), Times.Never);
    }

    [Fact]
    public async Task TestExtractOperationCancellationSetsTerminalState()
    {
        var operation = new ExtractOperation(
            _autoMocker.GetMock<IArchiveReader>().Object,
            _autoMocker.GetMock<IDirectoryService>().Object,
            SourceName,
            DestinationDirName);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            operation.RunAsync(cancellation.Token));

        Assert.Equal(OperationState.Cancelled, operation.State);
        _autoMocker.Verify<IArchiveReader>(m => m.ExtractAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>(),
            It.IsAny<IProgress<double>>()), Times.Never);
    }
}