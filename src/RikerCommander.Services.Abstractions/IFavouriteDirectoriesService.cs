using System;
using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services.Abstractions;

public interface IFavouriteDirectoriesService
{
    IReadOnlyCollection<string> FavouriteDirectories { get; }

    event EventHandler<FavouriteDirectoriesListChangedEventArgs> DirectoryAdded;

    event EventHandler<FavouriteDirectoriesListChangedEventArgs> DirectoryRemoved;

    event EventHandler DirectoryOrderChanged;

    void AddDirectory(string fullPath);

    string GetDirectoryName(string fullPath);

    void SetDirectoryName(string fullPath, string name);

    void RemoveDirectory(string fullPath);

    void MoveDirectory(int fromIndex, int toIndex);

    bool ContainsDirectory(string fullPath);
}