using System;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services.Abstractions.Operations;

public interface IStatefulOperation
{
    OperationState State { get; }

    event EventHandler<OperationStateChangedEventArgs> StateChanged;
}