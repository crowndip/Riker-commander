using System;
using System.Collections.Generic;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions.Extensions;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations;

public class OperationsStateService : IOperationsStateService
{
    private readonly List<IOperation> _activeOperations;
    private readonly object _gate = new();

    public IReadOnlyList<IOperation> ActiveOperations
    {
        get
        {
            lock (_gate)
            {
                return _activeOperations.ToArray();
            }
        }
    }

    public event EventHandler<OperationStartedEventArgs> OperationStarted;

    public OperationsStateService()
    {
        _activeOperations = new List<IOperation>();
    }

    public void AddOperation(IOperation operation)
    {
        SubscribeToOperationEvents(operation);

        lock (_gate)
        {
            _activeOperations.Add(operation);
        }

        OperationStarted.Raise(this, new OperationStartedEventArgs(operation));
    }

    private void SubscribeToOperationEvents(IOperation operation)
    {
        operation.StateChanged += OperationOnStateChanged;
    }

    private void UnsubscribeFromOperationEvents(IOperation operation)
    {
        operation.StateChanged -= OperationOnStateChanged;
    }

    private void OperationOnStateChanged(object sender, OperationStateChangedEventArgs e)
    {
        var operation = (IOperation) sender;
        if (e.OperationState.IsCompleted())
        {
            RemoveOperation(operation);
        }
    }

    private void RemoveOperation(IOperation operation)
    {
        lock (_gate)
        {
            _activeOperations.Remove(operation);
        }
        UnsubscribeFromOperationEvents(operation);
    }
}