using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;

namespace RikerCommander.Views.Dialogs;

public sealed partial class DirectoryCommentsDialog : DialogWindowBase<DirectoryCommentsDialogResult>
{
    public DirectoryCommentsDialog() => AvaloniaXamlLoader.Load(this);
}
