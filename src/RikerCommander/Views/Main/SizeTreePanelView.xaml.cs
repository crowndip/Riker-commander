using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RikerCommander.ViewModels.Implementations.MainWindow.SizeTree;

namespace RikerCommander.Views.Main;

public sealed partial class SizeTreePanelView : UserControl
{
    private SizeTreeViewModel _viewModel;

    public SizeTreePanelView()
    {
        AvaloniaXamlLoader.Load(this);
        // Tunnel so the tree's keys win over the file panels' handlers.
        SizeTree.AddHandler(KeyDownEvent, OnTreeKeyDown, RoutingStrategies.Tunnel);
    }

    private TreeView SizeTree => this.FindControl<TreeView>("SizeTree");

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.NodeRevealRequested -= OnNodeRevealRequested;
        }

        _viewModel = DataContext as SizeTreeViewModel;
        if (_viewModel is not null)
        {
            _viewModel.NodeRevealRequested += OnNodeRevealRequested;
        }

        base.OnDataContextChanged(e);
    }

    private void OnNodeRevealRequested(object sender, SizeTreeNodeViewModel node) =>
        // Containers for newly expanded nodes exist only after the next layout pass.
        Dispatcher.UIThread.Post(() =>
        {
            if (SizeTree.TreeContainerFromItem(node) is TreeViewItem item)
            {
                item.BringIntoView();
                item.Focus();
            }
        }, DispatcherPriority.Loaded);

    private void OnTreeKeyDown(object sender, KeyEventArgs e)
    {
        if (_viewModel is null || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.L:
                _viewModel.FollowLargest();
                break;
            case Key.Back:
                _viewModel.SelectParentCommand.Execute(null);
                break;
            case Key.Enter:
                ShowSelectedInPaneAndFocus();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnTreeDoubleTapped(object sender, TappedEventArgs e)
    {
        if (e.Source is Visual source && source.FindAncestorOfType<TreeViewItem>(true) is not null)
        {
            ShowSelectedInPaneAndFocus();
            e.Handled = true;
        }
    }

    private void OnShowInPaneClick(object sender, RoutedEventArgs e) => ShowSelectedInPaneAndFocus();

    private void OnRootPathKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel is not null)
        {
            _viewModel.ScanCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void ShowSelectedInPaneAndFocus()
    {
        if (_viewModel?.SelectedNode is not { } node)
        {
            return;
        }

        _viewModel.ShowInActivePane(node);
        var activePanel = (TopLevel.GetTopLevel(this) as Window)?.GetVisualDescendants()
            .OfType<FilesPanelView>()
            .FirstOrDefault(panel => panel.IsEffectivelyVisible &&
                                     panel.DataContext is ViewModels.Interfaces.MainWindow.FilePanels.IFilesPanelViewModel { IsActive: true });
        activePanel?.FindControl<DataGrid>("FilesDataGrid")?.Focus();
    }
}
