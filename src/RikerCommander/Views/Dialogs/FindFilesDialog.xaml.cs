using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class FindFilesDialog : DialogWindowBase<FindFilesDialogResult>
{
    private const double PreferredWidth = 1100;
    private const double PreferredHeight = 680;
    private const double ScreenMargin = 24;

    public FindFilesDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }

    // The base class locks the dialog to its design size; this dialog instead fits the working area and
    // stays resizable; the results grid absorbs the remaining space.
    protected override void OnOpened()
    {
        var screen = Screens?.ScreenFromWindow(this);
        var scaling = screen?.Scaling > 0 ? screen.Scaling : 1;
        var availableWidth = screen is null ? PreferredWidth : screen.WorkingArea.Width / scaling - ScreenMargin;
        var availableHeight = screen is null ? PreferredHeight : screen.WorkingArea.Height / scaling - ScreenMargin;

        MinWidth = Math.Min(640, availableWidth);
        MinHeight = Math.Min(420, availableHeight);
        MaxWidth = double.PositiveInfinity;
        MaxHeight = double.PositiveInfinity;
        Width = Math.Max(MinWidth, Math.Min(PreferredWidth, availableWidth));
        Height = Math.Max(MinHeight, Math.Min(PreferredHeight, availableHeight));

        if (screen is not null)
        {
            var area = screen.WorkingArea;
            var x = area.X + (int) ((area.Width - Width * scaling) / 2);
            var y = area.Y + (int) ((area.Height - Height * scaling) / 2);
            Position = new PixelPoint(x, y);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        (DataContext as FindFilesDialogViewModel)?.CancelSearch();
        base.OnClosed(e);
    }
}
