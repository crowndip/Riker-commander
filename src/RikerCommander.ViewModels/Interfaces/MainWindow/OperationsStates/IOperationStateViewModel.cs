using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.OperationsStates;

public interface IOperationStateViewModel
{
    OperationState State { get; }
}