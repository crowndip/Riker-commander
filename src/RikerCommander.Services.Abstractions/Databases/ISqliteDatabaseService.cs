using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models.Databases;

namespace RikerCommander.Services.Abstractions.Databases;

/// <summary>
/// Read-only access to SQLite database files. Implementations must never modify the database.
/// </summary>
public interface ISqliteDatabaseService
{
    /// <summary>Checks the file header, without opening the database.</summary>
    bool IsSqliteDatabase(string databasePath);

    Task<IReadOnlyList<DatabaseObjectInfo>> ListObjectsAsync(string databasePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches literal text in non-NULL, non-BLOB values of user tables, returning the first hit per table.
    /// System/shadow tables and views are excluded. At most <paramref name="maxMatches"/> hits are returned.
    /// </summary>
    Task<DatabaseContentSearchResult> SearchContentAsync(string databasePath, string text, bool matchCase,
        int maxMatches = int.MaxValue, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads rows of a table or view. <paramref name="objectName"/> must name an existing table or view;
    /// it is never interpolated into SQL unvalidated.
    /// </summary>
    Task<DatabaseTablePage> ReadPageAsync(string databasePath, string objectName, long offset, int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Sorts the entire table or view before selecting the requested page.</summary>
    Task<DatabaseTablePage> ReadPageAsync(string databasePath, string objectName, long offset, int pageSize,
        DatabaseTableSort sort, CancellationToken cancellationToken = default);
}
