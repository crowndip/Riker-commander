using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.Services.Abstractions.Models.Operations;

public class BinaryFileSystemOperationSettings
{
    public IReadOnlyList<string> InputTopLevelDirectories { get; }

    public IReadOnlyList<string> InputTopLevelFiles { get; }

    public IReadOnlyList<string> OutputTopLevelDirectories { get; }

    public IReadOnlyList<string> OutputTopLevelFiles { get; }

    public IReadOnlyDictionary<string, string> FilesDictionary { get; }

    public IReadOnlyList<string> EmptyDirectories { get; }

    public string SourceDirectory { get; }

    public string TargetDirectory { get; }

    public TransferConflictPolicy ConflictPolicy { get; }

    public BinaryFileSystemOperationSettings(
        IReadOnlyList<string> inputTopLevelDirectories,
        IReadOnlyList<string> inputTopLevelFiles,
        IReadOnlyList<string> outputTopLevelDirectories,
        IReadOnlyList<string> outputTopLevelFiles,
        IReadOnlyDictionary<string, string> filesDictionary,
        IReadOnlyList<string> emptyDirectories,
        string sourceDirectory = null,
        string targetDirectory = null,
                TransferConflictPolicy conflictPolicy = TransferConflictPolicy.Ask)
    {
        InputTopLevelDirectories = inputTopLevelDirectories;
        InputTopLevelFiles = inputTopLevelFiles;
        OutputTopLevelDirectories = outputTopLevelDirectories;
        OutputTopLevelFiles = outputTopLevelFiles;
        FilesDictionary = filesDictionary;
        EmptyDirectories = emptyDirectories;
        SourceDirectory = sourceDirectory;
        TargetDirectory = targetDirectory;
        ConflictPolicy = conflictPolicy;
    }
}