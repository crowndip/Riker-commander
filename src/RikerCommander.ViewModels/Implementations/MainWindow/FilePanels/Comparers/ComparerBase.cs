using System.Collections.Generic;
using System.Globalization;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Comparers;

public abstract class FileSystemNodesComparerBase<T> : IComparer<T>
{
    private readonly bool _isAscending;
    private readonly SortingMode _sortingColumn;

    protected FileSystemNodesComparerBase(bool isAscending, SortingMode sortingColumn)
    {
        _isAscending = isAscending;
        _sortingColumn = sortingColumn;
    }

    public int Compare(T x, T y) => Compare(x, y, _sortingColumn, _isAscending);

    protected abstract int Compare(T x, T y, SortingMode sortingColumn, bool isAscending);

    protected static string PreprocessFileName(string fileName) =>
        fileName.StartsWith(".") ? fileName[1..] : fileName;

    protected static int CompareNaturalFileNames(string left, string right)
    {
        left = PreprocessFileName(left);
        right = PreprocessFileName(right);
        var compareInfo = CultureInfo.CurrentCulture.CompareInfo;
        var leftIndex = 0;
        var rightIndex = 0;

        while (leftIndex < left.Length && rightIndex < right.Length)
        {
            if (char.IsDigit(left[leftIndex]) && char.IsDigit(right[rightIndex]))
            {
                var leftEnd = leftIndex;
                var rightEnd = rightIndex;
                while (leftEnd < left.Length && char.IsDigit(left[leftEnd])) leftEnd++;
                while (rightEnd < right.Length && char.IsDigit(right[rightEnd])) rightEnd++;

                var leftSignificant = leftIndex;
                var rightSignificant = rightIndex;
                while (leftSignificant < leftEnd && left[leftSignificant] == '0') leftSignificant++;
                while (rightSignificant < rightEnd && right[rightSignificant] == '0') rightSignificant++;

                var leftDigits = leftEnd - leftSignificant;
                var rightDigits = rightEnd - rightSignificant;
                var result = leftDigits.CompareTo(rightDigits);
                if (result == 0)
                {
                    result = string.CompareOrdinal(left, leftSignificant, right, rightSignificant, leftDigits);
                }
                if (result != 0) return result;

                result = (leftEnd - leftIndex).CompareTo(rightEnd - rightIndex);
                if (result != 0) return result;

                leftIndex = leftEnd;
                rightIndex = rightEnd;
                continue;
            }

            var characterResult = compareInfo.Compare(left, leftIndex, 1, right, rightIndex, 1,
                CompareOptions.IgnoreCase);
            if (characterResult != 0) return characterResult;
            leftIndex++;
            rightIndex++;
        }

        var lengthResult = (left.Length - leftIndex).CompareTo(right.Length - rightIndex);
        return lengthResult != 0 ? lengthResult : string.CompareOrdinal(left, right);
    }
}
