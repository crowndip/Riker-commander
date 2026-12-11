using System;
using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;

namespace RikerCommander.Services.Operations;

internal sealed class TransferQueueDocument
{
    public int Version { get; set; } = 1;

    public bool IsQueuePaused { get; set; }

    public List<TransferQueueEntry> Entries { get; set; } = new();
}

internal sealed class TransferQueueEntry
{
    public Guid Id { get; set; }

    // Persisted before the first copy begins; only an entry that really started may treat
    // existing destination files as progress of an interrupted run.
    public bool HasStarted { get; set; }

    public DateTimeOffset EnqueuedAt { get; set; }

    public OperationType OperationType { get; set; }

    public bool IsPaused { get; set; }

    public List<string> InputTopLevelDirectories { get; set; } = new();

    public List<string> InputTopLevelFiles { get; set; } = new();

    public List<string> OutputTopLevelDirectories { get; set; } = new();

    public List<string> OutputTopLevelFiles { get; set; } = new();

    public Dictionary<string, string> FilesDictionary { get; set; } = new();

    public List<string> EmptyDirectories { get; set; } = new();

    public string SourceDirectory { get; set; }

    public string TargetDirectory { get; set; }

    // Missing in older queue files, which deserialize to the prompting default.
    public TransferConflictPolicy ConflictPolicy { get; set; }

    public BinaryFileSystemOperationSettings ToSettings() => new(
        InputTopLevelDirectories ?? new List<string>(),
        InputTopLevelFiles ?? new List<string>(),
        OutputTopLevelDirectories ?? new List<string>(),
        OutputTopLevelFiles ?? new List<string>(),
        FilesDictionary ?? new Dictionary<string, string>(),
        EmptyDirectories ?? new List<string>(),
        SourceDirectory,
        TargetDirectory,
        ConflictPolicy);

    public static TransferQueueEntry Create(
        OperationType operationType,
        BinaryFileSystemOperationSettings settings) => new()
    {
        Id = Guid.NewGuid(),
        EnqueuedAt = DateTimeOffset.UtcNow,
        OperationType = operationType,
        InputTopLevelDirectories = new List<string>(settings.InputTopLevelDirectories),
        InputTopLevelFiles = new List<string>(settings.InputTopLevelFiles),
        OutputTopLevelDirectories = new List<string>(settings.OutputTopLevelDirectories),
        OutputTopLevelFiles = new List<string>(settings.OutputTopLevelFiles),
        FilesDictionary = new Dictionary<string, string>(settings.FilesDictionary),
        EmptyDirectories = new List<string>(settings.EmptyDirectories),
        SourceDirectory = settings.SourceDirectory,
        TargetDirectory = settings.TargetDirectory,
        ConflictPolicy = settings.ConflictPolicy
    };
}
