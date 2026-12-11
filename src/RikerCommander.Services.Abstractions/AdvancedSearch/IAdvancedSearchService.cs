using System;
using System.Threading;
using System.Threading.Tasks;

namespace RikerCommander.Services.Abstractions.AdvancedSearch;

/// <summary>
/// Local-only file search with name, content, size, date and attribute filters.
/// Archives are read in place and never extracted by <see cref="SearchAsync"/>.
/// </summary>
public interface IAdvancedSearchService
{
    /// <summary>
    /// Runs the search, streaming matches through <paramref name="onResult"/> (called from a worker thread).
    /// Cancellation returns a summary with <see cref="AdvancedSearchSummary.WasCancelled"/> set.
    /// </summary>
    Task<AdvancedSearchSummary> SearchAsync(
        AdvancedSearchCriteria criteria,
        Action<AdvancedSearchResult> onResult,
        IProgress<AdvancedSearchProgress> progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Copies exactly one archive entry into a fresh private read-only file so the existing viewer can show it.
    /// The caller must delete the containing directory with <see cref="DeletePreview"/>.
    /// </summary>
    Task<string> CreateArchiveEntryPreviewAsync(
        string archivePath,
        string entryPath,
        long maxBytes,
        CancellationToken cancellationToken = default);

    void DeletePreview(string previewFilePath);
}
