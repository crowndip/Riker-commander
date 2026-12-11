using System;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations;

public class CopyOperation : StatefulOperationWithProgressBase, IInternalOperation, ISelfBlockingOperation
{
    private readonly IDirectoryService _directoryService;
    private readonly IFileService _fileService;
    private readonly IPathService _pathService;
    private readonly string _sourceFile;
    private readonly string _destinationFile;
    private readonly TransferConflictPolicy _conflictPolicy;

    private CancellationToken _cancellationToken;

    public (string SourceFilePath, string DestinationFilePath) CurrentBlockedFile { get; private set; }

    public CopyOperation(
        IDirectoryService directoryService,
        IFileService fileService,
        IPathService pathService,
        string sourceFile,
        string destinationFile,
        TransferConflictPolicy conflictPolicy = TransferConflictPolicy.Ask)
    {
        _directoryService = directoryService;
        _fileService = fileService;
        _pathService = pathService;
        _sourceFile = sourceFile;
        _destinationFile = destinationFile;
        _conflictPolicy = conflictPolicy;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;
        _cancellationToken.ThrowIfCancellationRequested();

        CreateOutputDirectoryIfNeeded(_destinationFile);

        if (_fileService.CheckIfExists(_destinationFile))
        {
            // An alias, link or case variant of the source is the source itself. Replacing it would
            // destroy the data, and a move must never delete the source afterwards.
            if (_sourceFile == _destinationFile || PhysicalPath.AreSame(_sourceFile, _destinationFile))
            {
                State = OperationState.Skipped;
            }
            else if (_conflictPolicy == TransferConflictPolicy.Ask)
            {
                CurrentBlockedFile = (_sourceFile, _destinationFile);
                State = OperationState.Blocked;
            }
            else
            {
                await ContinueAsync(OperationContinuationOptions.CreateContinuationOptions(
                    _sourceFile, false, ToContinuationMode(_conflictPolicy)));
            }
        }
        else
        {
            await CopyFileAsync(_destinationFile);
        }
    }

    public async Task ContinueAsync(OperationContinuationOptions options)
    {
        switch (options.Mode)
        {
            case OperationContinuationMode.Skip:
                State = OperationState.Skipped;
                break;
            case OperationContinuationMode.Overwrite:
                await CopyFileAsync(_destinationFile, true);
                break;
            case OperationContinuationMode.OverwriteIfOlder:
                var sourceFileDateTime = GetLastModifiedDateTime(_sourceFile);
                var destinationFileDateTime = GetLastModifiedDateTime(_destinationFile);
                if (sourceFileDateTime > destinationFileDateTime)
                {
                    await CopyFileAsync(_destinationFile, true);
                }
                else
                {
                    State = OperationState.Skipped;
                }
                break;
            case OperationContinuationMode.Rename:
                await CopyFileAsync(options.NewFilePath);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(options.Mode), options.Mode, null);
        }

        SetFinalProgress();
    }

    private static OperationContinuationMode ToContinuationMode(TransferConflictPolicy policy) => policy switch
    {
        TransferConflictPolicy.Skip => OperationContinuationMode.Skip,
        TransferConflictPolicy.Overwrite => OperationContinuationMode.Overwrite,
        TransferConflictPolicy.OverwriteIfOlder => OperationContinuationMode.OverwriteIfOlder,
        _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, null)
    };

    private void CreateOutputDirectoryIfNeeded(string destinationFile)
    {
        var outputDirectory = _pathService.GetParentDirectory(destinationFile);
        if (!_directoryService.CheckIfExists(outputDirectory))
        {
            _directoryService.Create(outputDirectory);
        }
    }

    private DateTime GetLastModifiedDateTime(string filePath) =>
        _fileService.GetFile(filePath).LastModifiedDateTime;

    private async Task CopyFileAsync(string destinationFile, bool force = false)
    {
        try
        {
            _cancellationToken.ThrowIfCancellationRequested();

            State = OperationState.InProgress;
            var progress = new InlineProgress(value => CurrentProgress = value);
            var isCopied = await _fileService.CopyAsync(
                _sourceFile,
                destinationFile,
                _cancellationToken,
                force,
                progress);
            State = isCopied ? OperationState.Finished : OperationState.Failed;
            SetFinalProgress();
        }
        catch (OperationCanceledException)
        {
            State = OperationState.Cancelled;

            throw;
        }
    }

    private sealed class InlineProgress : IProgress<double>
    {
        private readonly Action<double> _callback;

        public InlineProgress(Action<double> callback)
        {
            _callback = callback;
        }

        public void Report(double value) => _callback(value);
    }
}