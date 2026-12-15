using System.Collections.Generic;

namespace RikerCommander.Services.Abstractions.Models.Databases;

public enum DatabaseObjectKind
{
    Table,
    View,
    Index,
    Trigger
}

/// <param name="TableName">Table the object belongs to (same as <paramref name="Name"/> for tables).</param>
/// <param name="Sql">Defining SQL, or <c>null</c> for automatic indexes.</param>
public sealed record DatabaseObjectInfo(string Name, DatabaseObjectKind Kind, string TableName, string Sql);

/// <param name="Rows">Cell values already formatted for display (NULL, BLOB size, truncated text).</param>
public sealed record DatabaseTablePage(
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    long Offset,
    bool HasMore);

/// <summary>Zero-based result-column index; ordering uses SQLite's native value types and collation.</summary>
public sealed record DatabaseTableSort(int ColumnIndex, bool Descending = false);

public sealed record DatabaseContentMatch(DatabaseObjectInfo Table, string ColumnName, string Preview);

public sealed record DatabaseSearchIssue(string TableName, string Message);

public sealed record DatabaseContentSearchResult(
    IReadOnlyList<DatabaseContentMatch> Matches,
    IReadOnlyList<DatabaseSearchIssue> Issues);
