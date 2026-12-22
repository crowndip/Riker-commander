using System;
using System.Threading.Tasks;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.ViewModels.Services.Interfaces;

/// <summary>
/// Creates a <see cref="IVirtualPanelViewModel"/> for file types that can be browsed inside a pane.
/// Register one implementation per supported file type.
/// </summary>
public interface IVirtualPanelProvider
{
    bool CanBrowse(string fullPath);

    IVirtualPanelViewModel Create(string fullPath, VirtualPanelContext context);
}

public sealed record VirtualPanelContext(
    Action Close,
    Func<string> GetOutputDirectory,
    Func<string, string, Task<string>> PromptDestination,
    Func<string, Task> ShowViewer,
    Func<string, Task<string>> PromptPassword = null);
