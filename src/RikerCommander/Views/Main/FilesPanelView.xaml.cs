using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Timers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.DependencyInjection;
using RikerCommander.Diagnostics;
using RikerCommander.Extensions;
using RikerCommander.Native;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.Views.Main.Controls;
using DynamicData;
using Splat;

namespace RikerCommander.Views.Main;

public partial class FilesPanelView : UserControl
{
    private DirectorySelectorView DirectorySelectorControl => this.FindControl<DirectorySelectorView>("DirectorySelectorView")!;

    private DataGrid FilesDataGrid => this.FindControl<DataGrid>("FilesDataGrid")!;

    private ScrollViewer BriefScrollViewer => this.FindControl<ScrollViewer>("BriefScrollViewer")!;

    private ItemsControl BriefItemsControl => this.FindControl<ItemsControl>("BriefItemsControl")!;

    private const string PasteFromClipboardMenuItemName = "PasteFromClipboard";
    private const string ShellContextMenuItemName = "ShellContextMenu";
    private const string ShellContextMenuSeparatorName = "ShellContextMenuSeparator";
    private const int DragAndDropDelay = 300;
    private const int RenameDelay = 600;
    private const string InactivePaneClass = "inactivePane";

    private readonly Timer _timer;

    private global::Avalonia.Threading.DispatcherTimer _renameTimer;
    private bool _isCellPressed;
    private bool _isUpdatingSelection;
    private IFileSystemNodeViewModel _rangeAnchor;
    private HashSet<string> _rangeBasePaths;
    private PointerPressedEventArgs _pointerEventArgs;
    private bool _shellContextMenuExtendedVerbs;
    private IDataContextProvider _dataContextProvider;
    private IFilesPanelViewModel _subscribedViewModel;
    private global::System.ComponentModel.INotifyPropertyChanged _subscribedPropertyViewModel;
    private IFilesPanelViewModel ViewModel => (IFilesPanelViewModel) DataContext;

    public FilesPanelView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
        SubscribeToEvents();
        // Tunnel routing is required because DataGrid handles Enter before bubbling handlers run.
        FilesDataGrid.AddHandler(KeyDownEvent, OnDataGridPreviewKeyDown, RoutingStrategies.Tunnel);
        BriefScrollViewer.AddHandler(KeyDownEvent, OnDataGridPreviewKeyDown, RoutingStrategies.Tunnel);
        FilesDataGrid.AddHandler(KeyUpEvent, (_, args) =>
        {
            if (args.Key is Key.LeftShift or Key.RightShift) _rangeAnchor = null;
        }, RoutingStrategies.Tunnel);
        BriefScrollViewer.AddHandler(KeyUpEvent, (_, args) =>
        {
            if (args.Key is Key.LeftShift or Key.RightShift) _rangeAnchor = null;
        }, RoutingStrategies.Tunnel);
        FilesDataGrid.AddHandler(DragDrop.DropEvent, OnDrop);
        BriefScrollViewer.AddHandler(DragDrop.DropEvent, OnDrop);
        DirectorySelectorControl.DirectoryTextBox.GotFocus += OnDirectoryTextBoxGotFocus;

        _timer = new Timer {Interval = DragAndDropDelay};
        _timer.Elapsed += TimerOnElapsed;
    }
    private void SubscribeToEvents() => DataContextChanged += OnDataContextChanged;

    private void OnDataContextChanged(object sender, EventArgs e)
    {
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.Activated -= ViewModelOnActivated;
            _subscribedViewModel.Deactivated -= ViewModelOnDeactivated;
            _subscribedViewModel.SelectionAdded -= ViewModelOnSelectionAdded;
            _subscribedViewModel.SelectionRemoved -= ViewModelOnSelectionRemoved;
            _subscribedViewModel = null;
        }

        if (_subscribedPropertyViewModel is not null)
        {
            _subscribedPropertyViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
            _subscribedPropertyViewModel = null;
        }

        if (DataContext is not IFilesPanelViewModel viewModel)
        {
            return;
        }

        _subscribedViewModel = viewModel;
        viewModel.Activated += ViewModelOnActivated;
        viewModel.Deactivated += ViewModelOnDeactivated;
        if (viewModel is global::System.ComponentModel.INotifyPropertyChanged propertyViewModel)
        {
            _subscribedPropertyViewModel = propertyViewModel;
            propertyViewModel.PropertyChanged += ViewModelOnPropertyChanged;
        }
        SetListingVisibility(viewModel.IsBriefView);
        FilesDataGrid.Classes.Set(InactivePaneClass, !viewModel.IsActive);
        BriefScrollViewer.Classes.Set(InactivePaneClass, !viewModel.IsActive);
        viewModel.SelectionAdded += ViewModelOnSelectionAdded;
        viewModel.SelectionRemoved += ViewModelOnSelectionRemoved;
    }

    private void ViewModelOnPropertyChanged(object sender, global::System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IFilesPanelViewModel.IsBriefView) or null)
        {
            SetListingVisibility(ViewModel.IsBriefView);
        }
    }

    private void SetListingVisibility(bool isBriefView)
    {
        BriefScrollViewer.IsVisible = isBriefView;
        FilesDataGrid.IsVisible = !isBriefView;
    }

    private void ViewModelOnDeactivated(object sender, EventArgs e)
    {
        FilesDataGrid.Classes.Set(InactivePaneClass, true);
        BriefScrollViewer.Classes.Set(InactivePaneClass, true);
    }

    private void ViewModelOnActivated(object sender, EventArgs e)
    {
        FilesDataGrid.Classes.Set(InactivePaneClass, false);
        BriefScrollViewer.Classes.Set(InactivePaneClass, false);
        if (ViewModel.HasVirtualPanel)
        {
            this.GetVisualDescendants().OfType<IVirtualPanelView>().FirstOrDefault()?.FocusListing();
        }
        else if (!DirectorySelectorControl.DirectoryTextBox.IsFocused)
        {
            FilesDataGrid.Focus();
        }
    }

    private void ViewModelOnSelectionAdded(object sender, SelectionAddedEventArgs e)
    {
        var item = GetNode(e.NodePath);
        if (item is not null)
        {
            UpdateSelection(() => FilesDataGrid.SelectedItems.Add(item));
        }
    }

    private void ViewModelOnSelectionRemoved(object sender, SelectionRemovedEventArgs e)
    {
        var item = GetNode(e.NodePath);
        if (item is null)
        {
            return;
        }

        UpdateSelection(() =>
        {
            if (FilesDataGrid.SelectedItems.Count == 1)
            {
                FilesDataGrid.SelectedIndex = -1;
                FilesDataGrid.SelectedItems.Clear();
            }
            else
            {
                FilesDataGrid.SelectedItems.Remove(item);
            }
        });
    }

    private void UpdateSelection(Action update)
    {
        var wasUpdating = _isUpdatingSelection;
        _isUpdatingSelection = true;
        try
        {
            update();
        }
        finally
        {
            _isUpdatingSelection = wasUpdating;
        }
    }

    private IFileSystemNodeViewModel GetNode(string nodePath) => FilesDataGrid
        .ItemsSource
        .Cast<IFileSystemNodeViewModel>()
        .FirstOrDefault(m => m.FullPath == nodePath); // TODO: address duplicates on Linux

    private void OnDataGridSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_isUpdatingSelection)
        {
            var userAddedItems = args.AddedItems
                .Cast<IFileSystemNodeViewModel>()
                .Where(i => i is not IDirectoryViewModel {IsParentDirectory: true})
                .ToArray();
            var userRemovedItems = args.RemovedItems
                .Cast<IFileSystemNodeViewModel>()
                .ToArray();

            ViewModel.SelectedFileSystemNodes.AddRange(userAddedItems.Where(i => !ViewModel.SelectedFileSystemNodes.Contains(i)));
            ViewModel.SelectedFileSystemNodes.RemoveMany(userRemovedItems);
            userAddedItems.Concat(userRemovedItems).ForEach(StopEditing);
            if (userAddedItems.Length > 0)
            {
                ViewModel.FocusedNode = userAddedItems[^1];
                if (FilesDataGrid.SelectedItem is null)
                {
                    UpdateSelection(() => FilesDataGrid.SelectedItem = userAddedItems[^1]);
                }
            }
            return;
        }

        var addedItems = args
            .AddedItems
            .Cast<IFileSystemNodeViewModel>()
            .Where(i => i is not IDirectoryViewModel {IsParentDirectory: true} && !ViewModel.SelectedFileSystemNodes.Contains(i))
            .ToArray();

        ViewModel.SelectedFileSystemNodes.AddRange(addedItems);

        var removedItems = args
            .RemovedItems
            .Cast<IFileSystemNodeViewModel>()
            .ToArray();
        ViewModel.SelectedFileSystemNodes.RemoveMany(removedItems);

        addedItems
            .Concat(removedItems)
            .ForEach(StopEditing);
    }

    private void OnDataGridDoubleTapped(object sender, RoutedEventArgs args)
    {
        CancelPendingRename();
        try
        {
            if (args.Source is not IDataContextProvider dataContextProvider)
            {
                return;
            }

            if (dataContextProvider.DataContext is not IFileSystemNodeViewModel nodeViewModel)
            {
                return;
            }

            args.Handled = true;

            StopEditing(nodeViewModel);
            nodeViewModel.OpenCommand.Execute(null);
        }
        catch (Exception exception) when (!UiExceptionGuard.IsFatal(exception))
        {
            UiExceptionGuard.Handle(exception, "Opening a file-system item");
        }
    }

    private void OnDataGridPreviewKeyDown(object sender, KeyEventArgs args)
    {
        if (args.Source is TextBox || ViewModel.HasVirtualPanel) return;
        if (args.Key == Key.Multiply && args.KeyModifiers == KeyModifiers.Shift)
        {
            ViewModel.InvertSelection(true);
            args.Handled = true;
            return;
        }
        CancelPendingRename();
        if (args.Key == Key.Escape && args.KeyModifiers == KeyModifiers.None &&
            ViewModel.SelectedFileSystemNodes.Count > 0)
        {
            ViewModel.UnselectAllCommand.Execute(null);
            args.Handled = true;
            return;
        }
        if (HandleCursorKey(args)) return;
        if (args.Key != Key.Enter || args.KeyModifiers != KeyModifiers.None ||
            (ViewModel.FocusedNode ?? FilesDataGrid.SelectedItem) is not IFileSystemNodeViewModel nodeViewModel)
        {
            return;
        }

        args.Handled = true;
        try
        {
            StopEditing(nodeViewModel);
            nodeViewModel.OpenCommand.Execute(null);
        }
        catch (Exception exception) when (!UiExceptionGuard.IsFatal(exception))
        {
            UiExceptionGuard.Handle(exception, "Opening a file-system item");
        }
    }

    private bool HandleCursorKey(KeyEventArgs args)
    {
        if ((args.KeyModifiers & ~(KeyModifiers.Shift | KeyModifiers.Control)) != 0) return false;
        if (args.Key == Key.Insert && args.KeyModifiers != KeyModifiers.None) return false;
        if (args.Key is not (Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown or Key.Insert or Key.Space))
            return false;
        var nodes = ViewModel.FileSystemNodes.ToArray();
        if (nodes.Length == 0) return false;
        args.Handled = true;
        var index = Array.IndexOf(nodes, ViewModel.FocusedNode);
        if (index < 0) index = 0;
        var listingHeight = ViewModel.IsBriefView ? BriefScrollViewer.Bounds.Height : FilesDataGrid.Bounds.Height;
        var step = Math.Max(1, (int) (listingHeight / ViewModel.PanelRowHeight) - 1);
        var next = args.Key switch
        {
            Key.Up => index - 1,
            Key.Down or Key.Insert => index + 1,
            Key.Home => 0,
            Key.End => nodes.Length - 1,
            Key.PageUp => index - step,
            Key.PageDown => index + step,
            _ => index
        };
        next = Math.Clamp(next, 0, nodes.Length - 1);
        if (args.Key is Key.Insert or Key.Space)
        {
            _rangeAnchor = null;
            var paths = ViewModel.SelectedFileSystemNodes.Select(node => node.FullPath).ToHashSet(StringComparer.Ordinal);
            if (nodes[index] is not IDirectoryViewModel {IsParentDirectory: true} && !paths.Add(nodes[index].FullPath))
                paths.Remove(nodes[index].FullPath);
            ViewModel.SetSelectedPaths(paths);
            if (nodes[index] is IDirectoryViewModel {IsParentDirectory: false} directory
                && paths.Contains(directory.FullPath))
                _ = CalculateDirectorySizeAsync(directory);
        }
        else if ((args.KeyModifiers & KeyModifiers.Shift) != 0)
        {
            if (_rangeAnchor is null || !nodes.Contains(_rangeAnchor))
            {
                _rangeAnchor = nodes[index];
                _rangeBasePaths = ViewModel.SelectedFileSystemNodes.Select(node => node.FullPath).ToHashSet(StringComparer.Ordinal);
            }
            var anchor = Array.IndexOf(nodes, _rangeAnchor);
            var paths = new HashSet<string>(_rangeBasePaths, StringComparer.Ordinal);
            for (var item = Math.Min(anchor, next); item <= Math.Max(anchor, next); item++)
                if (nodes[item] is not IDirectoryViewModel {IsParentDirectory: true}) paths.Add(nodes[item].FullPath);
            ViewModel.SetSelectedPaths(paths);
        }
        else
        {
            _rangeAnchor = null;
        }
        ViewModel.FocusedNode = nodes[next];
        if (ViewModel.IsBriefView)
        {
            var item = BriefItemsControl.GetVisualDescendants().OfType<Control>()
                .FirstOrDefault(control => control.DataContext is IFileSystemNodeViewModel node &&
                                           ReferenceEquals(node, nodes[next]));
            item?.BringIntoView();
        }
        else
        {
            FilesDataGrid.ScrollIntoView(nodes[next], FilesDataGrid.Columns.FirstOrDefault());
        }
        return true;
    }

    private void OnBriefItemPointerPressed(object sender, PointerPressedEventArgs args)
    {
        if (sender is not Control item || item.DataContext is not IFileSystemNodeViewModel node) return;
        CancelPendingRename();
        ActivateViewModel();
        BriefScrollViewer.Focus();
        var previousFocus = ViewModel.FocusedNode;
        ViewModel.FocusedNode = node;
        var point = args.GetCurrentPoint(this);
        var markedPaths = ViewModel.SelectedFileSystemNodes.Select(item => item.FullPath).ToHashSet(StringComparer.Ordinal);

        if (point.Properties.IsRightButtonPressed)
        {
            _shellContextMenuExtendedVerbs = args.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (!markedPaths.Contains(node.FullPath) && node is not IDirectoryViewModel {IsParentDirectory: true})
                ViewModel.SetSelectedPaths(markedPaths.Append(node.FullPath));
            return;
        }
        if (point.Properties.IsMiddleButtonPressed && node is IDirectoryViewModel directory)
        {
            args.Handled = true;
            directory.OpenInNewTabCommand.Execute(null);
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;

        var wasMarked = markedPaths.Contains(node.FullPath);
        if (args.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            var nodes = ViewModel.FileSystemNodes.ToArray();
            var anchor = _rangeAnchor is not null && nodes.Contains(_rangeAnchor) ? _rangeAnchor : previousFocus ?? node;
            var anchorIndex = Array.IndexOf(nodes, anchor);
            var targetIndex = Array.IndexOf(nodes, node);
            var paths = new HashSet<string>(_rangeBasePaths ?? markedPaths, StringComparer.Ordinal);
            for (var index = Math.Min(anchorIndex, targetIndex); index <= Math.Max(anchorIndex, targetIndex); index++)
                if (nodes[index] is not IDirectoryViewModel {IsParentDirectory: true}) paths.Add(nodes[index].FullPath);
            _rangeAnchor = anchor;
            _rangeBasePaths ??= new HashSet<string>(markedPaths, StringComparer.Ordinal);
            ViewModel.SetSelectedPaths(paths);
        }
        else if (args.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (!markedPaths.Add(node.FullPath)) markedPaths.Remove(node.FullPath);
            ViewModel.SetSelectedPaths(markedPaths);
            _rangeAnchor = node;
            _rangeBasePaths = new HashSet<string>(markedPaths, StringComparer.Ordinal);
        }
        else
        {
            if (!markedPaths.Contains(node.FullPath)) ViewModel.SetSelectedPaths(new[] {node.FullPath});
            _rangeAnchor = node;
            _rangeBasePaths = new HashSet<string>(StringComparer.Ordinal);
            if (wasMarked && args.ClickCount == 1 && args.Source is TextBlock {Name: "BriefNameTextBlock"} textBlock)
                ScheduleRename(node, textBlock);
        }
        PrepareDrag(item, node, args);
        args.Handled = true;
    }

    private void OnBriefItemDoubleTapped(object sender, RoutedEventArgs args)
    {
        if (sender is not Control {DataContext: IFileSystemNodeViewModel node}) return;
        CancelPendingRename();
        args.Handled = true;
        try
        {
            node.OpenCommand.Execute(null);
        }
        catch (Exception exception) when (!UiExceptionGuard.IsFatal(exception))
        {
            UiExceptionGuard.Handle(exception, "Opening a file-system item");
        }
    }

    private static async Task CalculateDirectorySizeAsync(IDirectoryViewModel directory)
    {
        try
        {
            var path = directory.FullPath;
            var result = await Task.Run(() =>
                RikerCommander.ViewModels.Implementations.Menu.FileSystemAnalysis.CalculateSize(path));
            directory.SetCalculatedSize(result.Bytes);
        }
        catch (Exception exception) when (!UiExceptionGuard.IsFatal(exception))
        {
            UiExceptionGuard.Handle(exception, "Calculating folder size");
        }
    }

    private void OnDataGridKeyDown(object sender, KeyEventArgs args)
    {
        if (args.Key == Key.Back && args.KeyModifiers == KeyModifiers.None)
        {
            args.Handled = true;
            ViewModel.GoToParentDirectoryCommand.Execute(null);
            return;
        }

        if (args.Key != Key.Delete)
        {
            return;
        }

        args.Handled = true;
        if ((args.KeyModifiers & KeyModifiers.Shift) != 0)
        {
            ViewModel.OperationsViewModel.RemoveCommand.Execute(null);
        }
        else
        {
            ViewModel.OperationsViewModel.MoveToTrashCommand.Execute(null);
        }
    }

    private void OnDataGridCellPointerPressed(object sender, DataGridCellPointerPressedEventArgs args)
    {
        CancelPendingRename();
        _rangeAnchor = null;
        ActivateViewModel();
        var node = args.Cell.DataContext as IFileSystemNodeViewModel;
        ViewModel.FocusedNode = node;
        if (args.PointerPressedEventArgs.GetCurrentPoint(this).Properties.IsRightButtonPressed)
        {
            _shellContextMenuExtendedVerbs = args.PointerPressedEventArgs.KeyModifiers.HasFlag(KeyModifiers.Shift);
        }

        if (args.PointerPressedEventArgs.GetCurrentPoint(this).Properties.IsRightButtonPressed
            && node is not null and not IDirectoryViewModel {IsParentDirectory: true}
            && !ViewModel.SelectedFileSystemNodes.Contains(node))
        {
            ViewModel.SetSelectedPaths(ViewModel.SelectedFileSystemNodes.Select(n => n.FullPath).Append(node.FullPath));
        }

        ProcessPointerClickInCell(args.PointerPressedEventArgs, args.Cell);
        PrepareDrag(args.Cell, node, args.PointerPressedEventArgs);
    }

    private void OnDirectoryTextBoxGotFocus(object sender, FocusChangedEventArgs args) => ActivateViewModel();

    private void ActivateViewModel() => ViewModel.ActivateCommand.Execute(null);

    private void ProcessPointerClickInCell(PointerEventArgs args, IDataContextProvider cell)
    {
        var point = args.GetCurrentPoint(this);
        if (point.Properties.IsMiddleButtonPressed
            && cell.DataContext is IDirectoryViewModel directoryViewModel)
        {
            args.Handled = true;

            directoryViewModel.OpenInNewTabCommand.Execute(null);
        }
        else if (point.Properties.IsLeftButtonPressed
                 && args is PointerPressedEventArgs {ClickCount: 1, KeyModifiers: KeyModifiers.None}
                 && args.Source is TextBlock {Name: "NameTextBlock"} textBlock)
        {
            if (textBlock.DataContext is not IFileSystemNodeViewModel viewModel)
            {
                return;
            }

            if (ViewModel.SelectedFileSystemNodes.Contains(viewModel))
            {
                args.Handled = true;
                ScheduleRename(viewModel, textBlock);
            }
        }
    }

    // Rename starts after a delay so a double-click or Enter on a selected item still opens it.
    private void ScheduleRename(IFileSystemNodeViewModel viewModel, TextBlock textBlock)
    {
        CancelPendingRename();
        var renameTimer = new global::Avalonia.Threading.DispatcherTimer {Interval = TimeSpan.FromMilliseconds(RenameDelay)};
        _renameTimer = renameTimer;
        renameTimer.Tick += (_, _) =>
        {
            CancelPendingRename();
            if (!ViewModel.SelectedFileSystemNodes.Contains(viewModel)) return;
            viewModel.IsEditing = true;
            if (textBlock.Parent is Grid parent)
            {
                parent.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.Focus();
            }
        };
        renameTimer.Start();
    }

    private void CancelPendingRename()
    {
        _renameTimer?.Stop();
        _renameTimer = null;
    }

    private void OnFullNameTextBoxLostFocus(object sender, RoutedEventArgs args)
    {
        var textBox = (TextBox) sender;
        if (textBox.DataContext is IFileSystemNodeViewModel viewModel)
        {
            viewModel.IsEditing = false;
        }
    }

    private static void StopEditing(IFileSystemNodeViewModel viewModel) => viewModel.IsEditing = false;

    private void PrepareDrag(Control item, IFileSystemNodeViewModel node, PointerPressedEventArgs args)
    {
        _timer.Stop();

        if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed || node is null or {IsEditing: true} ||
            node is IDirectoryViewModel {IsParentDirectory: true})
        {
            return;
        }

        _isCellPressed = true;
        item.PointerReleased += CellOnPointerReleased;

        _pointerEventArgs = args;
        _dataContextProvider = item;
        _timer.Start();
    }

    private void CellOnPointerReleased(object sender, PointerReleasedEventArgs e)
    {
        if (sender is Control item) item.PointerReleased -= CellOnPointerReleased;
        _isCellPressed = false;
    }

    private async Task DoDragAsync(IDataContextProvider sender, PointerPressedEventArgs e)
    {
        if (!_isCellPressed || sender.DataContext is not IFileSystemNodeViewModel viewModel)
        {
            return;
        }

        var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storageProvider is null)
        {
            return;
        }

        var paths = ViewModel
            .SelectedFileSystemNodes
            .Select(node => node.FullPath)
            .Append(viewModel.FullPath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var storageItems = new List<IStorageItem>();
        foreach (var path in paths)
        {
            var uri = new Uri(path, UriKind.Absolute);
            IStorageItem item = await storageProvider.TryGetFileFromPathAsync(uri);
            item ??= await storageProvider.TryGetFolderFromPathAsync(uri);
            if (item is not null)
            {
                storageItems.Add(item);
            }
        }

        if (storageItems.Count == 0)
        {
            return;
        }

        var dragData = new DataTransfer();
        foreach (var item in storageItems)
        {
            dragData.Add(DataTransferItem.Create(DataFormat.File, item));
        }

        try
        {
            await DragDrop.DoDragDropAsync(e, dragData,
                DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
        }
        catch (Exception exception) when (!UiExceptionGuard.IsFatal(exception))
        {
            // The platform may cancel an in-progress drag during shutdown.
            DebugFileLogger.WriteException(exception, "Completing a file drag operation");
        }
    }

    private async void OnDrop(object sender, DragEventArgs e)
        => await UiExceptionGuard.RunAsync(() => OnDropAsync(e), "Processing dropped files");

    private async Task OnDropAsync(DragEventArgs e)
    {
        var fileNames = e.DataTransfer.TryGetFiles()?
            .Select(item => item.Path.LocalPath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .ToArray();
        if (fileNames is null || fileNames.Length == 0)
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }

        if (e.Source is not IDataContextProvider dataContextProvider)
        {
            return;
        }

        var fullPath = ViewModel.CurrentDirectory;
        if (dataContextProvider.DataContext is IFileSystemNodeViewModel viewModel)
        {
            if (ViewModel.SelectedFileSystemNodes.Contains(viewModel))
            {
                return;
            }

            fullPath = viewModel.FullPath;
        }

        var mediator = ViewModel.DragAndDropOperationsMediator;
        if ((e.KeyModifiers & KeyModifiers.Shift) > 0)
        {
            await mediator.MoveFilesAsync(fileNames, fullPath);
            e.DragEffects = DragDropEffects.Move;
        }
        else
        {
            await mediator.CopyFilesAsync(fileNames, fullPath);
            e.DragEffects = DragDropEffects.Copy;
        }

        e.Handled = true;
    }

    private async void TimerOnElapsed(object sender, ElapsedEventArgs e)
    {
        _timer.Stop();

        await UiExceptionGuard.RunAsync(DoDragInUiThreadAsync, "Starting a file drag operation");
    }

    private async Task DoDragInUiThreadAsync()
    {
        var dispatcher = Locator.Current.GetRequiredService<IApplicationDispatcher>();

        await dispatcher.DispatchAsync(() => DoDragAsync(_dataContextProvider, _pointerEventArgs));
    }

    private async void DataGridOnContextMenuOpening(object sender, RoutedEventArgs e)
        => await UiExceptionGuard.RunAsync(
            () => UpdateContextMenuAsync((ContextMenu)sender),
            "Opening the file-panel context menu");

    private async Task UpdateContextMenuAsync(ContextMenu menu)
    {
        var item = menu
            .Items
            .OfType<MenuItem>()
            .SingleOrDefault(i => i.Name == PasteFromClipboardMenuItemName);
        if (item is not null)
        {
            item.IsVisible = await ViewModel.ClipboardOperationsViewModel.CanPasteAsync();
        }

        foreach (var shellItem in menu.Items.OfType<Control>()
                     .Where(i => i.Name is ShellContextMenuItemName or ShellContextMenuSeparatorName))
        {
            shellItem.IsVisible = OperatingSystem.IsWindows();
        }
    }

    private void OnShowShellContextMenuClick(object sender, RoutedEventArgs e)
    {
        if (!OperatingSystem.IsWindows() || sender is not MenuItem menuItem)
        {
            return;
        }

        var paths = GetShellContextMenuPaths(menuItem.DataContext as IFileSystemNodeViewModel);
        var handle = TopLevel.GetTopLevel(this)?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        var contextMenu = menuItem.FindLogicalAncestorOfType<ContextMenu>();
        var position = contextMenu?.PointToScreen(new Point(0, 0)) ?? menuItem.PointToScreen(new Point(0, 0));
        var extendedVerbs = _shellContextMenuExtendedVerbs;
        if (paths.Count == 0 || handle == IntPtr.Zero)
        {
            return;
        }

        // Let the Avalonia menu close before the native menu starts its own modal loop.
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    WindowsShellContextMenu.Show(handle, paths, position.X, position.Y, extendedVerbs);
                }
            }
            catch (Exception exception) when (UiExceptionGuard.Handle(exception, "Showing the Windows context menu"))
            {
            }
        });
    }

    private IReadOnlyList<string> GetShellContextMenuPaths(IFileSystemNodeViewModel node)
    {
        if (node is IDirectoryViewModel {IsParentDirectory: true})
        {
            return string.IsNullOrEmpty(ViewModel.CurrentDirectory) ? [] : [ViewModel.CurrentDirectory];
        }

        if (node is not null && ViewModel.SelectedFileSystemNodes.Contains(node))
        {
            return ViewModel.SelectedFileSystemNodes
                .Where(n => n is not IDirectoryViewModel {IsParentDirectory: true})
                .Select(n => n.FullPath)
                .ToArray();
        }

        return node is null ? [] : [node.FullPath];
    }
}