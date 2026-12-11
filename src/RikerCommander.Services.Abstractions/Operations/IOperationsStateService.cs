using System;
using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services.Abstractions.Operations;

public interface IOperationsStateService
{
    IReadOnlyList<IOperation> ActiveOperations { get; }

    event EventHandler<OperationStartedEventArgs> OperationStarted;

    void AddOperation(IOperation operation);
}