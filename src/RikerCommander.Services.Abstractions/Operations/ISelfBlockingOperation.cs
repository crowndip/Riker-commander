using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Operations;

namespace RikerCommander.Services.Abstractions.Operations;

public interface ISelfBlockingOperation
{
    (string SourceFilePath, string DestinationFilePath) CurrentBlockedFile { get; }

    Task ContinueAsync(OperationContinuationOptions options);
}