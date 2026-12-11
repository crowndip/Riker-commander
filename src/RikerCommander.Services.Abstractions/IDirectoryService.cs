using System;
using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.Services.Abstractions.Specifications;

namespace RikerCommander.Services.Abstractions;

public interface IDirectoryService
{
    string SelectedDirectory { get; set; }

    event EventHandler<SelectedDirectoryChangedEventArgs> SelectedDirectoryChanged;

    bool Create(string directory);

    long CalculateSize(string directory);

    DirectoryModel GetDirectory(string directory);

    DirectoryModel GetParentDirectory(string directory);

    IReadOnlyList<DirectoryModel> GetChildDirectories(string directory, ISpecification<DirectoryModel> specification = null);

    IReadOnlyList<string> GetEmptyDirectoriesRecursively(string directory);

    bool CheckIfExists(string directory);

    IEnumerable<string> GetFilesRecursively(string directory);

    IEnumerable<string> GetDirectoriesRecursively(string directory);

    IEnumerable<string> GetNodesRecursively(string directory);

    bool RemoveRecursively(string directory);

    bool Rename(string directoryPath, string newName);
}