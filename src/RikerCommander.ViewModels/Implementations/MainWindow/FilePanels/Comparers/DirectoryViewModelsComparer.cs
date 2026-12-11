using System;
using System.Linq;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Comparers;

public class DirectoryViewModelsComparer : FileSystemNodesComparerBase<DirectoryViewModel>
{
    public DirectoryViewModelsComparer(bool isAscending, SortingMode sortingColumn)
        : base(isAscending, sortingColumn)
    {

    }

    protected override int Compare(DirectoryViewModel x, DirectoryViewModel y, SortingMode sortingColumn,
        bool isAscending)
    {
        if (x.IsParentDirectory)
        {
            return -1;
        }

        if (y.IsParentDirectory)
        {
            return 1;
        }

        var sortingByNameColumns = new[] {SortingMode.Extension, SortingMode.Name};
        var result = sortingColumn switch
        {
            _ when sortingByNameColumns.Contains(sortingColumn) =>
                string.Compare(PreprocessFileName(x.Name), PreprocessFileName(y.Name), StringComparison.Ordinal),
            SortingMode.Date => x.LastModifiedDateTime.CompareTo(y.LastModifiedDateTime),
            SortingMode.Size when x.CalculatedSize.HasValue && y.CalculatedSize.HasValue =>
                x.CalculatedSize.Value.CompareTo(y.CalculatedSize.Value),
            SortingMode.Size when x.CalculatedSize.HasValue => 1,
            SortingMode.Size when y.CalculatedSize.HasValue => -1,
            SortingMode.Size => string.Compare(PreprocessFileName(x.Name), PreprocessFileName(y.Name),
                StringComparison.Ordinal),
            SortingMode.None => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(sortingColumn), sortingColumn, null)
        };

        return isAscending ? result : -result;
    }
}