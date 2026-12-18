namespace RikerCommander.Services.Abstractions.Models;

/// <summary>Controls which menu items are shown, based on how completely they are implemented.</summary>
public enum MenuImplementationFilter
{
    /// <summary>Only fully implemented menu items (default).</summary>
    FullyImplemented = 0,

    /// <summary>Fully and partially implemented menu items.</summary>
    IncludePartial = 1,

    /// <summary>Every menu item, including those with partial or missing implementation.</summary>
    All = 2
}
