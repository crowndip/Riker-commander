using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.State;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.Dialogs.Archives;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Services.Interfaces;
using DynamicData;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public partial class CreateArchiveDialogViewModel : ParameterizedDialogViewModelBase<CreateArchiveDialogResult, CreateArchiveNavigationParameter>
{
    private readonly INodeService _nodeService;
    private readonly IArchiveTypeViewModelFactory _archiveTypeViewModelFactory;
    private readonly ISystemDialogService _systemDialogService;
    private readonly ICreateArchiveStateService _createArchiveStateService;
    private readonly ObservableCollection<ArchiveTypeViewModel> _availableArchiveTypes;

    [Reactive] private string _archivePath;

    public IEnumerable<ArchiveTypeViewModel> AvailableArchiveTypes => _availableArchiveTypes;

    [Reactive] private ArchiveTypeViewModel _selectedArchiveType;

    [Reactive] private int _compressionLevel = 5;

    public IReadOnlyList<int> CompressionLevels { get; } = Enumerable.Range(0, 10).ToArray();

    public ICommand SelectPathCommand { get; }

    public ICommand CreateCommand { get; }

    public CreateArchiveDialogViewModel(
        INodeService nodeService,
        IArchiveTypeViewModelFactory archiveTypeViewModelFactory,
        ISystemDialogService systemDialogService,
        ICreateArchiveStateService createArchiveStateService)
    {
        _nodeService = nodeService;
        _archiveTypeViewModelFactory = archiveTypeViewModelFactory;
        _systemDialogService = systemDialogService;
        _createArchiveStateService = createArchiveStateService;
        _availableArchiveTypes = new ObservableCollection<ArchiveTypeViewModel>();

        this.WhenAnyValue(x => x.SelectedArchiveType)
            .Buffer(2, 1)
            .Select(b => (Previous: b[0], Current: b[1]))
            .Subscribe(values => ArchivePath = GetUpdatedArchivePath(values.Previous, values.Current));
        var canCreate = this.WhenAnyValue(x => x.ArchivePath,
            CheckIfPathIsValid);

        SelectPathCommand = ReactiveCommand.CreateFromTask(SelectPathAsync);
        CreateCommand = ReactiveCommand.Create(CreateArchive, canCreate);

        ArchivePath = string.Empty;
    }

    public override void Activate(CreateArchiveNavigationParameter parameter)
    {
        var archiveTypeViewModels = parameter.IsPackingSingleFile
            ? _archiveTypeViewModelFactory.CreateForSingleFile()
            : _archiveTypeViewModelFactory.CreateForMultipleFiles();
        _availableArchiveTypes.AddRange(archiveTypeViewModels);
        var state = _createArchiveStateService.GetState();
        SelectedArchiveType = GetSelectedArchiveType(state);
        CompressionLevel = Math.Clamp(state.CompressionLevel, 0, 9);

        ArchivePath = $"{parameter.DefaultArchivePath}.{SelectedArchiveType.Name}";
    }

    private async Task SelectPathAsync()
    {
        var path = await _systemDialogService.GetFileAsync(ArchivePath);
        if (!string.IsNullOrWhiteSpace(path))
        {
            ArchivePath = path;
        }
    }

    private void CreateArchive()
    {
        SaveState();

        Close(new CreateArchiveDialogResult(ArchivePath, SelectedArchiveType.ArchiveType, CompressionLevel));
    }

    private void SaveState()
    {
        var state = new CreateArchiveStateModel
        {
            ArchiveType = SelectedArchiveType.ArchiveType,
            CompressionLevel = CompressionLevel
        };

        _createArchiveStateService.SaveState(state);
    }

    private bool CheckIfPathIsValid(string path) =>
        !string.IsNullOrWhiteSpace(path) &&
        !_nodeService.CheckIfExists(path);

    private string GetUpdatedArchivePath(ArchiveTypeViewModel previous, ArchiveTypeViewModel current)
    {
        var currentExtensionLength = previous?.Name?.Length ?? 0;
        var archivePathWithoutExtension = ArchivePath[..^currentExtensionLength];

        return $"{archivePathWithoutExtension}{current.Name}";
    }

    private ArchiveTypeViewModel GetSelectedArchiveType(CreateArchiveStateModel stateModel)
    {
        var archiveType = stateModel.ArchiveType;

        return _availableArchiveTypes.SingleOrDefault(vm => vm.ArchiveType == archiveType) ??
               _availableArchiveTypes.First();
    }
}