using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.Tests.Shared.Extensions;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Operations.Tests;

public class AsyncOperationStateMachineTests
{
    private readonly AutoMocker _autoMocker;

    public AsyncOperationStateMachineTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void TestProperties()
    {
        const double progress = 42;
        var operationInfo = new OperationInfo(OperationType.Copy, new BinaryFileSystemOperationSettings(
            new string[0], new string[0], new string[0],
            new string[0], new Dictionary<string, string>(0), new string[0]));

        _autoMocker
            .Setup<ICompositeOperation, OperationInfo>(m => m.Info)
            .Returns(operationInfo);
        _autoMocker
            .Setup<ICompositeOperation, double>(m => m.CurrentProgress)
            .Returns(progress);

        var machine = _autoMocker.CreateInstance<AsyncOperationStateMachine>();
        Assert.Equal(operationInfo, machine.Info);
        Assert.Equal(progress, machine.CurrentProgress);
    }

    [Fact]
    public void TestProgressEvents()
    {
        var machine = _autoMocker.CreateInstance<AsyncOperationStateMachine>();

        var callbackCallsCount = 0;

        void OnProgressChanged(object sender, OperationProgressChangedEventArgs e) => callbackCallsCount++;

        machine.ProgressChanged += OnProgressChanged;

        _autoMocker
            .GetMock<ICompositeOperation>()
            .Raise(m => m.ProgressChanged += null, new OperationProgressChangedEventArgs(42));

        Assert.Equal(1, callbackCallsCount);

        machine.ProgressChanged -= OnProgressChanged;

        _autoMocker
            .GetMock<ICompositeOperation>()
            .Raise(m => m.ProgressChanged += null, new OperationProgressChangedEventArgs(42));

        Assert.Equal(1, callbackCallsCount);
    }

    [Fact]
    public async Task TestException()
    {
        _autoMocker
            .Setup<ICompositeOperation, Task>(m => m.RunAsync())
            .Throws<InvalidOperationException>();
        _autoMocker.MockLogError();

        var machine = _autoMocker.CreateInstance<AsyncOperationStateMachine>();

        await machine.RunAsync();

        _autoMocker.VerifyLogError(Times.Once());
        Assert.Equal(OperationState.Failed, machine.State);
    }

    [Fact]
    public async Task TestCancel()
    {
        var taskCompletionSource = new TaskCompletionSource<bool>();

        _autoMocker
            .Setup<ICompositeOperation, Task>(m => m.RunAsync())
            .Returns(taskCompletionSource.Task);

        var machine = _autoMocker.CreateInstance<AsyncOperationStateMachine>();

        machine.RunAsync().Forget();

        await machine.CancelAsync();

        Assert.Equal(OperationState.Cancelled, machine.State);
        taskCompletionSource.SetResult(true);

        _autoMocker
            .Verify<ICompositeOperation, Task>(m => m.CancelAsync(),
                Times.Once);
    }

    [Fact]
    public async Task TestCancelBeforeRunDoesNotInvokeCompositeOperation()
    {
        var machine = _autoMocker.CreateInstance<AsyncOperationStateMachine>();

        await machine.CancelAsync();

        Assert.Equal(OperationState.Cancelled, machine.State);
        _autoMocker
            .Verify<ICompositeOperation, Task>(operation => operation.CancelAsync(), Times.Never);
    }
}