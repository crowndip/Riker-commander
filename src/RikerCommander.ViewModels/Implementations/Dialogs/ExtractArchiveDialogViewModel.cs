using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Input;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.ViewModels.Implementations.Dialogs.Archives;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed class ExtractArchiveDialogViewModel :
    ParameterizedDialogViewModelBase<ExtractArchiveDialogResult, ExtractArchiveNavigationParameter>
{
    private string _archivePath = string.Empty;
    private string _mask = "*";
    private string _statusMessage = string.Empty;
    private bool _canExtract;

    public ExtractArchiveDialogViewModel()
    {
        Entries = new ObservableCollection<ArchiveEntrySelectionViewModel>();
        SelectAllCommand = ReactiveCommand.Create(() => SetSelected(true));
        SelectNoneCommand = ReactiveCommand.Create(() => SetSelected(false));
        SelectMatchingCommand = ReactiveCommand.Create(() => SetMatching(true));
        UnselectMatchingCommand = ReactiveCommand.Create(() => SetMatching(false));
        ExtractCommand = ReactiveCommand.Create(Extract, this.WhenAnyValue(viewModel => viewModel.CanExtract));
    }

    public ObservableCollection<ArchiveEntrySelectionViewModel> Entries { get; }

    public ICommand SelectAllCommand { get; }

    public ICommand SelectNoneCommand { get; }

    public ICommand SelectMatchingCommand { get; }

    public ICommand UnselectMatchingCommand { get; }

    public ICommand ExtractCommand { get; }

    public string ArchivePath
    {
        get => _archivePath;
        private set => this.RaiseAndSetIfChanged(ref _archivePath, value);
    }

    public string Mask
    {
        get => _mask;
        set => this.RaiseAndSetIfChanged(ref _mask, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public bool CanExtract
    {
        get => _canExtract;
        private set => this.RaiseAndSetIfChanged(ref _canExtract, value);
    }

    public override void Activate(ExtractArchiveNavigationParameter parameter)
    {
        ArchivePath = parameter?.ArchivePath ?? string.Empty;
        foreach (var existing in Entries)
        {
            existing.PropertyChanged -= OnEntryPropertyChanged;
        }

        Entries.Clear();
        foreach (var entry in parameter?.Entries ?? Array.Empty<ArchiveEntryInfo>())
        {
            var item = new ArchiveEntrySelectionViewModel(entry);
            item.PropertyChanged += OnEntryPropertyChanged;
            Entries.Add(item);
        }

        UpdateStatus();
    }

    private void SetSelected(bool selected)
    {
        foreach (var entry in Entries)
        {
            entry.IsSelected = selected;
        }

        UpdateStatus();
    }

    private void SetMatching(bool selected)
    {
        Regex[] patterns;
        try
        {
            patterns = (Mask ?? string.Empty)
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .DefaultIfEmpty("*")
                .Select(ToWildcardRegex)
                .ToArray();
        }
        catch (ArgumentException exception)
        {
            StatusMessage = exception.Message;
            return;
        }

        foreach (var entry in Entries.Where(entry => patterns.Any(pattern => pattern.IsMatch(entry.Key))))
        {
            entry.IsSelected = selected;
        }

        UpdateStatus();
    }

    private static Regex ToWildcardRegex(string mask) =>
        new($"^{Regex.Escape(mask).Replace("\\*", ".*").Replace("\\?", ".")}$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));

    private void OnEntryPropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(ArchiveEntrySelectionViewModel.IsSelected))
        {
            UpdateStatus();
        }
    }

    private void UpdateStatus()
    {
        var selected = Entries.Count(entry => entry.IsSelected);
        CanExtract = selected > 0;
        StatusMessage = $"{selected} of {Entries.Count} archive entries selected.";
    }

    private void Extract()
    {
        var selected = Entries
            .Where(entry => entry.IsSelected)
            .Select(entry => entry.Key)
            .ToArray();
        Close(new ExtractArchiveDialogResult(selected));
    }
}