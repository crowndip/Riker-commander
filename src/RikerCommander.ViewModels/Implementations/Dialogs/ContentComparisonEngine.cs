using System;
using System.Collections.Generic;
using System.Linq;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Produces a bounded, stable two-column alignment. A small look-ahead window
/// recognizes inserted and removed lines without the unbounded memory cost of a
/// full longest-common-subsequence matrix.
/// </summary>
public static class ContentComparisonEngine
{
    private const int LookAhead = 64;

    public static IReadOnlyList<ContentComparisonLine> Align(
        IReadOnlyList<string> left,
        IReadOnlyList<string> right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        var rows = new List<ContentComparisonLine>(Math.Max(left.Count, right.Count));
        var leftIndex = 0;
        var rightIndex = 0;
        while (leftIndex < left.Count || rightIndex < right.Count)
        {
            if (leftIndex >= left.Count)
            {
                rows.Add(new ContentComparisonLine(rows.Count + 1, null, right[rightIndex++]));
                continue;
            }

            if (rightIndex >= right.Count)
            {
                rows.Add(new ContentComparisonLine(rows.Count + 1, left[leftIndex++], null));
                continue;
            }

            if (string.Equals(left[leftIndex], right[rightIndex], StringComparison.Ordinal))
            {
                rows.Add(new ContentComparisonLine(rows.Count + 1, left[leftIndex++], right[rightIndex++]));
                continue;
            }

            var leftMatch = FindAhead(left, leftIndex + 1, right[rightIndex]);
            var rightMatch = FindAhead(right, rightIndex + 1, left[leftIndex]);
            if (leftMatch >= 0 && (rightMatch < 0 || leftMatch - leftIndex <= rightMatch - rightIndex))
            {
                while (leftIndex < leftMatch)
                {
                    rows.Add(new ContentComparisonLine(rows.Count + 1, left[leftIndex++], null));
                }
                continue;
            }

            if (rightMatch >= 0)
            {
                while (rightIndex < rightMatch)
                {
                    rows.Add(new ContentComparisonLine(rows.Count + 1, null, right[rightIndex++]));
                }
                continue;
            }

            rows.Add(new ContentComparisonLine(rows.Count + 1, left[leftIndex++], right[rightIndex++]));
        }

        return rows;
    }

    public static string[] BuildLeft(IReadOnlyList<ContentComparisonLine> rows) =>
        rows.Where(row => row.LeftText is not null).Select(row => row.LeftText).ToArray();

    public static string[] BuildRight(IReadOnlyList<ContentComparisonLine> rows) =>
        rows.Where(row => row.RightText is not null).Select(row => row.RightText).ToArray();

    private static int FindAhead(IReadOnlyList<string> lines, int start, string value)
    {
        var end = Math.Min(lines.Count, start + LookAhead);
        for (var index = start; index < end; index++)
        {
            if (string.Equals(lines[index], value, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }
}
