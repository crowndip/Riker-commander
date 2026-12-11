using System;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Operations.Archive;

public class PackOperation : StatefulOperationWithProgressBase, IInternalOperation
{
    private readonly IArchiveWriter _archiveWriter;
    private readonly IDirectoryService _directoryService;
    private readonly IPathService _pathService;
    private readonly PackOperationSettings _settings;

    public PackOperation(
        IArchiveWriter archiveWriter,
        IDirectoryService directoryService,
        IPathService pathService,
        PackOperationSettings settings)
    {
        _archiveWriter = archiveWriter;
        _directoryService = directoryService;
        _pathService = pathService;
        _settings = settings;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            CreateOutputDirectoryIfNeeded(_settings.TargetDirectory);

            State = OperationState.InProgress;
            var progress = new InlineProgress(value => CurrentProgress = value);
            await _archiveWriter.PackAsync(
                _settings.InputTopLevelFiles,
                _settings.InputTopLevelDirectories,
                _settings.SourceDirectory,
                _settings.OutputTopLevelFile,
                cancellationToken,
                progress);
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

    private void CreateOutputDirectoryIfNeeded(string outputFilePath)
    {
        var outputDirectory = _pathService.GetParentDirectory(outputFilePath);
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