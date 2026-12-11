using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public partial class OpenWithDialog : DialogWindowBase<OpenWithDialogResult>
{
    public OpenWithDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
    private void DefaultAppsListBoxOnGotFocus(object sender, FocusChangedEventArgs e)
    {
        var otherAppsListBox = this.FindControl<ListBox>("OtherAppsListBox");

        otherAppsListBox.Selection.Clear();
    }

    private void OtherAppsListBoxOnGotFocus(object sender, FocusChangedEventArgs e)
    {
        var defaultAppsListBox = this.FindControl<ListBox>("DefaultAppsListBox");

        defaultAppsListBox.Selection.Clear();
    }
}