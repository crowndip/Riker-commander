using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed partial class FileTransferDialogViewModel
    : ParameterizedDialogViewModelBase<FileTransferDialogResult, FileTransferNavigationParameter>
{
    private const string DefaultMultipleMask = "*.*";

    private readonly IDirectoryService _directoryService;
    private readonly INodeService _nodeService;
    private readonly ISystemDialogService _systemDialogService;
    private FileTransferNavigationParameter _parameter;
    private string _confirmedDirectoryCreation;

    [Reactive] private string _title;
    [Reactive] private string _summary;
    [Reactive] private string _destinationDirectory;
    [Reactive] private string _destinationName;
    [Reactive] private string _validationError;
    [Reactive] private bool _isSingleItem;
    [Reactive] private ConflictPolicyOption _selectedConflictPolicy;

    public IReadOnlyList<ConflictPolicyOption> ConflictPolicies { get; } = new[]
    {
        new ConflictPolicyOption(TransferConflictPolicy.Ask, "Ask for every existing file"),
        new ConflictPolicyOption(TransferConflictPolicy.Skip, "Skip existing files"),
        new ConflictPolicyOption(TransferConflictPolicy.Overwrite, "Overwrite existing files"),
        new ConflictPolicyOption(TransferConflictPolicy.OverwriteIfOlder, "Overwrite older files only")
    };

    public ICommand ConfirmCommand { get; }
    public ICommand BrowseCommand { get; }

    public FileTransferDialogViewModel(IDirectoryService directoryService, INodeService nodeService,
        ISystemDialogService systemDialogService)
    {
        _directoryService = directoryService;
        _nodeService = nodeService;
        _systemDialogService = systemDialogService;
        ConfirmCommand = ReactiveCommand.Create(Confirm);
        BrowseCommand = ReactiveCommand.CreateFromTask(BrowseAsync);
    }

    public override void Activate(FileTransferNavigationParameter parameter)
    {
        _parameter = parameter;
        _confirmedDirectoryCreation = null;
        Title = parameter.IsMove ? "Move / Rename" : "Copy";
        IsSingleItem = parameter.Sources.Count == 1;
        Summary = IsSingleItem
            ? $"{Title}: {Path.GetFileName(Path.TrimEndingDirectorySeparator(parameter.Sources[0]))}"
            : $"{Title} {parameter.Sources.Count} selected items (including subfolders).";
        DestinationDirectory = parameter.DestinationDirectory;
        DestinationName = IsSingleItem
            ? Path.GetFileName(Path.TrimEndingDirectorySeparator(parameter.Sources[0]))
            : DefaultMultipleMask;
        SelectedConflictPolicy = ConflictPolicies.First(option => option.Policy == parameter.InitialConflictPolicy);
        ValidationError = string.Empty;
    }

    private async Task BrowseAsync()
    {
        var directory = await _systemDialogService.GetDirectoryAsync(DestinationDirectory);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            DestinationDirectory = directory;
            ValidationError = string.Empty;
        }
    }

    private void Confirm()
    {
        ValidationError = string.Empty;
        try
        {
            var plan = BuildPlan();
            if (plan.DirectoryToCreate is not null &&
                !PhysicalPath.Comparer.Equals(_confirmedDirectoryCreation, plan.DirectoryToCreate))
            {
                // Nothing is created here: the directory is only created after this second, explicit confirmation.
                _confirmedDirectoryCreation = plan.DirectoryToCreate;
                ValidationError = $"The destination directory does not exist: '{plan.DirectoryToCreate}'. " +
                                  $"Press {Title} again to create it and continue.";
                return;
            }

            Close(new FileTransferDialogResult(plan.Destinations,
                SelectedConflictPolicy?.Policy ?? TransferConflictPolicy.Ask, plan.DirectoryToCreate));
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException
                                              or UnauthorizedAccessException)
        {
            ValidationError = exception.Message;
        }
    }

    private TransferPlan BuildPlan()
    {
        if (_parameter is null || _parameter.Sources.Count == 0)
        {
            throw new InvalidOperationException("No transfer sources were supplied.");
        }
        if (string.IsNullOrWhiteSpace(DestinationDirectory))
        {
            throw new ArgumentException("Choose a destination directory.");
        }
        var destinationDirectory = Path.GetFullPath(DestinationDirectory.Trim(), _parameter.SourceDirectory);
        if (OperatingSystem.IsWindows() && destinationDirectory.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(HasTrailingAlias))
        {
            throw new ArgumentException("Destination directory components cannot end with a dot or space.");
        }
        var directoryToCreate = GetDirectoryToCreate(destinationDirectory);
        var mask = DestinationName ?? string.Empty;
        if (!IsSingleItem && string.IsNullOrWhiteSpace(mask))
        {
            mask = DefaultMultipleMask;
        }
        if (!IsValidMask(mask))
        {
            throw new ArgumentException("Enter a valid new name or mask without directory separators or a trailing dot/space.");
        }

        var comparer = PhysicalPath.Comparer;
        var sources = _parameter.Sources.Select(path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)))
            .Distinct(comparer).ToArray();
        foreach (var source in sources)
        {
            if (!_nodeService.CheckIfExists(source))
            {
                throw new FileNotFoundException($"The source no longer exists: '{source}'.");
            }
        }
        var directories = sources.Where(_directoryService.CheckIfExists).ToArray();
        var resolvedSources = sources.ToDictionary(source => source, PhysicalPath.Resolve, comparer);
        var resolvedDirectories = directories.Select(directory => resolvedSources[directory]).ToArray();
        var resolvedDestinationDirectory = PhysicalPath.Resolve(destinationDirectory);
        var destinations = new Dictionary<string, string>(comparer);
        var targets = new HashSet<string>(comparer);
        foreach (var source in sources)
        {
            // Branch listings may mark both a directory and files already inside it.
            if (directories.Any(parent => !comparer.Equals(parent, source) && IsInside(source, parent)))
            {
                continue;
            }
            var sourceName = Path.GetFileName(source);
            if (string.IsNullOrEmpty(sourceName))
            {
                throw new IOException("A filesystem root cannot be transferred as a named item.");
            }
            var isDirectory = directories.Contains(source, comparer);
            if (_parameter.IsMove && isDirectory && IsReparsePoint(source))
            {
                throw new IOException($"A link or junction cannot be moved because its target would be copied and the link deleted: '{source}'. Copy it or rename it in place instead.");
            }

            var name = TransferRenameMask.Apply(mask, sourceName, isDirectory);
            if (!IsValidName(name))
            {
                throw new ArgumentException($"Enter a valid new name or mask without directory separators or a trailing dot/space (the mask produced '{name}').");
            }
            var destination = Path.Combine(destinationDirectory, name);
            var resolvedDestination = Path.Combine(resolvedDestinationDirectory, name);
            if (_nodeService.CheckIfExists(destination))
            {
                resolvedDestination = PhysicalPath.Resolve(destination);
            }

            var sameItem = comparer.Equals(resolvedSources[source], resolvedDestination);
            if (sameItem)
            {
                // Only a move that changes the letter case of the very same item is a real rename.
                if (!_parameter.IsMove || !PhysicalPath.IsCaseOnlyRename(source, destination))
                {
                    throw new IOException("The destination cannot be a selected source or inside a selected directory. Choose another directory or name.");
                }
            }
            else if (sources.Any(path => !comparer.Equals(path, source) &&
                                         comparer.Equals(resolvedSources[path], resolvedDestination)) ||
                     resolvedDirectories.Any(path => IsInside(resolvedDestination, path)))
            {
                throw new IOException("The destination cannot be a selected source or inside a selected directory. Choose another directory or name.");
            }
            if (!targets.Add(resolvedDestination))
            {
                throw new IOException($"Several selected items would use the same destination: '{destination}'.");
            }
            if (!sameItem && _nodeService.CheckIfExists(destination) &&
                isDirectory != _directoryService.CheckIfExists(destination))
            {
                throw new IOException($"A file and directory cannot replace each other: '{destination}'.");
            }
            destinations.Add(source, destination);
        }
        return new TransferPlan(destinations, directoryToCreate);
    }

    private string GetDirectoryToCreate(string destinationDirectory)
    {
        if (_directoryService.CheckIfExists(destinationDirectory))
        {
            return null;
        }
        if (_nodeService.CheckIfExists(destinationDirectory))
        {
            throw new IOException("The destination directory path is an existing file. Choose a directory.");
        }

        var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(destinationDirectory));
        while (!string.IsNullOrEmpty(parent))
        {
            if (_directoryService.CheckIfExists(parent))
            {
                return destinationDirectory;
            }
            if (_nodeService.CheckIfExists(parent))
            {
                throw new IOException($"The destination directory cannot be created below the file '{parent}'.");
            }
            parent = Path.GetDirectoryName(parent);
        }
        throw new DirectoryNotFoundException("The destination directory does not exist and its drive or root was not found. Choose an existing directory.");
    }

    private static bool IsValidMask(string mask) =>
        !string.IsNullOrWhiteSpace(mask) && mask is not ("." or "..") &&
        !mask.Contains(Path.DirectorySeparatorChar) && !mask.Contains(Path.AltDirectorySeparatorChar) &&
        mask.Where(character => character is not ('*' or '?'))
            .All(character => Array.IndexOf(Path.GetInvalidFileNameChars(), character) < 0) &&
        !(OperatingSystem.IsWindows() && !TransferRenameMask.HasWildcards(mask) && HasTrailingAlias(mask));

    private static bool IsValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name is not ("." or "..") &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
        !(OperatingSystem.IsWindows() && HasTrailingAlias(name));

    private static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool HasTrailingAlias(string name) => name.EndsWith('.') || name.EndsWith(' ');

    private static bool IsInside(string path, string directory) =>
        path.StartsWith(Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar,
            PhysicalPath.Comparison);

    private sealed record TransferPlan(Dictionary<string, string> Destinations, string DirectoryToCreate);

    public sealed class ConflictPolicyOption
    {
        public ConflictPolicyOption(TransferConflictPolicy policy, string label)
        {
            Policy = policy;
            Label = label;
        }

        public TransferConflictPolicy Policy { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }
}
