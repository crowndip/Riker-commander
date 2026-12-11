using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Factories.Implementations;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Comparers;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Factories;

public class FileSystemNodeViewModelComparerFactoryTests
{
    [Theory]
    [InlineData(SortingMode.Date, true)]
    [InlineData(SortingMode.Size, false)]
    public void TestCreate(SortingMode sortingColumn, bool isSortingByAscendingEnabled)
    {
        var viewModelMock = new Mock<IFileSystemNodesSortingViewModel>();
        viewModelMock
            .SetupGet(m => m.SortingColumn)
            .Returns(sortingColumn);
        viewModelMock
            .SetupGet(m => m.IsSortingByAscendingEnabled)
            .Returns(isSortingByAscendingEnabled);

        var factory = new FileSystemNodeViewModelComparerFactory();
        var comparer = factory.Create(viewModelMock.Object);

        Assert.NotNull(comparer);
        Assert.IsType<FileSystemNodesComparer>(comparer);
    }
}