using System.Collections.Generic;
using System.Globalization;
using Avalonia;

namespace RikerCommander.Avalonia.Models;

/// <summary>Window position in screen pixels and normal (restore) size in device-independent units.</summary>
public sealed record WindowGeometry(int X, int Y, double Width, double Height, bool IsMaximized);

/// <summary>A monitor working area in pixels and its scaling factor.</summary>
public sealed record WindowWorkArea(PixelRect Bounds, double Scaling);

public static class WindowGeometrySerializer
{
    public const string XKey = "window-x";
    public const string YKey = "window-y";
    public const string WidthKey = "window-width";
    public const string HeightKey = "window-height";
    public const string MaximizedKey = "window-maximized";

    public const double MinimumSize = 200;
    public const double MaximumSize = 20000;
    public const int MaximumCoordinate = 100000;

    public static IEnumerable<string> ToLines(WindowGeometry geometry)
    {
        yield return $"{XKey}={geometry.X.ToString(CultureInfo.InvariantCulture)}";
        yield return $"{YKey}={geometry.Y.ToString(CultureInfo.InvariantCulture)}";
        yield return $"{WidthKey}={geometry.Width.ToString("R", CultureInfo.InvariantCulture)}";
        yield return $"{HeightKey}={geometry.Height.ToString("R", CultureInfo.InvariantCulture)}";
        yield return $"{MaximizedKey}={geometry.IsMaximized.ToString().ToLowerInvariant()}";
    }

    /// <summary>Returns false unless every geometry value is present and sane.</summary>
    public static bool TryParse(IReadOnlyDictionary<string, string> values, out WindowGeometry geometry)
    {
        geometry = null;
        if (values is null ||
            !values.TryGetValue(XKey, out var xText) || !values.TryGetValue(YKey, out var yText) ||
            !values.TryGetValue(WidthKey, out var widthText) || !values.TryGetValue(HeightKey, out var heightText) ||
            !int.TryParse(xText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) ||
            !int.TryParse(yText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var y) ||
            !double.TryParse(widthText, NumberStyles.Float, CultureInfo.InvariantCulture, out var width) ||
            !double.TryParse(heightText, NumberStyles.Float, CultureInfo.InvariantCulture, out var height))
        {
            return false;
        }

        if (!double.IsFinite(width) || !double.IsFinite(height) ||
            width < MinimumSize || width > MaximumSize || height < MinimumSize || height > MaximumSize ||
            x < -MaximumCoordinate || x > MaximumCoordinate || y < -MaximumCoordinate || y > MaximumCoordinate)
        {
            return false;
        }

        // A missing key (older files) means not maximized; a present but invalid value rejects the geometry.
        var maximized = false;
        if (values.TryGetValue(MaximizedKey, out var maximizedText) &&
            !bool.TryParse(maximizedText, out maximized))
        {
            return false;
        }

        geometry = new WindowGeometry(x, y, width, height, maximized);
        return true;
    }
}

public static class WindowGeometryGuard
{
    private const int MinimumVisibleWidth = 100;
    private const int MinimumVisibleHeight = 50;

    /// <summary>
    /// Keeps a saved window reachable. The first work area must be the primary monitor.
    /// Sizes are clamped to the chosen monitor; windows not visibly on any monitor are centered on the primary.
    /// </summary>
    public static WindowGeometry Fit(WindowGeometry geometry, IReadOnlyList<WindowWorkArea> workAreas)
    {
        if (workAreas is null || workAreas.Count == 0)
        {
            return geometry;
        }

        var best = workAreas[0];
        long bestOverlap = -1;
        var bestWidth = 0;
        var bestHeight = 0;
        foreach (var area in workAreas)
        {
            var window = ToPixels(geometry, area.Scaling);
            var overlap = area.Bounds.Intersect(window);
            var overlapArea = (long) overlap.Width * overlap.Height;
            if (overlapArea > bestOverlap)
            {
                best = area;
                bestOverlap = overlapArea;
                bestWidth = overlap.Width;
                bestHeight = overlap.Height;
            }
        }

        var visible = bestOverlap > 0 && bestWidth >= MinimumVisibleWidth && bestHeight >= MinimumVisibleHeight;
        if (!visible)
        {
            best = workAreas[0];
        }
        var scaling = best.Scaling > 0 ? best.Scaling : 1;
        var width = System.Math.Min(geometry.Width, best.Bounds.Width / scaling);
        var height = System.Math.Min(geometry.Height, best.Bounds.Height / scaling);
        var pixelWidth = (int) System.Math.Round(width * scaling);
        var pixelHeight = (int) System.Math.Round(height * scaling);
        int x, y;
        if (visible)
        {
            x = System.Math.Clamp(geometry.X, best.Bounds.X, System.Math.Max(best.Bounds.X, best.Bounds.Right - pixelWidth));
            y = System.Math.Clamp(geometry.Y, best.Bounds.Y, System.Math.Max(best.Bounds.Y, best.Bounds.Bottom - pixelHeight));
        }
        else
        {
            x = best.Bounds.X + (best.Bounds.Width - pixelWidth) / 2;
            y = best.Bounds.Y + (best.Bounds.Height - pixelHeight) / 2;
        }

        return geometry with {X = x, Y = y, Width = width, Height = height};
    }

    private static PixelRect ToPixels(WindowGeometry geometry, double scaling)
    {
        var scale = scaling > 0 ? scaling : 1;
        return new PixelRect(geometry.X, geometry.Y,
            (int) System.Math.Round(geometry.Width * scale), (int) System.Math.Round(geometry.Height * scale));
    }
}
