using System;
using System.Collections.Generic;
using System.Linq;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.State;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.Dialogs.Archives;
using RikerCommander.ViewModels.Interfaces.Settings;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Settings;

public sealed class ArchivePackerSettingsViewModel : ViewModelBase, ISettingsViewModel
{
    private readonly ICreateArchiveStateService _createArchiveStateService;
    private readonly IReadOnlyList<ArchiveTypeViewModel> _availableArchiveTypes;
    private ArchiveTypeViewModel _selectedArchiveType;
    private ArchiveType _savedArchiveType;
    private bool _isActivated;

    public IReadOnlyList<ArchiveTypeViewModel> AvailableArchiveTypes => _availableArchiveTypes;

    public ArchiveTypeViewModel SelectedArchiveType
    {
        get => _selectedArchiveType;
        set => this.RaiseAndSetIfChanged(ref _selectedArchiveType, value);
    }

    public bool IsChanged => _isActivated && SelectedArchiveType?.ArchiveType != _savedArchiveType;

    public ArchivePackerSettingsViewModel(
        ICreateArchiveStateService createArchiveStateService,
        IArchiveTypeViewModelFactory archiveTypeViewModelFactory)
    {
        _createArchiveStateService = createArchiveStateService;
        _availableArchiveTypes = archiveTypeViewModelFactory.CreateForMultipleFiles();
        if (_availableArchiveTypes.Count == 0)
        {
            throw new InvalidOperationException("No archive formats are configured for packing.");
        }
    }

    public void Activate()
    {
        if (_isActivated)
        {
            return;
        }

        var state = _createArchiveStateService.GetState();
        SelectedArchiveType = _availableArchiveTypes
            .FirstOrDefault(type => type.ArchiveType == state.ArchiveType) ?? _availableArchiveTypes[0];
        _savedArchiveType = SelectedArchiveType.ArchiveType;
        _isActivated = true;
    }

    public void SaveChanges()
    {
        if (SelectedArchiveType is null || !_availableArchiveTypes.Contains(SelectedArchiveType))
        {
            throw new InvalidOperationException("Select a configured archive format before saving.");
        }

        _createArchiveStateService.SaveState(new CreateArchiveStateModel
        {
            ArchiveType = SelectedArchiveType.ArchiveType
        });
        _savedArchiveType = SelectedArchiveType.ArchiveType;
        _isActivated = true;
    }
}
