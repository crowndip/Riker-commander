namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

/// <summary>
/// Total Commander-style presentation modes supported by a file panel.
/// The mode controls visible detail columns and row density without changing
/// the current directory, selection or sort order.
/// </summary>
public enum PanelViewMode
{
    Brief,
    Full,
    Comments,
    Thumbnails,
    Custom
}