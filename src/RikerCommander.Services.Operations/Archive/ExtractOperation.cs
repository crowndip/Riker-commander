using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations.Archive;

public class ExtractOperation : StatefulOperationWithProgressBase, IInternalOperation
{
    private readonly IArchiveReader _archiveReader;
    private readonly IDirectoryService _directoryService;
    private readonly string _archiveFilePath;
    private readonly string _outputDirectory;
    private readonly IReadOnlyCollection<string> _selectedEntries;

    public ExtractOperation(
        IArchiveReader archiveReader,
        IDirectoryService directoryService,
        string archiveFilePath,
        string outputDirectory,
        IReadOnlyCollection<string> selectedEntries = null)
    {
        _archiveReader = archiveReader;
        _directoryService = directoryService;
        _archiveFilePath = archiveFilePath;
        _outputDirectory = outputDirectory;
        _selectedEntries = selectedEntries;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            CreateOutputDirectoryIfNeeded(_outputDirectory);

            State = OperationState.InProgress;
            var progress = new InlineProgress(value => CurrentProgress = value);
            if (_selectedEntries is null)
            {
                await _archiveReader.ExtractAsync(
                    _archiveFilePath,
                    _outputDirectory,
                    cancellationToken,
                    progress);
            }
            else
            {
                await _archiveReader.ExtractSelectedAsync(
                    _archiveFilePath,
                    _outputDirectory,
                    _selectedEntries,
                    cancellationToken,
                    progress);
            }
            State = OperationState.Finished;
            SetFinalProgress();
        }
        catch (OperationCanceledException)
        {
            State = OperationState.Cancelled;

            throw;
        }
        catch
        {
            State = OperationState.Failed;

            throw;
        }
    }

    private void CreateOutputDirectoryIfNeeded(string outputDirectory)
    {
        if (!_directoryService.CheckIfExists(outputDirectory))
        {
            _directoryService.Create(outputDirectory);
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