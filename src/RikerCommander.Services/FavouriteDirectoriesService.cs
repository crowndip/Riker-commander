using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RikerCommander.DataAccess.Models;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.EventArgs;

namespace RikerCommander.Services;

public class FavouriteDirectoriesService : IFavouriteDirectoriesService
{
    private const string FavouriteDirectoriesKey = "FavouriteDirectories";

    private readonly IUnitOfWorkFactory _unitOfWorkFactory;
    private readonly IPathService _pathService;
    private readonly IHomeDirectoryProvider _homeDirectoryProvider;

    private readonly List<string> _favouriteDirectories;
    private readonly Dictionary<string, string> _directoryNames;

    public IReadOnlyCollection<string> FavouriteDirectories => _favouriteDirectories;

    public event EventHandler<FavouriteDirectoriesListChangedEventArgs> DirectoryAdded;

    public event EventHandler<FavouriteDirectoriesListChangedEventArgs> DirectoryRemoved;

    public event EventHandler DirectoryOrderChanged;

    public FavouriteDirectoriesService(
        IUnitOfWorkFactory unitOfWorkFactory,
        IPathService pathService,
        IHomeDirectoryProvider homeDirectoryProvider)
    {
        _unitOfWorkFactory = unitOfWorkFactory;
        _pathService = pathService;
        _homeDirectoryProvider = homeDirectoryProvider;
        _directoryNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        _favouriteDirectories = GetFavouriteDirectories();
    }

    public void AddDirectory(string fullPath)
    {
        var preprocessedPath = PreprocessPath(fullPath);
        if (_favouriteDirectories.Contains(preprocessedPath))
        {
            return;
        }

        _favouriteDirectories.Add(preprocessedPath);
        SaveFavouriteDirectories();
        DirectoryAdded.Raise(this, CreateArgs(preprocessedPath));
    }

    public string GetDirectoryName(string fullPath)
    {
        var name = GetStoredName(fullPath);
        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        var path = PreprocessPath(fullPath) ?? fullPath;
        var trimmedPath = path?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return Path.GetFileName(trimmedPath) is { Length: > 0 } fileName ? fileName : path;
    }

    public void SetDirectoryName(string fullPath, string name)
    {
        var path = PreprocessPath(fullPath);
        if (!_favouriteDirectories.Contains(path))
        {
            throw new System.InvalidOperationException("The directory is not in the hotlist.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            _directoryNames.Remove(path);
        }
        else
        {
            _directoryNames[path] = name.Trim();
        }

        SaveFavouriteDirectories();
    }

    public void RemoveDirectory(string fullPath)
    {
        var preprocessedPath = PreprocessPath(fullPath);
        if (_favouriteDirectories.Remove(preprocessedPath))
        {
            _directoryNames.Remove(preprocessedPath);
            SaveFavouriteDirectories();
            DirectoryRemoved.Raise(this, CreateArgs(preprocessedPath));
        }
    }

    public void MoveDirectory(int fromIndex, int toIndex)
    {
        if ((uint) fromIndex >= (uint) _favouriteDirectories.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(fromIndex));
        }
        if ((uint) toIndex >= (uint) _favouriteDirectories.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(toIndex));
        }

        var path = _favouriteDirectories[fromIndex];

        _favouriteDirectories.RemoveAt(fromIndex);
        _favouriteDirectories.Insert(toIndex, path);

        SaveFavouriteDirectories();
        DirectoryOrderChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool ContainsDirectory(string fullPath)
    {
        var preprocessedPath = PreprocessPath(fullPath);

        return _favouriteDirectories.Contains(preprocessedPath);
    }

    private List<string> GetFavouriteDirectories()
    {
        using var uow = _unitOfWorkFactory.Create();
        var repository = uow.GetRepository<FavouriteDirectories>();
        var savedDirectories = repository.GetById(FavouriteDirectoriesKey)?.Directories;
        if (savedDirectories is null)
        {
            return GetDefaultDirectories().ToList();
        }

        foreach (var directory in savedDirectories)
        {
            if (!string.IsNullOrWhiteSpace(directory.FullPath) && !string.IsNullOrWhiteSpace(directory.Name))
            {
                _directoryNames[directory.FullPath] = directory.Name;
            }
        }

        return savedDirectories.Select(directory => directory.FullPath).ToList();
    }

    private IEnumerable<string> GetDefaultDirectories() =>
        Enumerable.Repeat(_homeDirectoryProvider.HomeDirectoryPath, 1);

    private string PreprocessPath(string path) => _pathService.RightTrimPathSeparators(path);

    private string GetStoredName(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return null;
        }

        var path = PreprocessPath(fullPath);
        if (!string.IsNullOrWhiteSpace(path) && _directoryNames.TryGetValue(path, out var normalizedName))
        {
            return normalizedName;
        }

        return _directoryNames.TryGetValue(fullPath, out var name) ? name : null;
    }

    private void SaveFavouriteDirectories()
    {
        using var uow = _unitOfWorkFactory.Create();
        var repository = uow.GetRepository<FavouriteDirectories>();
        var directories = FavouriteDirectories.Select(path => CreateFrom(path, GetStoredName(path))).ToList();
        var dbEntity = CreateFrom(directories);

        repository.Upsert(FavouriteDirectoriesKey, dbEntity);
    }

    private static FavouriteDirectory CreateFrom(string fullPath, string name) => new()
    {
        FullPath = fullPath,
        Name = name
    };

    private static FavouriteDirectories CreateFrom(List<FavouriteDirectory> directories) => new()
    {
        Directories = directories
    };

    private static FavouriteDirectoriesListChangedEventArgs CreateArgs(string path) => new(path);
}