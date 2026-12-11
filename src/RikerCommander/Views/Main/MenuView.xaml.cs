using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Implementations.Menu;

namespace RikerCommander.Views.Main;

public partial class MenuView : UserControl
{
    public MenuView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
        ApplyConfiguredVisibility();
    }

    private void ApplyConfiguredVisibility()
    {
        var path = Path.Combine(MenuViewModel.GetRikerCommanderConfigurationDirectory(), "main-menu.txt");
        if (!File.Exists(path))
        {
            return;
        }

        Dictionary<string, bool> settings;
        try
        {
            settings = File.ReadLines(path)
                .Where(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
                .Select(line => line.Split('|', 2, StringSplitOptions.TrimEntries))
                .Where(parts => parts.Length == 2 && bool.TryParse(parts[1], out _))
                .GroupBy(parts => parts[0], StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => bool.Parse(group.Last()[1]),
                    StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return;
        }
        var menu = this.FindControl<Menu>("MainMenu");
        if (menu is null)
        {
            return;
        }

        ApplyVisibility(menu.Items.OfType<MenuItem>(), settings);
    }

    private static void ApplyVisibility(IEnumerable<MenuItem> items, IReadOnlyDictionary<string, bool> settings)
    {
        foreach (var item in items)
        {
            if (item.CommandParameter is string commandId && settings.TryGetValue(commandId, out var visible))
            {
                item.IsVisible = visible;
            }

            ApplyVisibility(item.Items.OfType<MenuItem>(), settings);
        }
    }
}