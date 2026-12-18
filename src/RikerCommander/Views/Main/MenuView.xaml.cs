using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Implementations.Menu;
using Splat;

namespace RikerCommander.Views.Main;

public partial class MenuView : UserControl
{
    private readonly Dictionary<MenuItem, object> _originalHeaders = new();
    private IReadOnlyDictionary<string, bool> _configuredVisibility =
        new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    private IAppearanceSettingsService _appearanceSettingsService;

    public MenuView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
        _configuredVisibility = LoadConfiguredVisibility();
        _appearanceSettingsService = Locator.Current.GetService<IAppearanceSettingsService>();
        ApplyMenuState();
        AttachedToVisualTree += (_, _) =>
        {
            if (_appearanceSettingsService is not null)
            {
                _appearanceSettingsService.AppearanceSettingsChanged -= OnAppearanceSettingsChanged;
                _appearanceSettingsService.AppearanceSettingsChanged += OnAppearanceSettingsChanged;
            }
            ApplyMenuState();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (_appearanceSettingsService is not null)
            {
                _appearanceSettingsService.AppearanceSettingsChanged -= OnAppearanceSettingsChanged;
            }
        };
    }

    private void OnAppearanceSettingsChanged(object sender, EventArgs args) =>
        Dispatcher.UIThread.Post(ApplyMenuState);

    private static IReadOnlyDictionary<string, bool> LoadConfiguredVisibility()
    {
        var empty = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var path = Path.Combine(MenuViewModel.GetRikerCommanderConfigurationDirectory(), "main-menu.txt");
        if (!File.Exists(path))
        {
            return empty;
        }

        try
        {
            return File.ReadLines(path)
                .Where(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
                .Select(line => line.Split('|', 2, StringSplitOptions.TrimEntries))
                .Where(parts => parts.Length == 2 && bool.TryParse(parts[1], out _))
                .GroupBy(parts => parts[0], StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => bool.Parse(group.Last()[1]),
                    StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return empty;
        }
    }

    // Applies the main-menu.txt visibility and the implementation-status filter and markers.
    // Without a settings service (design time) no filtering or marking is done.
    private void ApplyMenuState()
    {
        var menu = this.FindControl<Menu>("MainMenu");
        if (menu is null)
        {
            return;
        }

        MenuImplementationFilter? filter = _appearanceSettingsService?.GetAppearanceSettings()?.MenuImplementationFilter;
        UpdateItems(menu.Items.Cast<object>().ToArray(), filter);
    }

    private bool UpdateItems(IReadOnlyList<object> entries, MenuImplementationFilter? filter)
    {
        var anyVisible = false;
        Separator candidateSeparator = null;
        var lastWasItem = false;

        foreach (var entry in entries)
        {
            if (entry is Separator separator)
            {
                separator.IsVisible = false;
                if (lastWasItem)
                {
                    candidateSeparator = separator;
                    lastWasItem = false;
                }
                continue;
            }

            if (entry is not MenuItem item)
            {
                continue;
            }

            var visible = item.Items.Count > 0
                ? UpdateItems(item.Items.Cast<object>().ToArray(), filter)
                : UpdateLeaf(item, filter);
            item.IsVisible = visible;
            if (!visible)
            {
                continue;
            }

            if (candidateSeparator is not null)
            {
                candidateSeparator.IsVisible = true;
                candidateSeparator = null;
            }
            lastWasItem = true;
            anyVisible = true;
        }

        return anyVisible;
    }

    private bool UpdateLeaf(MenuItem item, MenuImplementationFilter? filter)
    {
        var commandId = item.CommandParameter as string ?? item.Tag as string;
        var configured = commandId is null || !_configuredVisibility.TryGetValue(commandId, out var value) || value;

        if (!_originalHeaders.TryGetValue(item, out var originalHeader))
        {
            originalHeader = item.Header;
            _originalHeaders[item] = originalHeader;
        }

        if (filter is null)
        {
            return configured;
        }

        var status = MenuImplementationCatalog.GetStatus(commandId);
        if (originalHeader is string text)
        {
            item.Header = MenuImplementationCatalog.GetPrefix(status) + text;
        }

        // Settings stays reachable so the filter can always be changed again.
        var allowed = commandId == MenuCommandIds.Settings ||
                      MenuImplementationCatalog.IsVisible(status, filter.Value);
        return configured && allowed;
    }
}