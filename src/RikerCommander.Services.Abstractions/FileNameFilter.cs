using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace RikerCommander.Services.Abstractions;

/// <summary>Total Commander-style include masks followed by optional | exclude masks.</summary>
public sealed class FileNameFilter
{
    private readonly Regex[] _includes;
    private readonly Regex[] _excludes;

    public FileNameFilter(string expression, bool caseSensitive = false)
    {
        var parts = (expression ?? string.Empty).Split('|');
        if (parts.Length > 2)
        {
            throw new ArgumentException("Use one | between include and exclude masks.", nameof(expression));
        }
        _includes = Compile(parts[0], caseSensitive);
        _excludes = parts.Length == 2 ? Compile(parts[1], caseSensitive) : Array.Empty<Regex>();
    }

    public bool IsMatch(string name) =>
        (_includes.Length == 0 || _includes.Any(mask => mask.IsMatch(name))) &&
        !_excludes.Any(mask => mask.IsMatch(name));

    private static Regex[] Compile(string value, bool caseSensitive) => value
        .Split(new[] {';', ' ', '\t', '\r', '\n'}, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(mask => mask == "*.*" ? "*" : mask)
        .Select(mask => new Regex("\\A" + Regex.Escape(mask).Replace(@"\*", ".*").Replace(@"\?", ".") + "\\z",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking |
            (caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase), TimeSpan.FromSeconds(1)))
        .ToArray();
}
