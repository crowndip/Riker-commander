using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Menu;

namespace RikerCommander.Views.Main;

public partial class OperationsView : UserControl
{
    private Window _window;
    private MainWindowViewModel _mainWindowViewModel;

    private Button ViewFileButton => this.FindControl<Button>("ViewFileButton")!;

    public OperationsView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }

    // Track the provider-aware command without ancestor DataContext bindings during startup.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        if (_window is not null)
        {
            _window.DataContextChanged += WindowOnDataContextChanged;
        }
        TrackMainWindowViewModel();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window is not null)
        {
            _window.DataContextChanged -= WindowOnDataContextChanged;
            _window = null;
        }
        SetMainWindowViewModel(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void WindowOnDataContextChanged(object sender, EventArgs e) => TrackMainWindowViewModel();

    private void TrackMainWindowViewModel() => SetMainWindowViewModel(_window?.DataContext as MainWindowViewModel);

    private void SetMainWindowViewModel(MainWindowViewModel viewModel)
    {
        if (!ReferenceEquals(_mainWindowViewModel, viewModel))
        {
            if (_mainWindowViewModel is not null)
            {
                _mainWindowViewModel.PropertyChanged -= MainWindowViewModelOnPropertyChanged;
            }
            _mainWindowViewModel = viewModel;
            if (viewModel is not null)
            {
                viewModel.PropertyChanged += MainWindowViewModelOnPropertyChanged;
            }
        }
        UpdateViewFileCommand();
    }

    private void MainWindowViewModelOnPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.ActiveFilesPanelViewModel))
        {
            UpdateViewFileCommand();
        }
    }

    private void UpdateViewFileCommand()
    {
        ViewFileButton.Command = _mainWindowViewModel?.MenuViewModel?.MenuCommand;
        ViewFileButton.CommandParameter = MenuCommandIds.View;
    }
}