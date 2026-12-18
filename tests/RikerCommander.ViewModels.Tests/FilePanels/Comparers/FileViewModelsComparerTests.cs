using System;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Comparers;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.ViewModels.Tests.FilePanels.Comparers;

public class FileViewModelsComparerTests
{
    private readonly AutoMocker _autoMocker;

    public FileViewModelsComparerTests()
    {
        _autoMocker = new AutoMocker();
        _autoMocker.Use(true);
        _autoMocker.Use(IconsType.Builtin);
    }

    [Theory]
    [InlineData(true, SortingMode.Date, false)]
    [InlineData(false, SortingMode.Date, true)]
    [InlineData(false, SortingMode.Name, false)]
    [InlineData(true, SortingMode.Name, true)]
    [InlineData(true, SortingMode.Extension, false)]
    [InlineData(false, SortingMode.Extension, true)]
    [InlineData(false, SortingMode.Size, true)]
    [InlineData(true, SortingMode.Size, false)]
    public void TestSorting(bool isAscending, SortingMode sortingColumn, bool expected)
    {
        var dateTime = DateTime.UtcNow;

        var firstFileViewModel = _autoMocker.CreateInstance<FileViewModel>();
        firstFileViewModel.Name = "Program";
        firstFileViewModel.Extension = "cs";
        firstFileViewModel.Size = 1024;
        firstFileViewModel.LastModifiedDateTime = dateTime;

        var secondFileViewModel = _autoMocker.CreateInstance<FileViewModel>();
        secondFileViewModel.Name = "module";
        secondFileViewModel.Extension = "js";
        secondFileViewModel.Size = 2048;
        secondFileViewModel.LastModifiedDateTime = dateTime.AddDays(1);

        var comparer = new FileViewModelsComparer(isAscending, sortingColumn);

        var result = comparer.Compare(firstFileViewModel, secondFileViewModel);
        Assert.Equal(expected, result > 0);

        result = comparer.Compare(secondFileViewModel, firstFileViewModel);
        Assert.Equal(expected, result < 0);
    }

    [Fact]
    public void NameSortUsesNaturalNumericOrdering()
    {
        var comparer = new FileViewModelsComparer(true, SortingMode.Name);
        var file2 = _autoMocker.CreateInstance<FileViewModel>();
        file2.Name = "file2.txt";
        var file10 = _autoMocker.CreateInstance<FileViewModel>();
        file10.Name = "file10.txt";

        Assert.True(comparer.Compare(file2, file10) < 0);
    }

    [Fact]
    public void ExtensionSortUsesNaturalNameAsSecondaryKey()
    {
        var comparer = new FileViewModelsComparer(true, SortingMode.Extension);
        var file2 = _autoMocker.CreateInstance<FileViewModel>();
        file2.Name = "file2.txt";
        file2.Extension = "txt";
        var file10 = _autoMocker.CreateInstance<FileViewModel>();
        file10.Name = "file10.txt";
        file10.Extension = "TXT";

        Assert.True(comparer.Compare(file2, file10) < 0);
    }

    [Fact]
    public void TestUnsortedModePreservesEnumerationOrder()
    {
        var comparer = new FileViewModelsComparer(true, SortingMode.None);
        var firstFileViewModel = _autoMocker.CreateInstance<FileViewModel>();
        var secondFileViewModel = _autoMocker.CreateInstance<FileViewModel>();

        Assert.Equal(0, comparer.Compare(firstFileViewModel, secondFileViewModel));
        Assert.Equal(0, comparer.Compare(secondFileViewModel, firstFileViewModel));
    }

    [Fact]
    public void TestThrows()
    {
        var comparer = new FileViewModelsComparer(false, (SortingMode) 42);
        var firstFileViewModel = _autoMocker.CreateInstance<FileViewModel>();
        var secondFileViewModel = _autoMocker.CreateInstance<FileViewModel>();

        void Compare() => comparer.Compare(firstFileViewModel, secondFileViewModel);

        Assert.Throws<ArgumentOutOfRangeException>(Compare);
    }
}