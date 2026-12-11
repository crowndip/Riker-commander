using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class PortConnectionDialog : DialogWindowBase<PortConnectionDialogResult>
{
    public PortConnectionDialog()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
