using System;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;

namespace RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Comparers;

public class FileViewModelsComparer : FileSystemNodesComparerBase<FileViewModel>
{
    public FileViewModelsComparer(bool isAscending, SortingMode sortingColumn)
        : base(isAscending, sortingColumn)
    {

    }

    protected override int Compare(FileViewModel x, FileViewModel y, SortingMode sortingColumn,
        bool isAscending)
    {
        var result = sortingColumn switch
        {
            SortingMode.Extension => CompareExtensionsThenNames(x, y),
            SortingMode.Size => x.Size.CompareTo(y.Size),
            SortingMode.Name => CompareNaturalFileNames(x.Name, y.Name),
            SortingMode.Date => x.LastModifiedDateTime.CompareTo(y.LastModifiedDateTime),
            SortingMode.None => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(sortingColumn), sortingColumn, null)
        };

        return isAscending ? result : -result;
    }

    private static int CompareExtensionsThenNames(FileViewModel left, FileViewModel right)
    {
        var extensionResult = string.Compare(left.Extension, right.Extension,
            StringComparison.CurrentCultureIgnoreCase);
        return extensionResult != 0
            ? extensionResult
            : CompareNaturalFileNames(left.Name, right.Name);
    }
}
