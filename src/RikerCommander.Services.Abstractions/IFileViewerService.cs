using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Viewer;

namespace RikerCommander.Services.Abstractions;

public interface IFileViewerService
{
    Task<FileViewerPage> ReadPageAsync(
        string filePath,
        long offset,
        int pageSize,
        FileViewerMode mode,
        string encodingName = null,
        CancellationToken cancellationToken = default);

    Task<FileViewerSearchHit> FindNextAsync(
        string filePath,
        string query,
        long startOffset,
        int pageSize,
        bool matchCase,
        string encodingName = null,
        bool wrap = true,
        CancellationToken cancellationToken = default);

    FileViewerSearchResult FindInPage(string content, string query, bool matchCase, int maximumMatches = 1000);
}
