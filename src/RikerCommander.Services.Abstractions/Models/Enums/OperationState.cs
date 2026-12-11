namespace RikerCommander.Services.Abstractions.Models.Enums;

public enum OperationState : byte
{
    NotStarted,
    InProgress,
    Blocked,
    Finished,
    Cancelling,
    Cancelled,
    Failed,
    Skipped
}