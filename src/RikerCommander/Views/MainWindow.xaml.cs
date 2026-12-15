using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using RikerCommander.Avalonia.Interfaces;
using Splat;
using RikerCommander.Diagnostics;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.Views;

public partial class MainWindow : Window
{
    private Grid PanelsGrid => this.FindControl<Grid>("PanelsGrid")!;
    private Grid FirstPanelHost => this.FindControl<Grid>("FirstPanelHost")!;
    private GridSplitter PanelsSplitter => this.FindControl<GridSplitter>("PanelsSplitter")!;
    private Grid SecondPanelHost => this.FindControl<Grid>("SecondPanelHost")!;
    private Grid OverlayGrid => this.FindControl<Grid>("OverlayGrid")!;
    private StackPanel ButtonBarPanel => this.FindControl<StackPanel>("ButtonBarPanel")!;
    private Border UiErrorBanner => this.FindControl<Border>("UiErrorBanner")!;
    private TextBlock UiErrorText => this.FindControl<TextBlock>("UiErrorText")!;

    private readonly List<KeyBinding> _configuredKeyBindings = new();
    private readonly List<KeyBinding> _archiveSuspendedKeyBindings = new();
    private IFilesPanelViewModel _shortcutPanel;

    public Task InitializationTask { get; private set; } = Task.CompletedTask;

    public MainWindow() : this(null)
    {
    }

    public MainWindow(object dataContext)
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
        DataContext = dataContext;
        Opened += OnOpened;
        Closed += OnClosed;
        AddHandler(PointerWheelChangedEvent, OnPointerWheelChanged, global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
        UiExceptionGuard.RecoverableException += OnRecoverableUiException;
    }

    private void OnPointerWheelChanged(object sender, PointerWheelEventArgs eventArgs)
    {
        if (!eventArgs.KeyModifiers.HasFlag(KeyModifiers.Control) || eventArgs.Delta.Y == 0 ||
            (DataContext as MainWindowViewModel)?.MenuViewModel is not MenuViewModel menuViewModel)
        {
            return;
        }

        var commandId = eventArgs.Delta.Y > 0 ? MenuCommandIds.ZoomIn : MenuCommandIds.ZoomOut;
        if (menuViewModel.MenuCommand.CanExecute(commandId))
        {
            menuViewModel.MenuCommand.Execute(commandId);
        }
        eventArgs.Handled = true;
    }

    public void ShowOverlay() => OverlayGrid.ZIndex = 1000;

    public void HideOverlay() => OverlayGrid.ZIndex = -1;

    private async void OnOpened(object sender, EventArgs eventArgs)
    {
        InitializationTask = UiExceptionGuard.RunAsync(async () =>
        {
            if (DataContext is not MainWindowViewModel mainWindowViewModel ||
                mainWindowViewModel.MenuViewModel is not MenuViewModel menuViewModel)
            {
                return;
            }

            mainWindowViewModel.PropertyChanged += MainWindowViewModelOnPropertyChanged;
            ApplyBarVisibility(mainWindowViewModel);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            if (!IsVisible)
            {
                return;
            }

            Locator.Current.GetService<IWindowPositionService>()?.Attach(this);
            await menuViewModel.RestoreSessionStateAsync();
            var initialDirectory = Program.StartupOptions.InitialDirectory;
            if (!string.IsNullOrWhiteSpace(initialDirectory) &&
                await Task.Run(() => Directory.Exists(initialDirectory)))
            {
                mainWindowViewModel.ActiveFilesPanelViewModel.CurrentDirectory = Path.GetFullPath(initialDirectory);
            }
            ApplyBarVisibility(mainWindowViewModel);
            ApplyPanelOrientation(mainWindowViewModel.ArePanelsVertical);
            LoadConfiguredHotkeys(menuViewModel);
            LoadButtonBar(menuViewModel);
            UpdateArchiveShortcuts();

            var activePanel = mainWindowViewModel.ActiveFilesPanelViewModel;
            var leftInitialization = mainWindowViewModel.LeftFilesPanelViewModel.InitializeAsync();
            var rightInitialization = mainWindowViewModel.RightFilesPanelViewModel.InitializeAsync();
            activePanel.Activate();
            await Task.WhenAll(leftInitialization, rightInitialization);
            if (!IsVisible)
            {
                return;
            }
            await mainWindowViewModel.DrivesListViewModel.InitializeAsync(new[]
            {
                mainWindowViewModel.LeftFilesPanelViewModel.CurrentDirectory,
                mainWindowViewModel.RightFilesPanelViewModel.CurrentDirectory
            });
            if (Program.StartupOptions.OpenSearchOnStartup)
            {
                menuViewModel.MenuCommand.Execute(MenuCommandIds.FindFiles);
            }
        }, "Opening the main window");
        await InitializationTask;
    }

    private void OnClosed(object sender, EventArgs eventArgs)
    {
        UiExceptionGuard.RecoverableException -= OnRecoverableUiException;
        if (_shortcutPanel is INotifyPropertyChanged panelNotifications)
        {
            panelNotifications.PropertyChanged -= ShortcutPanelOnPropertyChanged;
        }
        if (DataContext is MainWindowViewModel mainWindowViewModel)
        {
            mainWindowViewModel.PropertyChanged -= MainWindowViewModelOnPropertyChanged;
        }
    }

    private void OnRecoverableUiException(string message) => Dispatcher.UIThread.Post(() =>
    {
        UiErrorText.Text = message;
        UiErrorBanner.IsVisible = true;
    });

    private void OnDismissUiError(object sender, global::Avalonia.Interactivity.RoutedEventArgs eventArgs)
        => UiErrorBanner.IsVisible = false;

    private void MainWindowViewModelOnPropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(MainWindowViewModel.IsTabBarVisible) or
                nameof(MainWindowViewModel.IsSelectionStatusBarVisible) &&
            sender is MainWindowViewModel barsViewModel)
        {
            ApplyBarVisibility(barsViewModel);
        }
        if (eventArgs.PropertyName == nameof(MainWindowViewModel.ArePanelsVertical) &&
            sender is MainWindowViewModel viewModel)
        {
            ApplyPanelOrientation(viewModel.ArePanelsVertical);
        }
        if (eventArgs.PropertyName == nameof(MainWindowViewModel.ActiveFilesPanelViewModel))
        {
            UpdateArchiveShortcuts();
        }
    }

    // Panel-level bars live inside per-panel views, so the window toggles style classes for them.
    private void ApplyBarVisibility(MainWindowViewModel viewModel)
    {
        Classes.Set("hide-tab-bar", !viewModel.IsTabBarVisible);
        Classes.Set("hide-selection-bar", !viewModel.IsSelectionStatusBarVisible);
    }

    private void ShortcutPanelOnPropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(IFilesPanelViewModel.HasVirtualPanel))
        {
            UpdateArchiveShortcuts();
        }
    }

    private void UpdateArchiveShortcuts()
    {
        var panel = (DataContext as MainWindowViewModel)?.ActiveFilesPanelViewModel;
        if (!ReferenceEquals(_shortcutPanel, panel))
        {
            if (_shortcutPanel is INotifyPropertyChanged previous)
            {
                previous.PropertyChanged -= ShortcutPanelOnPropertyChanged;
            }
            _shortcutPanel = panel;
            if (panel is INotifyPropertyChanged current)
            {
                current.PropertyChanged += ShortcutPanelOnPropertyChanged;
            }
        }

        foreach (var binding in _archiveSuspendedKeyBindings)
        {
            KeyBindings.Add(binding);
        }
        _archiveSuspendedKeyBindings.Clear();
        if (panel?.HasVirtualPanel != true)
        {
            return;
        }

        // Window shortcuts run before child key handlers; retain only pane/tab switching.
        foreach (var binding in KeyBindings.Where(binding => binding.Gesture?.Key != Key.Tab ||
                     _configuredKeyBindings.Contains(binding)).ToArray())
        {
            KeyBindings.Remove(binding);
            _archiveSuspendedKeyBindings.Add(binding);
        }
    }

    private void ApplyPanelOrientation(bool vertical)
    {
        PanelsGrid.ColumnDefinitions.Clear();
        PanelsGrid.RowDefinitions.Clear();

        if (vertical)
        {
            PanelsGrid.ColumnDefinitions.Add(new ColumnDefinition {Width = new GridLength(1, GridUnitType.Star)});
            PanelsGrid.RowDefinitions.Add(new RowDefinition {Height = new GridLength(1, GridUnitType.Star)});
            PanelsGrid.RowDefinitions.Add(new RowDefinition {Height = new GridLength(1, GridUnitType.Auto)});
            PanelsGrid.RowDefinitions.Add(new RowDefinition {Height = new GridLength(1, GridUnitType.Star)});
            Grid.SetColumn(FirstPanelHost, 0);
            Grid.SetColumn(PanelsSplitter, 0);
            Grid.SetColumn(SecondPanelHost, 0);
            Grid.SetRow(FirstPanelHost, 0);
            Grid.SetRow(PanelsSplitter, 1);
            Grid.SetRow(SecondPanelHost, 2);
            PanelsSplitter.Width = double.NaN;
            PanelsSplitter.Height = 2;
            PanelsSplitter.HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Stretch;
            PanelsSplitter.VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center;
        }
        else
        {
            PanelsGrid.ColumnDefinitions.Add(new ColumnDefinition {Width = new GridLength(1, GridUnitType.Star)});
            PanelsGrid.ColumnDefinitions.Add(new ColumnDefinition {Width = new GridLength(1, GridUnitType.Auto)});
            PanelsGrid.ColumnDefinitions.Add(new ColumnDefinition {Width = new GridLength(1, GridUnitType.Star)});
            PanelsGrid.RowDefinitions.Add(new RowDefinition {Height = new GridLength(1, GridUnitType.Star)});
            Grid.SetColumn(FirstPanelHost, 0);
            Grid.SetColumn(PanelsSplitter, 1);
            Grid.SetColumn(SecondPanelHost, 2);
            Grid.SetRow(FirstPanelHost, 0);
            Grid.SetRow(PanelsSplitter, 0);
            Grid.SetRow(SecondPanelHost, 0);
            PanelsSplitter.Width = 2;
            PanelsSplitter.Height = double.NaN;
            PanelsSplitter.HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center;
            PanelsSplitter.VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Stretch;
        }
    }

    private void LoadConfiguredHotkeys(MenuViewModel menuViewModel)
    {
        foreach (var binding in _configuredKeyBindings)
        {
            KeyBindings.Remove(binding);
        }
        _configuredKeyBindings.Clear();

        var path = Path.Combine(MenuViewModel.GetRikerCommanderConfigurationDirectory(), "hotkeys.txt");
        if (!File.Exists(path))
        {
            return;
        }

        foreach (var entry in ReadConfigurationEntries(path))
        {
            if (!MenuCommandIds.IsKnown(entry[1]))
            {
                continue;
            }

            try
            {
                var gesture = KeyGesture.Parse(entry[0]);
                foreach (var existing in KeyBindings.Where(binding => Equals(binding.Gesture, gesture)).ToArray())
                {
                    KeyBindings.Remove(existing);
                }

                var binding = new KeyBinding
                {
                    Gesture = gesture,
                    Command = menuViewModel.MenuCommand,
                    CommandParameter = entry[1]
                };
                KeyBindings.Add(binding);
                _configuredKeyBindings.Add(binding);
            }
            catch (Exception exception) when (!UiExceptionGuard.IsFatal(exception))
            {
                // Invalid user entries are ignored without affecting safety bindings.
                DebugFileLogger.WriteException(exception, $"Loading configured hotkey '{entry[0]}'");
            }
        }
    }

    private void LoadButtonBar(MenuViewModel menuViewModel)
    {
        ButtonBarPanel.Children.Clear();
        var path = Path.Combine(MenuViewModel.GetRikerCommanderConfigurationDirectory(), "button-bar.txt");
        if (!File.Exists(path))
        {
            return;
        }

        foreach (var entry in ReadConfigurationEntries(path))
        {
            var label = entry[0];
            var command = entry[1];
            var button = new Button
            {
                Content = label,
                Margin = new Thickness(2, 0),
                Padding = new Thickness(8, 3)
            };
            button.Click += async (_, _) => await UiExceptionGuard.RunAsync(
                () => menuViewModel.ExecuteConfiguredShellCommandAsync(command, label),
                $"Running configured button '{label}'");
            ButtonBarPanel.Children.Add(button);
        }
    }

    private static IEnumerable<string[]> ReadConfigurationEntries(string path)
    {
        try
        {
            return File.ReadLines(path)
                .Where(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
                .Select(line => line.Split('|', 2, StringSplitOptions.TrimEntries))
                .Where(parts => parts.Length == 2 && parts.All(part => !string.IsNullOrWhiteSpace(part)))
                .ToArray();
        }
        catch (Exception exception) when (!UiExceptionGuard.IsFatal(exception))
        {
            DebugFileLogger.WriteException(exception, $"Reading UI configuration '{path}'");
            return Array.Empty<string[]>();
        }
    }
}