using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Factories.Implementations;
using RikerCommander.ViewModels.Implementations.MainWindow.OperationsStates;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Factories;

public class OperationStateViewModelFactoryTests
{
    [Fact]
    public void TestCreate()
    {
        var pathServiceMock = new Mock<IPathService>();
        var operationMock = new Mock<IOperation>();

        var factory = new OperationStateViewModelFactory(pathServiceMock.Object);
        var viewModel = factory.Create(operationMock.Object);

        Assert.NotNull(viewModel);
        Assert.IsType<OperationStateViewModel>(viewModel);
    }
}