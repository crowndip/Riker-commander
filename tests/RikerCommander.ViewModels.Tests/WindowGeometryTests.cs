using System.Collections.Generic;
using Avalonia;
using RikerCommander.Avalonia.Models;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class WindowGeometryTests
{
    private static readonly WindowWorkArea Primary = new(new PixelRect(0, 0, 1920, 1080), 1);
    private static readonly WindowWorkArea Secondary = new(new PixelRect(1920, 0, 1280, 1024), 1);

    [Fact]
    public void SerializerRoundTripsGeometry()
    {
        var geometry = new WindowGeometry(-20, 30, 1100.5, 700.25, true);
        var values = ToValues(WindowGeometrySerializer.ToLines(geometry));

        Assert.True(WindowGeometrySerializer.TryParse(values, out var parsed));
        Assert.Equal(geometry, parsed);
    }

    [Theory]
    [InlineData("window-width", "abc")]
    [InlineData("window-width", "NaN")]
    [InlineData("window-width", "10")]
    [InlineData("window-height", "999999")]
    [InlineData("window-x", "1.5")]
    [InlineData("window-y", "99999999999")]
    [InlineData("window-x", "")]
    public void ParserRejectsInvalidValues(string key, string value)
    {
        var values = ToValues(WindowGeometrySerializer.ToLines(new WindowGeometry(10, 10, 800, 600, false)));
        values[key] = value;

        Assert.False(WindowGeometrySerializer.TryParse(values, out var parsed));
        Assert.Null(parsed);
    }

    [Fact]
    public void ParserRejectsDirectoryOnlyState()
    {
        var values = new Dictionary<string, string>
        {
            ["active-directory"] = @"C:\Windows",
            ["target-directory"] = @"C:\Temp"
        };

        Assert.False(WindowGeometrySerializer.TryParse(values, out _));
    }

    [Fact]
    public void GuardKeepsVisibleWindowUnchanged()
    {
        var geometry = new WindowGeometry(100, 50, 800, 600, false);

        Assert.Equal(geometry, WindowGeometryGuard.Fit(geometry, new[] {Primary}));
    }

    [Fact]
    public void GuardMovesOffscreenWindowToCenterOfPrimary()
    {
        var geometry = new WindowGeometry(5000, 4000, 800, 600, true);

        var fitted = WindowGeometryGuard.Fit(geometry, new[] {Primary});

        Assert.Equal(560, fitted.X);
        Assert.Equal(240, fitted.Y);
        Assert.True(fitted.IsMaximized);
    }

    [Fact]
    public void GuardHandlesMissingSecondaryMonitor()
    {
        var geometry = new WindowGeometry(2200, 100, 800, 600, false);

        var fitted = WindowGeometryGuard.Fit(geometry, new[] {Primary});

        Assert.InRange(fitted.X, 0, 1920 - 800);
        Assert.InRange(fitted.Y, 0, 1080 - 600);
    }

    [Fact]
    public void GuardKeepsWindowOnSecondaryMonitorWhenPresent()
    {
        var geometry = new WindowGeometry(2200, 100, 800, 600, false);

        Assert.Equal(geometry, WindowGeometryGuard.Fit(geometry, new[] {Primary, Secondary}));
    }

    [Fact]
    public void GuardClampsOversizedWindowAndPartiallyOffscreenPosition()
    {
        var geometry = new WindowGeometry(-300, -200, 5000, 4000, false);

        var fitted = WindowGeometryGuard.Fit(geometry, new[] {Primary});

        Assert.Equal(1920, fitted.Width);
        Assert.Equal(1080, fitted.Height);
        Assert.Equal(0, fitted.X);
        Assert.Equal(0, fitted.Y);
    }

    [Fact]
    public void GuardAccountsForScaling()
    {
        var scaled = new WindowWorkArea(new PixelRect(0, 0, 2000, 1000), 2);
        var geometry = new WindowGeometry(1500, 800, 800, 600, false);

        var fitted = WindowGeometryGuard.Fit(geometry, new[] {scaled});

        Assert.Equal(400, fitted.X);
        Assert.Equal(0, fitted.Y);
        Assert.Equal(500, fitted.Height);
    }

    [Fact]
    public void GuardCentersOnPrimaryWhenOnlyTinySecondaryOverlapExists()
    {
        var geometry = new WindowGeometry(3190, 100, 800, 600, false);

        var fitted = WindowGeometryGuard.Fit(geometry, new[] {Primary, Secondary});

        Assert.Equal(560, fitted.X);
        Assert.Equal(240, fitted.Y);
    }

    [Fact]
    public void ParserRejectsInvalidMaximizedValueButAcceptsMissingKey()
    {
        var values = ToValues(WindowGeometrySerializer.ToLines(new WindowGeometry(10, 10, 800, 600, false)));
        values["window-maximized"] = "maybe";
        Assert.False(WindowGeometrySerializer.TryParse(values, out _));

        values.Remove("window-maximized");
        Assert.True(WindowGeometrySerializer.TryParse(values, out var parsed));
        Assert.False(parsed.IsMaximized);
    }

    [Fact]
    public void GuardReturnsInputWhenNoMonitorsAreReported()
    {
        var geometry = new WindowGeometry(10, 10, 800, 600, false);

        Assert.Equal(geometry, WindowGeometryGuard.Fit(geometry, null));
        Assert.Equal(geometry, WindowGeometryGuard.Fit(geometry, new List<WindowWorkArea>()));
    }

    private static Dictionary<string, string> ToValues(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>();
        foreach (var line in lines)
        {
            var parts = line.Split('=', 2);
            values[parts[0]] = parts[1];
        }

        return values;
    }
}
