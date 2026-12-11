using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations.Models;

public class OperationGroup
{
    public IReadOnlyList<IInternalOperation> Operations { get; }

    public OperationGroup(
        IReadOnlyList<IInternalOperation> operations)
    {
        Operations = operations;
    }
}