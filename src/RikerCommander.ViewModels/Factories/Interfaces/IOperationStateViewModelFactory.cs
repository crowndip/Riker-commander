using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Interfaces.MainWindow.OperationsStates;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface IOperationStateViewModelFactory
{
    IOperationStateViewModel Create(IOperation operation);
}