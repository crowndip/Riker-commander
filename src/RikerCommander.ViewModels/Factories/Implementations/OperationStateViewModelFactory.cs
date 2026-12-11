using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.MainWindow.OperationsStates;
using RikerCommander.ViewModels.Interfaces.MainWindow.OperationsStates;

namespace RikerCommander.ViewModels.Factories.Implementations;

public class OperationStateViewModelFactory : IOperationStateViewModelFactory
{
    private readonly IPathService _pathService;

    public OperationStateViewModelFactory(IPathService pathService)
    {
        _pathService = pathService;
    }

    public IOperationStateViewModel Create(IOperation operation) =>
        new OperationStateViewModel(_pathService, operation);
}