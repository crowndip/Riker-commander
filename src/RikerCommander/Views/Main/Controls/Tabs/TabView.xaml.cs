using System.Threading.Tasks;
using System.Timers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.DependencyInjection;
using RikerCommander.Diagnostics;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using Splat;

namespace RikerCommander.Views.Main.Controls.Tabs;

public partial class TabView : UserControl
{
    private const int DragAndDropDelay = 200;
    private static readonly DataFormat<ITabViewModel> TabFormat =
        DataFormat.CreateInProcessFormat<ITabViewModel>("riker-commander-tab");

    private readonly Timer _timer;

    private PointerPressedEventArgs _pointerEventArgs;

    private Grid Grid => this.FindControl<Grid>("TabGrid");

    private ITabViewModel ViewModel => (ITabViewModel) DataContext;

    private bool _isGridPressed;

    public TabView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);

        SetupDragAndDrop();

        _timer = new Timer {Interval = DragAndDropDelay};
        _timer.Elapsed += TimerOnElapsed;
    }
    private void ButtonOnPointerReleased(object sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Middle)
        {
            return;
        }

        e.Handled = true;
        ViewModel.CloseTabCommand.Execute(null);
    }

    private void SetupDragAndDrop()
    {
        Grid.PointerPressed += PrepareDrag;

        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private void PrepareDrag(object sender, PointerPressedEventArgs e)
    {
        _timer.Stop();

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _isGridPressed = true;
        Grid.PointerReleased += GridOnPointerReleased;

        _pointerEventArgs = e;
        _timer.Start();
    }

    private async Task DoDragAsync(PointerPressedEventArgs e)
    {
        if (!_isGridPressed)
        {
            return;
        }

        var dragData = new DataTransfer();
        dragData.Add(DataTransferItem.Create(TabFormat, ViewModel));

        try
        {
            await DragDrop.DoDragDropAsync(e, dragData, DragDropEffects.Move);
            ViewModel.ActivateCommand.Execute(null);
        }
        catch (System.Exception exception) when (!UiExceptionGuard.IsFatal(exception))
        {
            // The platform may cancel an in-progress drag during shutdown.
            DebugFileLogger.WriteException(exception, "Completing a tab drag operation");
        }
    }

    private void GridOnPointerReleased(object sender, PointerReleasedEventArgs e)
    {
        Grid.PointerReleased -= GridOnPointerReleased;
        _isGridPressed = false;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetValue(TabFormat) is { } tabViewModel
            && tabViewModel != ViewModel)
        {
            tabViewModel.RequestMoveCommand.Execute(ViewModel);
            e.DragEffects = DragDropEffects.Move;
        }
    }

    private async void TimerOnElapsed(object sender, ElapsedEventArgs e)
    {
        _timer.Stop();

        await UiExceptionGuard.RunAsync(DoDragInUiThreadAsync, "Starting a tab drag operation");
    }

    private async Task DoDragInUiThreadAsync()
    {
        var dispatcher = Locator.Current.GetRequiredService<IApplicationDispatcher>();

        await dispatcher.DispatchAsync(() => DoDragAsync(_pointerEventArgs));
    }
}