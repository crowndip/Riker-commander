using System;
using Avalonia.Markup.Xaml;

namespace RikerCommander.Views.Dialogs;

public sealed partial class FileViewerDialog : DialogWindowBase, IDisposable
{
    protected override bool IsSizeLocked => false;

    public FileViewerDialog()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }
    public void Dispose() => (DataContext as IDisposable)?.Dispose();
}
