using System.Threading.Tasks;
using System.Timers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.DependencyInjection;
using RikerCommander.Diagnostics;
using RikerCommander.ViewModels.Interfaces.MainWindow.Directories;
using Splat;

namespace RikerCommander.Views.Main.FavouriteDirectories;

public partial class FavouriteDirectoryView : UserControl
{
    private const int DragAndDropDelay = 200;
    private static readonly DataFormat<IFavouriteDirectoryViewModel> FavouriteDirectoryFormat =
        DataFormat.CreateInProcessFormat<IFavouriteDirectoryViewModel>("riker-commander-favourite-directory");

    private readonly Timer _timer;

    private PointerPressedEventArgs _pointerEventArgs;

    private Grid Grid => this.FindControl<Grid>("FavDirGrid");

    private IFavouriteDirectoryViewModel ViewModel => (IFavouriteDirectoryViewModel) DataContext;

    private bool _isGridPressed;

    public FavouriteDirectoryView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
        SetupDragAndDrop();

        _timer = new Timer {Interval = DragAndDropDelay};
        _timer.Elapsed += TimerOnElapsed;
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
        dragData.Add(DataTransferItem.Create(FavouriteDirectoryFormat, ViewModel));

        try
        {
            await DragDrop.DoDragDropAsync(e, dragData, DragDropEffects.Move);
        }
        catch (System.Exception exception) when (!UiExceptionGuard.IsFatal(exception))
        {
            // The platform may cancel an in-progress drag during shutdown.
            DebugFileLogger.WriteException(exception, "Completing a favourite-directory drag operation");
        }
    }

    private void GridOnPointerReleased(object sender, PointerReleasedEventArgs e)
    {
        Grid.PointerReleased -= GridOnPointerReleased;
        _isGridPressed = false;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetValue(FavouriteDirectoryFormat) is { } favouriteDirectoryViewModel
            && favouriteDirectoryViewModel != ViewModel)
        {
            favouriteDirectoryViewModel.RequestMoveCommand.Execute(ViewModel);
            e.DragEffects = DragDropEffects.Move;
        }
    }

    private async void TimerOnElapsed(object sender, ElapsedEventArgs e)
    {
        _timer.Stop();

        await UiExceptionGuard.RunAsync(DoDragInUiThreadAsync,
            "Starting a favourite-directory drag operation");
    }

    private async Task DoDragInUiThreadAsync()
    {
        var dispatcher = Locator.Current.GetRequiredService<IApplicationDispatcher>();

        await dispatcher.DispatchAsync(() => DoDragAsync(_pointerEventArgs));
    }
}