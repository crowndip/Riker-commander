using System;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services.Abstractions.Operations;

public interface IOperationWithProgress
{
    double CurrentProgress { get; }

    event EventHandler<OperationProgressChangedEventArgs> ProgressChanged;
}