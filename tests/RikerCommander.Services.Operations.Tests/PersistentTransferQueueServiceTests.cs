using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace RikerCommander.Services.Operations.Tests;

public sealed class PersistentTransferQueueServiceTests
{
    [Fact]
    public async Task EnqueuePersistsBeforeRunningAndRemovesAfterCompletion()
    {
        var path = GetTemporaryPath();
        var stateService = new Mock<IOperationsStateService>();
        var factory = new Mock<IOperationsFactory>();
        var logger = new Mock<ILogger>();
        var operation = new Mock<IOperation>();
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var state = OperationState.NotStarted;
        operation.SetupGet(item => item.State).Returns(() => state);
        operation.Setup(item => item.RunAsync()).Returns(async () =>
        {
            await release.Task;
            state = OperationState.Finished;
        });
        factory.Setup(item => item.CreateCopyOperation(It.IsAny<BinaryFileSystemOperationSettings>()))
            .Returns(operation.Object);

        ITransferQueueOperation queued = null;
        stateService.Setup(item => item.AddOperation(It.IsAny<IOperation>()))
            .Callback<IOperation>(item => queued = Assert.IsAssignableFrom<ITransferQueueOperation>(item));

        using var service = new PersistentTransferQueueService(
            factory.Object, stateService.Object, logger.Object, path);
        var resultTask = service.EnqueueAsync(OperationType.Copy, CreateSettings());

        await WaitUntilAsync(() => queued is not null && File.Exists(path));
        var persisted = await File.ReadAllTextAsync(path);
        Assert.True(persisted.Contains(queued.QueueId.ToString(), StringComparison.OrdinalIgnoreCase));

        release.SetResult(true);
        Assert.True(await resultTask);
        await WaitUntilAsync(() => File.ReadAllText(path).Contains("\"Entries\": []", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RestoredTransferIsPausedUntilExplicitResume()
    {
        var path = GetTemporaryPath();
        var id = Guid.NewGuid();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, $$"""
        {
          "Version": 1,
          "Entries": [
            {
              "Id": "{{id}}",
              "EnqueuedAt": "2026-12-08T19:00:00+00:00",
              "OperationType": 0,
              "IsPaused": false,
              "InputTopLevelDirectories": [],
              "InputTopLevelFiles": ["source.txt"],
              "OutputTopLevelDirectories": [],
              "OutputTopLevelFiles": ["destination.txt"],
              "FilesDictionary": { "source.txt": "destination.txt" },
              "EmptyDirectories": [],
              "SourceDirectory": ".",
              "TargetDirectory": "."
            }
          ]
        }
        """);

        var stateService = new Mock<IOperationsStateService>();
        ITransferQueueOperation restored = null;
        stateService.Setup(item => item.AddOperation(It.IsAny<IOperation>()))
            .Callback<IOperation>(item => restored = Assert.IsAssignableFrom<ITransferQueueOperation>(item));

        var inner = new Mock<IOperation>();
        inner.SetupGet(item => item.State).Returns(OperationState.Finished);
        inner.Setup(item => item.RunAsync()).Returns(Task.CompletedTask);
        var factory = new Mock<IOperationsFactory>();
        factory.Setup(item => item.CreateCopyOperation(It.IsAny<BinaryFileSystemOperationSettings>()))
            .Returns(inner.Object);

        using var service = new PersistentTransferQueueService(
            factory.Object, stateService.Object, Mock.Of<ILogger>(), path);

        Assert.NotNull(restored);
        Assert.True(restored.IsPaused);
        Assert.Equal(OperationState.NotStarted, restored.State);
        inner.Verify(item => item.RunAsync(), Times.Never);

        await restored.ResumeAsync();
        await WaitUntilAsync(() => restored.State == OperationState.Finished);
        inner.Verify(item => item.RunAsync(), Times.Once);
    }

    [Theory]
    [InlineData(TransferConflictPolicy.Ask, 0)]
    [InlineData(TransferConflictPolicy.Overwrite, 0)]
    [InlineData(TransferConflictPolicy.Skip, 0)]
    [InlineData(TransferConflictPolicy.OverwriteIfOlder, 0)]
    [InlineData(TransferConflictPolicy.OverwriteIfOlder, 1)]
    public async Task FreshTransferKeepsSameSizeAndTimestampDestinationsForConflictHandling(
        TransferConflictPolicy policy, int newerSeconds)
    {
        var (source, destination, directory) = CreateSameSizeFiles(newerSeconds);
        try
        {
            var captured = await EnqueueAndCaptureAsync(source, destination, policy);

            Assert.Equal(destination, captured.FilesDictionary[source]);
            Assert.Equal(policy, captured.ConflictPolicy);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RestoredTransferSkipsLookAlikeFilesOnlyWhenItActuallyStarted(bool hasStarted)
    {
        var (source, destination, directory) = CreateSameSizeFiles(0);
        try
        {
            var path = GetTemporaryPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var entry = new Dictionary<string, object>
            {
                ["Id"] = Guid.NewGuid(),
                ["EnqueuedAt"] = "2026-12-08T19:00:00+00:00",
                ["OperationType"] = 0,
                ["IsPaused"] = false,
                ["HasStarted"] = hasStarted,
                ["ConflictPolicy"] = (int) TransferConflictPolicy.Ask,
                ["InputTopLevelFiles"] = new[] {source},                ["InputTopLevelFiles"] = new[] {source},
                ["OutputTopLevelFiles"] = new[] {destination},
                ["FilesDictionary"] = new Dictionary<string, string> { [source] = destination },
                ["SourceDirectory"] = directory,
                ["TargetDirectory"] = directory
            };
            await File.WriteAllTextAsync(path, System.Text.Json.JsonSerializer.Serialize(
                new Dictionary<string, object> { ["Version"] = 1, ["Entries"] = new[] {entry} }));

            var stateService = new Mock<IOperationsStateService>();
            ITransferQueueOperation restored = null;
            stateService.Setup(item => item.AddOperation(It.IsAny<IOperation>()))
                .Callback<IOperation>(item => restored = Assert.IsAssignableFrom<ITransferQueueOperation>(item));
            BinaryFileSystemOperationSettings captured = null;
            var factory = CreateFactory(settings => captured = settings);
            using var service = new PersistentTransferQueueService(
                factory.Object, stateService.Object, Mock.Of<ILogger>(), path);

            await restored.ResumeAsync();
            await WaitUntilAsync(() => restored.State == OperationState.Finished);

            if (hasStarted)
            {
                // Nothing is left to copy, so no copy operation is created at all.
                Assert.Null(captured);
            }
            else
            {
                Assert.Equal(destination, captured.FilesDictionary[source]);
                Assert.Equal(TransferConflictPolicy.Ask, captured.ConflictPolicy);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static (string Source, string Destination, string Directory) CreateSameSizeFiles(int newerSeconds)
    {
        var directory = Path.Combine(Path.GetTempPath(), "rikercommander-transfer-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var source = Path.Combine(directory, "source.txt");
        var destination = Path.Combine(directory, "destination.txt");
        File.WriteAllText(source, "AAAA");
        File.WriteAllText(destination, "BBBB");
        var stamp = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(destination, stamp);
        File.SetLastWriteTimeUtc(source, stamp.AddSeconds(newerSeconds));
        return (source, destination, directory);
    }

    private static Mock<IOperationsFactory> CreateFactory(Action<BinaryFileSystemOperationSettings> capture)
    {
        var inner = new Mock<IOperation>();
        inner.SetupGet(item => item.State).Returns(OperationState.Finished);
        inner.Setup(item => item.RunAsync()).Returns(Task.CompletedTask);
        var factory = new Mock<IOperationsFactory>();
        factory.Setup(item => item.CreateCopyOperation(It.IsAny<BinaryFileSystemOperationSettings>()))
            .Callback(capture)
            .Returns(inner.Object);
        return factory;
    }

    private static async Task<BinaryFileSystemOperationSettings> EnqueueAndCaptureAsync(
        string source, string destination, TransferConflictPolicy policy)
    {
        BinaryFileSystemOperationSettings captured = null;
        var factory = CreateFactory(settings => captured = settings);
        using var service = new PersistentTransferQueueService(
            factory.Object, Mock.Of<IOperationsStateService>(), Mock.Of<ILogger>(), GetTemporaryPath());
        var settings = new BinaryFileSystemOperationSettings(
            Array.Empty<string>(), new[] {source}, Array.Empty<string>(), new[] {destination},
            new Dictionary<string, string> { [source] = destination }, Array.Empty<string>(),
            Path.GetDirectoryName(source), Path.GetDirectoryName(destination), policy);

        Assert.True(await service.EnqueueAsync(OperationType.Copy, settings));
        Assert.NotNull(captured);
        return captured;
    }

    private static BinaryFileSystemOperationSettings CreateSettings() => new(
        Array.Empty<string>(),
        new[] {"source.txt"},
        Array.Empty<string>(),
        new[] {"destination.txt"},
        new Dictionary<string, string> { ["source.txt"] = "destination.txt" },
        Array.Empty<string>(),
        ".",
        ".");

    private static string GetTemporaryPath() => Path.Combine(
        Path.GetTempPath(), "rikercommander-transfer-tests", Guid.NewGuid().ToString("N"), "queue.json");

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
            {
                return;
            }
            await Task.Delay(20);
        }
        Assert.True(condition(), "The asynchronous condition was not reached.");
    }
}
