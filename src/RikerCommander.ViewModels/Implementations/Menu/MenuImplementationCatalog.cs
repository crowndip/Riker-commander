using System;
using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.ViewModels.Implementations.Menu;

public enum MenuImplementationStatus
{
    Full = 0,
    Partial = 1,
    Missing = 2
}

/// <summary>
/// Implementation status of the main-menu commands, taken from
/// docs/TOTAL_COMMANDER_COMPATIBILITY_TRACKER.md ("Partial" and "Not complete" ratings).
/// Commands that are not listed are fully implemented.
/// </summary>
public static class MenuImplementationCatalog
{
    private static readonly HashSet<string> PartialIds = new(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> MissingIds = new(StringComparer.OrdinalIgnoreCase);

    public static MenuImplementationStatus GetStatus(string commandId)
    {
        if (string.IsNullOrWhiteSpace(commandId))
        {
            return MenuImplementationStatus.Full;
        }

        if (MissingIds.Contains(commandId))
        {
            return MenuImplementationStatus.Missing;
        }

        return PartialIds.Contains(commandId) ? MenuImplementationStatus.Partial : MenuImplementationStatus.Full;
    }

    public static bool IsVisible(MenuImplementationStatus status, MenuImplementationFilter filter) =>
        filter switch
        {
            MenuImplementationFilter.All => true,
            MenuImplementationFilter.IncludePartial => status != MenuImplementationStatus.Missing,
            _ => status == MenuImplementationStatus.Full
        };

    public static string GetPrefix(MenuImplementationStatus status) =>
        status switch
        {
            MenuImplementationStatus.Partial => "* ",
            MenuImplementationStatus.Missing => "** ",
            _ => string.Empty
        };
}
