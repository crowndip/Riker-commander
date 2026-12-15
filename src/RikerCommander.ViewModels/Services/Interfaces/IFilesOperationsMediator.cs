using System;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.ViewModels.Services.Interfaces;

public interface IFilesOperationsMediator
{
    IFilesPanelViewModel ActiveFilesPanelViewModel { get; }

    IFilesPanelViewModel InactiveFilesPanelViewModel { get; }

    string OutputDirectory { get; }

    bool IsQuickViewEnabled { get; }

    bool ArePanelsVertical { get; }

    bool IsSeparateTreeVisible { get; }

    bool IsTransferManagerVisible { get; }

    bool IsSizeTreeEnabled { get; }

    event EventHandler<EventArgs> SizeTreeChanged;

    void ToggleSizeTree();

    double ZoomLevel { get; }

    FtpRemotePanelViewModel RemotePanelViewModel { get; }

    IFilesPanelViewModel RemotePanelOwner { get; }

    event EventHandler<EventArgs> ActiveFilesPanelChanged;

    event EventHandler<EventArgs> QuickViewChanged;

    event EventHandler<EventArgs> PanelLayoutChanged;

    event EventHandler<EventArgs> RemotePanelChanged;

    void Register(IFilesPanelViewModel activeFilesPanelViewModel, IFilesPanelViewModel inactiveFilesPanelViewModel);

    void ToggleSearchPanelVisibility();

    void ToggleQuickView();

    void TogglePanelOrientation();

    void ToggleSeparateTree();

    void ToggleTransferManager();

    void SetZoomLevel(double zoomLevel);

    bool IsBarVisible(ViewBar bar);

    void SetBarVisible(ViewBar bar, bool visible);

    void ShowRemotePanel(FtpRemotePanelViewModel remotePanelViewModel, IFilesPanelViewModel owner);

    void CloseRemotePanel();
}