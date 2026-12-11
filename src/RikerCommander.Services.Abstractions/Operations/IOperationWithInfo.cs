using RikerCommander.Services.Abstractions.Models.Operations;

namespace RikerCommander.Services.Abstractions.Operations;

public interface IOperationWithInfo
{
    OperationInfo Info { get; }
}