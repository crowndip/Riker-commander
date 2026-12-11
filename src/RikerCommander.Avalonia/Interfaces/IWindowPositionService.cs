using Avalonia.Controls;
using RikerCommander.Avalonia.Models;

namespace RikerCommander.Avalonia.Interfaces;

public interface IWindowPositionService
{
    /// <summary>Starts tracking the normal bounds of the window so maximized windows keep a restore size.</summary>
    void Attach(Window window);

    /// <summary>Returns the current geometry, or null when no window is available.</summary>
    WindowGeometry Capture();

    /// <summary>Applies geometry, adjusting it for missing or smaller monitors.</summary>
    void Restore(WindowGeometry geometry);
}
