using System;
using System.Collections.Generic;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.EventArgs;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Services.Implementations;

public class FilesOperationsMediator : IFilesOperationsMediator
{
    private readonly IDirectoryService _directoryService;

    public string OutputDirectory => InactiveFilesPanelViewModel.CurrentDirectory;

    public IFilesPanelViewModel ActiveFilesPanelViewModel { get; private set; }

    public IFilesPanelViewModel InactiveFilesPanelViewModel { get; private set; }

    public bool IsQuickViewEnabled { get; private set; }

    public bool ArePanelsVertical { get; private set; }

    public bool IsSeparateTreeVisible { get; private set; }

    public bool IsTransferManagerVisible { get; private set; }

    public bool IsSizeTreeEnabled { get; private set; }

    public const double MinZoomLevel = 0.5;

    public const double MaxZoomLevel = 2.0;

    public double ZoomLevel { get; private set; } = 1.0;

    public FtpRemotePanelViewModel RemotePanelViewModel { get; private set; }

    public IFilesPanelViewModel RemotePanelOwner { get; private set; }

    public event EventHandler<EventArgs> ActiveFilesPanelChanged;

    public event EventHandler<EventArgs> QuickViewChanged;

    public event EventHandler<EventArgs> PanelLayoutChanged;

    public event EventHandler<EventArgs> RemotePanelChanged;

    public event EventHandler<EventArgs> SizeTreeChanged;

    public FilesOperationsMediator(
        IDirectoryService directoryService)
    {
        _directoryService = directoryService;

        SubscribeToEvents();
    }

    public void Register(IFilesPanelViewModel activeFilesPanelViewModel, IFilesPanelViewModel inactiveFilesPanelViewModel)
    {
        (ActiveFilesPanelViewModel, InactiveFilesPanelViewModel) = (activeFilesPanelViewModel, inactiveFilesPanelViewModel);

        SubscribeToEvents(ActiveFilesPanelViewModel);
        SubscribeToEvents(InactiveFilesPanelViewModel);

        UpdateCurrentDirectory();

        ActiveFilesPanelViewModel.Activate();
        InactiveFilesPanelViewModel.Deactivate();
        RaiseActiveFilesPanelChangedEvent();
    }

    public void ToggleSearchPanelVisibility() => ActiveFilesPanelViewModel.SearchViewModel.ToggleSearch();

    public void ToggleQuickView()
    {
        IsQuickViewEnabled = !IsQuickViewEnabled;
        if (IsQuickViewEnabled && IsSizeTreeEnabled)
        {
            IsSizeTreeEnabled = false;
            SizeTreeChanged.Raise(this, EventArgs.Empty);
        }

        QuickViewChanged.Raise(this, EventArgs.Empty);
    }

    public void ToggleSizeTree()
    {
        IsSizeTreeEnabled = !IsSizeTreeEnabled;
        if (IsSizeTreeEnabled && IsQuickViewEnabled)
        {
            IsQuickViewEnabled = false;
            QuickViewChanged.Raise(this, EventArgs.Empty);
        }

        SizeTreeChanged.Raise(this, EventArgs.Empty);
    }

    public void TogglePanelOrientation()
    {
        ArePanelsVertical = !ArePanelsVertical;
        PanelLayoutChanged.Raise(this, EventArgs.Empty);
    }

    public void ToggleSeparateTree()
    {
        IsSeparateTreeVisible = !IsSeparateTreeVisible;
        PanelLayoutChanged.Raise(this, EventArgs.Empty);
    }

    public void ToggleTransferManager()
    {
        IsTransferManagerVisible = !IsTransferManagerVisible;
        PanelLayoutChanged.Raise(this, EventArgs.Empty);
    }

    private readonly HashSet<ViewBar> _hiddenBars = new();

    public bool IsBarVisible(ViewBar bar) => !_hiddenBars.Contains(bar);

    public void SetBarVisible(ViewBar bar, bool visible)
    {
        var changed = visible ? _hiddenBars.Remove(bar) : _hiddenBars.Add(bar);
        if (changed)
        {
            PanelLayoutChanged.Raise(this, EventArgs.Empty);
        }
    }

    public void SetZoomLevel(double zoomLevel)
    {
        if (double.IsNaN(zoomLevel) || double.IsInfinity(zoomLevel))
        {
            return;
        }

        var clamped = Math.Round(Math.Clamp(zoomLevel, MinZoomLevel, MaxZoomLevel), 2);
        if (clamped.Equals(ZoomLevel))
        {
            return;
        }

        ZoomLevel = clamped;
        PanelLayoutChanged.Raise(this, EventArgs.Empty);
    }

    public void ShowRemotePanel(FtpRemotePanelViewModel remotePanelViewModel, IFilesPanelViewModel owner)
    {
        if (remotePanelViewModel is null)
        {
            throw new ArgumentNullException(nameof(remotePanelViewModel));
        }
        if (owner is null || owner != ActiveFilesPanelViewModel && owner != InactiveFilesPanelViewModel)
        {
            throw new ArgumentException("The remote panel must replace one of the registered file panels.", nameof(owner));
        }

        RemotePanelViewModel?.Dispose();
        RemotePanelViewModel = remotePanelViewModel;
        RemotePanelOwner = owner;
        owner.Activate();
        RemotePanelChanged.Raise(this, EventArgs.Empty);
    }

    public void CloseRemotePanel()
    {
        if (RemotePanelViewModel is null)
        {
            return;
        }

        RemotePanelViewModel.Dispose();
        RemotePanelViewModel = null;
        RemotePanelOwner = null;
        RemotePanelChanged.Raise(this, EventArgs.Empty);
    }

    private void SubscribeToEvents(IFilesPanelViewModel filesPanelViewModel)
    {
        filesPanelViewModel.Activated += FilesPanelViewModelOnActivatedEvent;
        filesPanelViewModel.CurrentDirectoryChanged += FilesPanelViewModelOnCurrentDirectoryChanged;
    }

    private void FilesPanelViewModelOnActivatedEvent(object sender, EventArgs e)
    {
        var filesPanelViewModel = (IFilesPanelViewModel) sender;
        if (filesPanelViewModel == ActiveFilesPanelViewModel)
        {
            return;
        }

        SwapViewModels();
        UpdateCurrentDirectory();
        DeactivateInactiveViewModel();
        RaiseActiveFilesPanelChangedEvent();
    }

    private void FilesPanelViewModelOnCurrentDirectoryChanged(object sender, EventArgs e)
    {
        if (ReferenceEquals(sender, ActiveFilesPanelViewModel))
        {
            _directoryService.SelectedDirectory = ActiveFilesPanelViewModel.CurrentDirectory;
        }
    }

    private void SubscribeToEvents() =>
        _directoryService.SelectedDirectoryChanged += DirectoryServiceOnSelectedDirectoryChanged;

    private void UnsubscribeFromEvents() =>
        _directoryService.SelectedDirectoryChanged -= DirectoryServiceOnSelectedDirectoryChanged;


    private void DirectoryServiceOnSelectedDirectoryChanged(object sender, SelectedDirectoryChangedEventArgs e)
    {
        if (ActiveFilesPanelViewModel is null)
        {
            return;
        }

        ActiveFilesPanelViewModel.CurrentDirectory = e.NewDirectory;
    }

    private void SwapViewModels() =>
        (InactiveFilesPanelViewModel, ActiveFilesPanelViewModel) =
        (ActiveFilesPanelViewModel, InactiveFilesPanelViewModel);

    private void UpdateCurrentDirectory()
    {
        UnsubscribeFromEvents();
        _directoryService.SelectedDirectory = ActiveFilesPanelViewModel.CurrentDirectory;
        SubscribeToEvents();
    }

    private void DeactivateInactiveViewModel() => InactiveFilesPanelViewModel.Deactivate();

    private void RaiseActiveFilesPanelChangedEvent() => ActiveFilesPanelChanged.Raise(this, EventArgs.Empty);
}