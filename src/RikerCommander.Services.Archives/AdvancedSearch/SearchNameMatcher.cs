using RikerCommander.Services.Abstractions;

namespace RikerCommander.Services.Archives.AdvancedSearch;

/// <summary>Thin adapter over the shared <see cref="FileNameFilter"/> (include;masks|exclude;masks).</summary>
internal sealed class SearchNameMatcher
{
    private readonly FileNameFilter _filter;

    public SearchNameMatcher(string expression, bool caseSensitive) =>
        _filter = new FileNameFilter(expression, caseSensitive);

    public bool IsMatch(string name) => _filter.IsMatch(name ?? string.Empty);
}
