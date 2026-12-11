using System;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services.Abstractions;

public interface IFileSystemWatchingService
{
    event EventHandler<FileDeletedEventArgs> NodeDeleted;

    event EventHandler<FileCreatedEventArgs> NodeCreated;

    event EventHandler<FileChangedEventArgs> NodeChanged;

    event EventHandler<FileRenamedEventArgs> NodeRenamed;

    void StartWatching(string directory);

    void StopWatching(string directory);
}