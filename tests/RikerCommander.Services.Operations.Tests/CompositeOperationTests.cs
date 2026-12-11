using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.Services.Operations.Models;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Operations.Tests;

public class CompositeOperationTests
{
    private const string SourceName = "Source";
    private const string DestinationName = "Destination";

    private readonly AutoMocker _autoMocker;

    public CompositeOperationTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void TestProperties()
    {
        var settings = new BinaryFileSystemOperationSettings(
            new string[] { },
            new[] {SourceName},
            new string[] { },
            new[] {DestinationName},
            new Dictionary<string, string>
            {
                [SourceName] = DestinationName
            },
            new string[] { }
        );
        var operationInfo = new OperationInfo(OperationType.Copy, settings);
        _autoMocker.Use(operationInfo);

        var operation = _autoMocker.CreateInstance<CompositeOperation>();

        Assert.Equal(operationInfo, operation.Info);
        Assert.Equal(default, operation.CurrentBlockedFile);
    }

    [Fact]
    public async Task TestProgressIsWeightedByOperationCountAcrossGroups()
    {
        var first = new ControlledOperation();
        var second = new ControlledOperation();
        var third = new ControlledOperation();
        var groups = new[]
        {
            new OperationGroup(new IInternalOperation[] {first, second}),
            new OperationGroup(new IInternalOperation[] {third})
        };
        var settings = new BinaryFileSystemOperationSettings(
            new string[] { },
            new string[] { },
            new string[] { },
            new string[] { },
            new Dictionary<string, string>(),
            new string[] { });
        var operation = new CompositeOperation(
            Mock.Of<IFileNameGenerationService>(),
            groups,
            new OperationInfo(OperationType.Copy, settings));

        var runTask = operation.RunAsync();
        await Task.WhenAll(first.Started, second.Started);
        first.Report(0.5);
        second.Report(0.5);
        Assert.Equal(1.0 / 3.0, operation.CurrentProgress, 5);

        first.Complete();
        second.Complete();
        await third.Started;
        Assert.Equal(2.0 / 3.0, operation.CurrentProgress, 5);

        third.Report(0.5);
        Assert.Equal(5.0 / 6.0, operation.CurrentProgress, 5);
        third.Complete();
        await runTask;

        Assert.Equal(1, operation.CurrentProgress);
    }

    [Fact]
    public async Task TestEmptyGroupsDoNotDistortProgressOrExecution()
    {
        var operationToRun = new ControlledOperation();
        var groups = new[]
        {
            new OperationGroup(new IInternalOperation[0]),
            new OperationGroup(new IInternalOperation[] {operationToRun}),
            new OperationGroup(new IInternalOperation[0])
        };
        var settings = new BinaryFileSystemOperationSettings(
            new string[] { },
            new string[] { },
            new string[] { },
            new string[] { },
            new Dictionary<string, string>(),
            new string[] { });
        var operation = new CompositeOperation(
            Mock.Of<IFileNameGenerationService>(),
            groups,
            new OperationInfo(OperationType.Copy, settings));

        var runTask = operation.RunAsync();
        await operationToRun.Started;
        operationToRun.Report(0.5);
        Assert.Equal(0.5, operation.CurrentProgress);
        operationToRun.Complete();
        await runTask;

        Assert.Equal(1, operation.CurrentProgress);
    }

    private sealed class ControlledOperation : StatefulOperationWithProgressBase, IInternalOperation
    {
        private readonly TaskCompletionSource<bool> _started = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Started => _started.Task;

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            State = OperationState.InProgress;
            _started.TrySetResult(true);
            await _completion.Task;
            cancellationToken.ThrowIfCancellationRequested();
            CurrentProgress = 1;
            State = OperationState.Finished;
        }

        public void Report(double progress) => CurrentProgress = progress;

        public void Complete() => _completion.TrySetResult(true);
    }
}