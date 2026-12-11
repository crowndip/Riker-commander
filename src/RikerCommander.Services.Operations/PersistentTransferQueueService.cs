using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;
using Microsoft.Extensions.Logging;

namespace RikerCommander.Services.Operations;

/// <summary>
/// Durable, serial background queue for copy and move jobs. A queue entry is committed
/// atomically before execution. Interrupted entries are restored paused on the next
/// start so that the user can inspect and resume them deliberately.
/// </summary>
public sealed class PersistentTransferQueueService : ITransferQueueService, IDisposable
{
    private const int MaximumQueueEntries = 10_000;
    private const int MaximumFilesPerEntry = 250_000;
    private const int DocumentVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _gate = new();
    private readonly IOperationsFactory _operationsFactory;
    private readonly IOperationsStateService _operationsStateService;
    private readonly ILogger _logger;
    private readonly string _persistencePath;
    private readonly List<TransferQueueOperation> _queue = new();
    private readonly SemaphoreSlim _workSignal = new(0);
    private readonly CancellationTokenSource _shutdown = new();

    private TransferQueueOperation _runningOperation;
    private bool _disposed;

    public PersistentTransferQueueService(
        IOperationsFactory operationsFactory,
        IOperationsStateService operationsStateService,
        ILogger logger)
        : this(operationsFactory, operationsStateService, logger, GetDefaultPersistencePath())
    {
    }

    public PersistentTransferQueueService(
        IOperationsFactory operationsFactory,
        IOperationsStateService operationsStateService,
        ILogger logger,
        string persistencePath)
    {
        _operationsFactory = operationsFactory ?? throw new ArgumentNullException(nameof(operationsFactory));
        _operationsStateService = operationsStateService ?? throw new ArgumentNullException(nameof(operationsStateService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _persistencePath = string.IsNullOrWhiteSpace(persistencePath)
            ? throw new ArgumentException("A persistence path is required.", nameof(persistencePath))
            : persistencePath;

        RestoreQueue();
        _ = Task.Run(ProcessQueueAsync);
    }

    public Task<bool> EnqueueAsync(
        OperationType operationType,
        BinaryFileSystemOperationSettings settings)
    {
        ThrowIfDisposed();
        if (operationType is not (OperationType.Copy or OperationType.Move))
        {
            throw new ArgumentOutOfRangeException(
                nameof(operationType), operationType, "Only copy and move operations are transferable queue jobs.");
        }
        ArgumentNullException.ThrowIfNull(settings);

        var entry = TransferQueueEntry.Create(operationType, settings);
        ValidateEntry(entry);
        var operation = new TransferQueueOperation(this, entry, false);

        lock (_gate)
        {
            if (_queue.Count >= MaximumQueueEntries)
            {
                throw new InvalidOperationException($"The transfer queue limit of {MaximumQueueEntries} jobs was reached.");
            }

            _queue.Add(operation);
            try
            {
                PersistQueueLocked(true);
            }
            catch
            {
                _queue.Remove(operation);
                throw;
            }
        }

        _operationsStateService.AddOperation(operation);
        NotifyOrderChanged();
        SignalWork();
        return operation.Completion;
    }

    internal bool CanMove(TransferQueueOperation operation, int offset)
    {
        lock (_gate)
        {
            var index = _queue.IndexOf(operation);
            var target = index + offset;
            return index >= 0 && operation != _runningOperation && target >= 0 && target < _queue.Count &&
                   _queue[target] != _runningOperation;
        }
    }

    internal void Move(TransferQueueOperation operation, int offset)
    {
        lock (_gate)
        {
            var index = _queue.IndexOf(operation);
            var target = index + offset;
            if (index < 0 || operation == _runningOperation || target < 0 || target >= _queue.Count ||
                _queue[target] == _runningOperation)
            {
                return;
            }

            _queue.RemoveAt(index);
            _queue.Insert(target, operation);
            PersistQueueLocked();
        }

        NotifyOrderChanged();
        SignalWork();
    }

    internal void CancelQueued(TransferQueueOperation operation)
    {
        var removed = false;
        lock (_gate)
        {
            if (operation != _runningOperation)
            {
                removed = _queue.Remove(operation);
                if (removed)
                {
                    PersistQueueLocked();
                }
            }
        }

        if (removed)
        {
            operation.CancelWhileQueued();
            NotifyOrderChanged();
            SignalWork();
        }
    }

    internal void QueueChanged(TransferQueueOperation operation)
    {
        lock (_gate)
        {
            if (_queue.Contains(operation))
            {
                PersistQueueLocked();
            }
        }
    }

    internal void SignalWork()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _workSignal.Release();
        }
        catch (ObjectDisposedException)
        {
            // Shutdown raced with a final UI command.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shutdown.Cancel();
        _workSignal.Dispose();
        _shutdown.Dispose();
    }

    private async Task ProcessQueueAsync()
    {
        while (!_shutdown.IsCancellationRequested)
        {
            try
            {
                await _workSignal.WaitAsync(_shutdown.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            while (TryTakeNext(out var operation))
            {
                try
                {
                    var settings = BuildRemainingSettings(operation.Entry);
                    UpdateEntrySettings(operation.Entry, settings);
                    lock (_gate)
                    {
                        PersistQueueLocked();
                    }

                    if (!HasWork(operation.Entry.OperationType, settings))
                    {
                        operation.CompleteWithoutRunning(true);
                        FinishOperation(operation);
                        continue;
                    }

                    var inner = operation.Entry.OperationType == OperationType.Copy
                        ? _operationsFactory.CreateCopyOperation(settings)
                        : _operationsFactory.CreateMoveOperation(settings);
                    var completed = await operation.RunAttemptAsync(inner);
                    if (completed)
                    {
                        FinishOperation(operation);
                    }
                    else
                    {
                        lock (_gate)
                        {
                            _runningOperation = null;
                            PersistQueueLocked();
                        }
                        NotifyOrderChanged();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Background transfer {TransferId} failed.", operation.QueueId);
                    operation.CompleteWithoutRunning(false);
                    FinishOperation(operation);
                }
            }
        }
    }

    private bool TryTakeNext(out TransferQueueOperation operation)
    {
        lock (_gate)
        {
            if (_runningOperation is not null)
            {
                operation = null;
                return false;
            }

            operation = _queue.FirstOrDefault(item => !item.IsPaused && item.State == OperationState.NotStarted);
            if (operation is null)
            {
                return false;
            }

            _runningOperation = operation;
            return true;
        }
    }

    private void FinishOperation(TransferQueueOperation operation)
    {
        lock (_gate)
        {
            if (_runningOperation == operation)
            {
                _runningOperation = null;
            }
            _queue.Remove(operation);
            PersistQueueLocked();
        }

        NotifyOrderChanged();
        SignalWork();
    }

    private void RestoreQueue()
    {
        if (!File.Exists(_persistencePath))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(_persistencePath);
            var document = JsonSerializer.Deserialize<TransferQueueDocument>(json, JsonOptions);
            if (document is null || document.Version != DocumentVersion)
            {
                throw new InvalidDataException("Unsupported transfer queue document version.");
            }

            var entries = (document.Entries ?? new List<TransferQueueEntry>())
                .Take(MaximumQueueEntries)
                .ToArray();
            foreach (var entry in entries)
            {
                ValidateEntry(entry);
            }

            foreach (var entry in entries)
            {
                // A transfer that survived process termination is always restored paused.
                // This prevents unattended destructive move retries after a crash.
                entry.IsPaused = true;
                var operation = new TransferQueueOperation(this, entry, true);
                _queue.Add(operation);
                _operationsStateService.AddOperation(operation);
            }

            lock (_gate)
            {
                PersistQueueLocked();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {
            _logger.LogError(ex, "Could not restore the durable background transfer queue.");
            QuarantineInvalidQueue();
            _queue.Clear();
        }
    }

    private void PersistQueueLocked(bool throwOnFailure = false)
    {
        try
        {
            var directory = Path.GetDirectoryName(_persistencePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var document = new TransferQueueDocument
            {
                Version = DocumentVersion,
                Entries = _queue.Select(operation => operation.Entry).ToList()
            };
            var json = JsonSerializer.Serialize(document, JsonOptions);
            var temporaryPath = _persistencePath + ".tmp";
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _persistencePath, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Could not persist the background transfer queue.");
            if (throwOnFailure)
            {
                throw new IOException("The transfer could not be queued because its durable queue entry was not saved.", ex);
            }
        }
    }

    private static BinaryFileSystemOperationSettings BuildRemainingSettings(TransferQueueEntry entry)
    {
        var settings = entry.ToSettings();
        var isResumed = entry.HasStarted;
        entry.HasStarted = true;
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in settings.FilesDictionary)
        {
            // A fresh transfer must see every existing destination as a conflict; only a resumed run
            // may infer that a matching destination was already copied before the interruption.
            if (!isResumed || !File.Exists(pair.Key) || !LooksLikeCompletedCopy(pair.Key, pair.Value))
            {
                files[pair.Key] = pair.Value;
            }
        }

        var emptyDirectories = settings.EmptyDirectories
            .Where(path => !Directory.Exists(path))
            .ToArray();

        return new BinaryFileSystemOperationSettings(
            settings.InputTopLevelDirectories,
            settings.InputTopLevelFiles,
            settings.OutputTopLevelDirectories,
            settings.OutputTopLevelFiles,
            files,
            emptyDirectories,
            settings.SourceDirectory,
            settings.TargetDirectory,
            settings.ConflictPolicy);
    }

    private static bool LooksLikeCompletedCopy(string source, string destination)
    {
        if (!File.Exists(source) || !File.Exists(destination))
        {
            return false;
        }

        try
        {
            var sourceInfo = new FileInfo(source);
            var destinationInfo = new FileInfo(destination);
            return sourceInfo.Length == destinationInfo.Length &&
                   Math.Abs((sourceInfo.LastWriteTimeUtc - destinationInfo.LastWriteTimeUtc).TotalSeconds) <= 2;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool HasWork(OperationType operationType, BinaryFileSystemOperationSettings settings)
    {
        if (settings.FilesDictionary.Count > 0 || settings.EmptyDirectories.Count > 0)
        {
            return true;
        }

        if (operationType == OperationType.Copy)
        {
            return false;
        }

        return settings.InputTopLevelFiles.Any(File.Exists) ||
               settings.InputTopLevelDirectories.Any(Directory.Exists);
    }

    private static void UpdateEntrySettings(
        TransferQueueEntry entry,
        BinaryFileSystemOperationSettings settings)
    {
        entry.InputTopLevelDirectories = new List<string>(settings.InputTopLevelDirectories);
        entry.InputTopLevelFiles = new List<string>(settings.InputTopLevelFiles);
        entry.OutputTopLevelDirectories = new List<string>(settings.OutputTopLevelDirectories);
        entry.OutputTopLevelFiles = new List<string>(settings.OutputTopLevelFiles);
        entry.FilesDictionary = new Dictionary<string, string>(settings.FilesDictionary);
        entry.EmptyDirectories = new List<string>(settings.EmptyDirectories);
        entry.SourceDirectory = settings.SourceDirectory;
        entry.TargetDirectory = settings.TargetDirectory;
    }

    private static void ValidateEntry(TransferQueueEntry entry)
    {
        if (entry is null)
        {
            throw new InvalidDataException("The transfer queue contains a null entry.");
        }
        if (entry.Id == Guid.Empty)
        {
            throw new InvalidDataException("The transfer queue contains an entry without an identifier.");
        }
        if (entry.OperationType is not (OperationType.Copy or OperationType.Move))
        {
            throw new InvalidDataException("The transfer queue contains an unsupported operation.");
        }
        if (!Enum.IsDefined(entry.ConflictPolicy))
        {
            throw new InvalidDataException("The transfer queue contains an unsupported conflict policy.");
        }
        if ((entry.FilesDictionary?.Count ?? 0) > MaximumFilesPerEntry)
        {
            throw new InvalidDataException($"A transfer exceeds the {MaximumFilesPerEntry} file safety limit.");
        }
        if ((entry.EmptyDirectories?.Count ?? 0) > MaximumFilesPerEntry)
        {
            throw new InvalidDataException($"A transfer exceeds the {MaximumFilesPerEntry} directory safety limit.");
        }
    }

    private void NotifyOrderChanged()
    {
        TransferQueueOperation[] operations;
        lock (_gate)
        {
            operations = _queue.ToArray();
        }
        foreach (var operation in operations)
        {
            operation.NotifyOrderChanged();
        }
    }

    private void QuarantineInvalidQueue()
    {
        try
        {
            if (!File.Exists(_persistencePath))
            {
                return;
            }

            var invalidPath = _persistencePath + ".invalid-" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            File.Move(_persistencePath, invalidPath, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Could not quarantine an invalid background transfer queue.");
        }
    }

    private static string GetDefaultPersistencePath()
    {
        var root = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(root))
        {
            root = AppContext.BaseDirectory;
        }
        return Path.Combine(root, "RikerCommander", "transfer-queue.json");
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(PersistentTransferQueueService));
        }
    }
}
