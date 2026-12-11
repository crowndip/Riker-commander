using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Avalonia.Models;

namespace RikerCommander.Avalonia.Implementations;

public class WindowPositionService : IWindowPositionService
{
    private Window _window;
    private PixelPoint _normalPosition;
    private Size _normalSize;
    private bool _hasNormalBounds;
    private bool _isMaximized;
    private bool _isRestoring;

    public void Attach(Window window)
    {
        if (window is null || ReferenceEquals(_window, window))
        {
            return;
        }

        _window = window;
        window.PositionChanged += (_, _) => TrackNormalBounds();
        window.Resized += (_, _) => TrackNormalBounds();
        window.PropertyChanged += (_, args) =>
        {
            if (args.Property == Window.WindowStateProperty)
            {
                TrackNormalBounds();
            }
        };
        TrackNormalBounds();
    }

    public WindowGeometry Capture()
    {
        if (_window is null || !_hasNormalBounds)
        {
            return null;
        }

        return new WindowGeometry(_normalPosition.X, _normalPosition.Y, _normalSize.Width, _normalSize.Height,
            _isMaximized);
    }

    public void Restore(WindowGeometry geometry)
    {
        if (_window is null || geometry is null)
        {
            return;
        }

        var screens = _window.Screens?.All;
        var workAreas = screens?
            .OrderByDescending(screen => screen.IsPrimary)
            .Select(screen => new WindowWorkArea(screen.WorkingArea, screen.Scaling))
            .ToArray();
        var fitted = WindowGeometryGuard.Fit(geometry, workAreas);

        _isRestoring = true;
        try
        {
            _window.WindowState = WindowState.Normal;
            _window.Width = fitted.Width;
            _window.Height = fitted.Height;
            _window.Position = new PixelPoint(fitted.X, fitted.Y);
            if (fitted.IsMaximized)
            {
                _window.WindowState = WindowState.Maximized;
            }
        }
        finally
        {
            _isRestoring = false;
        }

        _normalPosition = new PixelPoint(fitted.X, fitted.Y);
        _normalSize = new Size(fitted.Width, fitted.Height);
        _hasNormalBounds = true;
        _isMaximized = fitted.IsMaximized;
    }

    private void TrackNormalBounds()
    {
        if (_window is null || _isRestoring)
        {
            return;
        }

        switch (_window.WindowState)
        {
            case WindowState.Normal:
            case WindowState.Maximized:
                _isMaximized = _window.WindowState == WindowState.Maximized;
                break;
            default:
                return;
        }

        if (_window.WindowState == WindowState.Normal)
        {
            var size = _window.ClientSize;
            if (size.Width >= WindowGeometrySerializer.MinimumSize && size.Height >= WindowGeometrySerializer.MinimumSize)
            {
                _normalPosition = _window.Position;
                _normalSize = size;
                _hasNormalBounds = true;
            }
        }
    }
}
